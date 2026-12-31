#include "locks.h"
#include "platform.h"

#include <algorithm>
#include <atomic>
#include <memory>
#include <mutex>
#include <unordered_map>
#include <unordered_set>

namespace race
{
namespace
{
constexpr int kMaxHeld = 32;   // locks beyond this aren't followed
constexpr int kMaxCycle = 5;   // threads
constexpr size_t kMaxEdges = 1 << 18;

void (*report)(LockCycle&&);

struct Held
{
    std::atomic<uintptr_t> lock;
    std::atomic<uint32_t> stack;
    std::atomic<const LockSite*> site;
    std::atomic<bool> away; // inside Monitor.Wait
};

// Written by its own thread. FindStuckThreads reads it from another.
struct LockThread
{
    int id;
    uint64_t serial; // never reused, unlike the ID and this object
    std::atomic<int> count;
    Held held[kMaxHeld];

    // The runtime's lock methods call each other. Only the outermost counts,
    // which is the one highest on the stack.
    uintptr_t pending, pendingFrame;
    uint32_t pendingStack;
    const LockSite *nextSite, *pendingSite;
    bool ignoring;

    std::atomic<uintptr_t> waiting; // for this lock, while holding others
    std::atomic<uint64_t> turn;     // changes whenever waiting does
    uint64_t known[256];            // hashes of orders that are in the graph
};

struct Node;
struct Edge
{
    Node* to;
    uint64_t serial;
    int thread;
    uint32_t holds, asks;     // stacks
    const LockSite *holdsSite, *asksSite;
    bool back;                // it is in Monitor.Wait, see LockStep
    std::vector<Node*> locks; // everything the thread held
};
struct Node
{
    uintptr_t lock, type;
    std::vector<Edge> out;
};

// Guards everything below. Held only for short work that can't start a GC.
std::mutex lockGraph;
std::vector<LockThread*> threads, unused;
std::unordered_map<uintptr_t, Node*> nodes;
std::unordered_set<uint64_t> reported;
std::vector<std::pair<LockThread*, uint64_t>> suspects;
size_t edges;
uint64_t serials;

struct LockThreadHolder
{
    LockThread* thread = nullptr;
    ~LockThreadHolder()
    {
        if (!thread) return;
        std::lock_guard<std::mutex> hold(lockGraph);
        thread->count = 0;
        thread->waiting = 0;
        thread->turn++;
        threads.erase(std::find(threads.begin(), threads.end(), thread));
        unused.push_back(thread);
    }
};
thread_local LockThread* self;
thread_local LockThreadHolder selfHolder;

__attribute__((noinline)) LockThread* Start()
{
    int id = ThreadId();
    std::lock_guard<std::mutex> hold(lockGraph);
    LockThread* t;
    if (unused.empty()) t = new LockThread();
    else t = unused.back(), unused.pop_back();
    t->id = id;
    t->serial = ++serials;
    t->pending = 0;
    t->nextSite = nullptr;
    t->ignoring = false;
    std::fill(std::begin(t->known), std::end(t->known), 0);
    threads.push_back(t);
    selfHolder.thread = t;
    return self = t;
}

inline LockThread* Self()
{
    LockThread* t = self;
    return t ? t : Start();
}

uint64_t Mix(uint64_t h, uint64_t x)
{
    h = (h ^ x) * 0x9E3779B97F4A7C15ull;
    return h ^ h >> 32;
}

// Only in a hook, where the object can't move.
Node* NodeOf(uintptr_t lock)
{
    Node*& node = nodes[lock];
    // An object starts with a pointer to its type, which is also its ClassID.
    if (!node) node = new Node{lock, *reinterpret_cast<uintptr_t*>(lock), {}};
    return node;
}

LockStep Describe(int thread, uint32_t holds, uint32_t asks, bool back, const LockSite* holdsSite, const LockSite* asksSite, uintptr_t type)
{
    LockStep step{};
    step.holdsSite = holdsSite;
    step.asksSite = asksSite;
    step.type = type;
    step.back = back;
    step.thread = thread;
    step.holds.count = StackFrames(holds, step.holds.frames);
    step.asks.count = StackFrames(asks, step.asks.frames);
    return step;
}

bool Overlap(const std::vector<Node*>& a, const std::vector<Node*>& b)
{
    return std::find_first_of(a.begin(), a.end(), b.begin(), b.end()) != a.end();
}

// Looks for a way from the last edge's lock back to the first one's. It is a
// possible deadlock only if every step is by a different thread, and no lock
// is held at two of the steps: that one would keep the threads apart.
bool Close(std::vector<const Edge*>& path, const Node* first)
{
    for (const Edge& e : path.back()->to->out)
    {
        bool fits = true;
        for (const Edge* p : path) fits &= p->serial != e.serial && !Overlap(p->locks, e.locks);
        if (!fits) continue;
        path.push_back(&e);
        if (e.to == first || (path.size() < kMaxCycle && Close(path, first))) return true;
        path.pop_back();
    }
    return false;
}

bool IsAway(const LockThread* t, uintptr_t lock)
{
    for (int i = 0; i < t->count; i++)
        if (t->held[i].lock == lock && t->held[i].away) return true;
    return false;
}

void Remember(LockThread* t, uintptr_t lock, uint32_t stack)
{
    std::lock_guard<std::mutex> hold(lockGraph);
    if (edges >= kMaxEdges) return Hit(kLockOrders);
    std::vector<Node*> held;
    int count = t->count.load(std::memory_order_relaxed);
    for (int i = 0; i < count; i++)
        if (!t->held[i].away) held.push_back(NodeOf(t->held[i].lock));
    Node* to = NodeOf(lock);
    size_t at = 0;
    for (int i = 0; i < count; i++)
    {
        if (t->held[i].away) continue;
        Node* from = held[at++];
        uint32_t holds = t->held[i].stack;
        const LockSite* site = t->held[i].site;
        bool have = false;
        for (Edge& e : from->out) have |= e.to == to && e.serial == t->serial && e.locks == held;
        if (have) continue;
        from->out.push_back({to, t->serial, t->id, holds, stack, site, t->pendingSite, IsAway(t, lock), held});
        edges++;
        Edge added = from->out.back(); // the vector may not grow below, but be safe
        std::vector<const Edge*> path{&added};
        if (!Close(path, from)) continue;
        uint64_t key = 0;
        for (const Edge* e : path) key += Mix(Mix(1, e->holds), e->asks);
        if (!reported.insert(key).second) continue;
        LockCycle cycle{false, {}};
        for (size_t s = 0; s < path.size(); s++)
        {
            const Edge* e = path[s];
            const Node* holding = path[(s + path.size() - 1) % path.size()]->to;
            cycle.steps.push_back(Describe(e->thread, e->holds, e->asks, e->back, e->holdsSite, e->asksSite, holding->type));
        }
        report(std::move(cycle));
    }
}

inline bool Nested(LockThread* t, void* frame)
{
    // One that ended with an exception which nobody caught yet hasn't said so.
    // Its frame is gone, which shows when a later call comes from as high on
    // the stack.
    return t->pending && reinterpret_cast<uintptr_t>(frame) < t->pendingFrame;
}

bool Begin(LockThread* t, void* lock, void* frame)
{
    const LockSite* site = t->nextSite;
    t->nextSite = nullptr;
    if (!report || !lock || t->ignoring || Nested(t, frame)) return false;
    t->pendingSite = site;
    t->pending = reinterpret_cast<uintptr_t>(lock);
    t->pendingFrame = reinterpret_cast<uintptr_t>(frame);
    t->pendingStack = SaveStack(frame);
    return true;
}

// It won't go on without the pending lock, and keeps the others meanwhile.
void WaitHolding(LockThread* t)
{
    int count = t->count.load(std::memory_order_relaxed);
    bool any = false;
    uint64_t order = Mix(Mix(3, t->pending), t->pendingStack);
    for (int i = 0; i < count; i++)
    {
        const Held& h = t->held[i];
        bool away = h.away.load(std::memory_order_relaxed);
        any |= !away;
        order = Mix(order, away ? 0 : h.lock.load(std::memory_order_relaxed));
        order = Mix(order, h.stack.load(std::memory_order_relaxed));
    }
    if (!any) return; // it can't keep anyone waiting
    uint64_t& known = t->known[order >> 56];
    if (known != order)
    {
        known = order;
        Remember(t, t->pending, t->pendingStack);
    }
    t->turn.fetch_add(1);
    t->waiting.store(t->pending);
}

void AskFor(LockThread* t, void* lock, void* frame)
{
    if (!Begin(t, lock, frame)) return;
    int count = t->count.load(std::memory_order_relaxed);
    for (int i = 0; i < count; i++)
        if (t->held[i].lock.load(std::memory_order_relaxed) == t->pending) return; // it has it already
    WaitHolding(t);
}

void StopWaiting(LockThread* t)
{
    if (!t->waiting.load(std::memory_order_relaxed)) return;
    t->waiting.store(0);
    t->turn.fetch_add(1);
}

void SetAway(LockThread* t, uintptr_t key, bool away)
{
    for (int i = 0; i < t->count; i++)
        if (t->held[i].lock == key) t->held[i].away = away;
}
}

void InitializeLocks(void (*to)(LockCycle&&)) { report = to; }

void FindStuckThreads()
{
    std::lock_guard<std::mutex> hold(lockGraph);
    std::vector<std::pair<LockThread*, uint64_t>> now;
    std::unordered_set<LockThread*> done;
    for (LockThread* start : threads)
    {
        std::vector<LockThread*> path;
        LockThread* t = start;
        while (t && !done.count(t) && std::find(path.begin(), path.end(), t) == path.end())
        {
            path.push_back(t);
            uintptr_t lock = t->waiting;
            LockThread* owner = nullptr;
            if (lock)
                for (LockThread* u : threads)
                    for (int i = 0; u != t && i < u->count; i++)
                        if (u->held[i].lock == lock && !u->held[i].away) owner = u;
            t = owner;
        }
        auto from = t && !done.count(t) ? std::find(path.begin(), path.end(), t) : path.end();
        done.insert(path.begin(), path.end());
        if (from == path.end()) continue;

        // The threads were read one after the other while they ran, so this may
        // be a mix of moments. If all of them still wait in the same turn at
        // the next look, none has moved in between, and none ever will.
        std::vector<LockThread*> circle(from, path.end());
        bool same = true;
        for (LockThread* c : circle)
        {
            std::pair<LockThread*, uint64_t> seen{c, c->turn};
            now.push_back(seen);
            same &= std::find(suspects.begin(), suspects.end(), seen) != suspects.end();
        }
        if (!same) continue;
        uint64_t key = 2;
        for (LockThread* c : circle) key += Mix(Mix(2, c->serial), c->turn);
        if (!reported.insert(key).second) continue;
        LockCycle cycle{true, {}};
        for (size_t i = 0; i < circle.size(); i++)
        {
            LockThread* c = circle[i];
            uintptr_t wanted = circle[(i + circle.size() - 1) % circle.size()]->waiting;
            uint32_t holds = 0;
            const LockSite* site = nullptr;
            for (int h = 0; h < c->count; h++)
                if (c->held[h].lock == wanted && !holds) holds = c->held[h].stack, site = c->held[h].site;
            auto node = nodes.find(wanted);
            cycle.steps.push_back(Describe(c->id, holds, c->pendingStack, IsAway(c, c->waiting), site, c->pendingSite,
                                           node == nodes.end() ? 0 : node->second->type));
        }
        report(std::move(cycle));
    }
    suspects.swap(now);
}

std::vector<uint32_t> StillHeld()
{
    std::lock_guard<std::mutex> hold(lockGraph);
    std::vector<uint32_t> stacks;
    for (LockThread* t : threads)
        for (int i = 0; i < t->count; i++) stacks.push_back(t->held[i].stack);
    return stacks;
}

std::vector<uintptr_t> LockAddresses()
{
    std::lock_guard<std::mutex> hold(lockGraph);
    std::unordered_set<uintptr_t> all;
    for (auto& [lock, node] : nodes) all.insert(lock);
    for (LockThread* t : threads)
    {
        for (int i = 0; i < t->count; i++) all.insert(t->held[i].lock);
        if (t->pending) all.insert(t->pending);
    }
    return {all.begin(), all.end()};
}

void MoveLocks(const std::vector<uintptr_t>& from, const std::vector<uintptr_t>& to)
{
    std::lock_guard<std::mutex> hold(lockGraph);
    std::unordered_map<uintptr_t, uintptr_t> moved;
    for (size_t i = 0; i < from.size(); i++) moved[from[i]] = to[i];
    auto now = [&](uintptr_t lock) { auto m = moved.find(lock); return m == moved.end() ? 0 : m->second; };

    for (LockThread* t : threads)
    {
        // One that is gone isn't held, whatever we missed.
        int kept = 0;
        for (int i = 0; i < t->count; i++)
        {
            uintptr_t lock = now(t->held[i].lock);
            if (!lock) continue;
            Held& to = t->held[kept++];
            to.stack = t->held[i].stack.load();
            to.site = t->held[i].site.load();
            to.away = t->held[i].away.load();
            to.lock = lock;
        }
        t->count = kept;
        if (t->pending) t->pending = now(t->pending);
        if (t->waiting) t->waiting = now(t->waiting);
        std::fill(std::begin(t->known), std::end(t->known), 0);
    }

    std::unordered_map<uintptr_t, Node*> kept;
    std::unordered_set<Node*> dead;
    for (auto& [lock, node] : nodes)
    {
        node->lock = now(lock);
        if (node->lock) kept[node->lock] = node;
        else dead.insert(node);
    }
    nodes.swap(kept);
    edges = 0;
    for (auto& [lock, node] : nodes)
    {
        auto& out = node->out;
        if (!dead.empty())
        {
            out.erase(std::remove_if(out.begin(), out.end(), [&](Edge& e) { return dead.count(e.to) != 0; }), out.end());
            for (Edge& e : out)
                e.locks.erase(std::remove_if(e.locks.begin(), e.locks.end(), [&](Node* n) { return dead.count(n) != 0; }), e.locks.end());
        }
        edges += out.size();
    }
    for (Node* node : dead) delete node;
}

extern "C"
{
void HookLocksIgnore() { Self()->ignoring = true; }

void HookLocksFollow() { Self()->ignoring = false; }

void HookLockSite(const LockSite* site) { Self()->nextSite = site; }

WALKED void HookLockAsk(void* lock) { AskFor(Self(), lock, FRAME); }

WALKED void HookLockTry(void* lock) { Begin(Self(), lock, FRAME); }

WALKED void HookLockTryFor(void* lock, int32_t milliseconds)
{
    if (milliseconds == -1) AskFor(Self(), lock, FRAME);
    else Begin(Self(), lock, FRAME);
}

void HookLockTaken(void* lock)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(lock);
    if (!key || t->pending != key) return;
    t->pending = 0;
    StopWaiting(t);
    int count = t->count.load(std::memory_order_relaxed);
    if (count == kMaxHeld) return Hit(kLocksHeld);
    t->held[count].lock.store(key, std::memory_order_relaxed);
    t->held[count].stack.store(t->pendingStack, std::memory_order_relaxed);
    t->held[count].site.store(t->pendingSite, std::memory_order_relaxed);
    t->held[count].away.store(false, std::memory_order_relaxed);
    t->count.store(count + 1, std::memory_order_release);
}

void HookLockTakenIf(int32_t taken, void* lock)
{
    LockThread* t = Self();
    if (taken & 0xFF) HookLockTaken(lock);
    else if (t->pending == reinterpret_cast<uintptr_t>(lock)) t->pending = 0;
}

void HookLockFree(void* lock)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(lock);
    int count = t->count.load(std::memory_order_relaxed), at = count - 1;
    while (at >= 0 && t->held[at].lock.load(std::memory_order_relaxed) != key) at--;
    if (at < 0 || !key) return;
    StopWaiting(t);
    for (; at + 1 < count; at++)
    {
        t->held[at].lock.store(t->held[at + 1].lock.load(std::memory_order_relaxed), std::memory_order_relaxed);
        t->held[at].stack.store(t->held[at + 1].stack.load(std::memory_order_relaxed), std::memory_order_relaxed);
        t->held[at].site.store(t->held[at + 1].site.load(std::memory_order_relaxed), std::memory_order_relaxed);
        t->held[at].away.store(t->held[at + 1].away.load(std::memory_order_relaxed), std::memory_order_relaxed);
    }
    t->count.store(count - 1, std::memory_order_release);
}

WALKED void HookLockWait(void* lock)
{
    LockThread* t = Self();
    if (!Begin(t, lock, FRAME)) return;
    SetAway(t, t->pending, true);
    // It is woken by a thread that has the lock, or by the time, and then
    // needs it back. So whoever has it now is already in the way.
    WaitHolding(t);
}

void HookLockWaited(void* lock)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(lock);
    if (!key || t->pending != key) return;
    t->pending = 0;
    StopWaiting(t);
    SetAway(t, key, false);
}

void LockCallFailed()
{
    LockThread* t = self;
    if (!t) return;
    t->ignoring = false;
    if (!t->pending) return;
    uintptr_t key = t->pending;
    t->pending = 0;
    StopWaiting(t);
    SetAway(t, key, false); // Wait takes the lock again before it throws
}
}
}
