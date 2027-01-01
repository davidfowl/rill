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
constexpr int kMaxRuns = 64;   // tasks that run inside each other on one thread
constexpr int kMaxWaits = 64;  // tasks that one thread waits for at once
constexpr uintptr_t kNoLock = 1; // pending, when it's for a task or thread
constexpr uintptr_t kThisThread = 1;
constexpr uintptr_t kHookFrame = 512; // at most, in bytes

void (*report)(LockCycle&&);

struct Held
{
    std::atomic<uintptr_t> lock;
    std::atomic<uint32_t> stack;
    std::atomic<const LockSite*> site;
    std::atomic<uintptr_t> type;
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
    bool again; // pending is a semaphore that it took before, so someone else has to release it first

    std::atomic<uintptr_t> waiting; // for this lock, while it holds up others
    std::atomic<int> runCount;      // the tasks it runs and the thread it is
    std::atomic<uintptr_t> runs[kMaxRuns];
    std::atomic<int> waitCount;     // for all of these tasks, or for one thread
    std::atomic<uintptr_t> waits[kMaxWaits];
    std::atomic<bool> joining;
    uintptr_t gathering;            // what waits for tasks: a task, or kThisThread
    std::atomic<uint64_t> turn;     // changes whenever waiting does
    uint64_t known[256];            // hashes of orders that are in the graph
};

// A semaphore doesn't know who has it, and any thread may release it. It works
// as a lock only if one thread can have it, and that one is who releases it.
struct Semaphore
{
    bool mutex;
    bool returned; // the thread that took it has released it
    bool shared;   // another one has, or for more than one: not a lock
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
std::unordered_map<uintptr_t, Semaphore> semaphores;
std::unordered_set<uint64_t> reported;
std::vector<std::pair<LockThread*, uint64_t>> suspects;
size_t edges;
uint64_t serials;

// Which task needs which other one before it can end. Full of old ones, which
// do no harm: a task that has ended isn't run by any thread. It has room for a
// limited number, so with many tasks some deadlocks can be missed.
struct Needs
{
    static constexpr int kSize = 8;
    std::atomic_flag busy = ATOMIC_FLAG_INIT;
    uint8_t next = 0;
    struct { uintptr_t task, on; } pairs[kSize];
    void lock() { while (busy.test_and_set(std::memory_order_acquire)) YieldThread(); }
    void unlock() { busy.clear(std::memory_order_release); }
};
constexpr int kNeeds = 512;
Needs needs[kNeeds];

void Need(uintptr_t task, uintptr_t on)
{
    Needs& n = needs[(task >> 3) * 0x9E3779B97F4A7C15ull >> 55];
    std::lock_guard<Needs> hold(n);
    n.pairs[n.next++ % Needs::kSize] = {task, on};
}

struct LockThreadHolder
{
    LockThread* thread = nullptr;
    ~LockThreadHolder()
    {
        if (!thread) return;
        std::lock_guard<std::mutex> hold(lockGraph);
        thread->count = 0;
        thread->waiting = 0;
        thread->runCount = 0;
        thread->waitCount = 0;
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
    t->gathering = 0;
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

const Semaphore* FindSemaphore(uintptr_t lock)
{
    auto s = semaphores.find(lock);
    return s == semaphores.end() ? nullptr : &s->second;
}

bool CountsOnly(uintptr_t lock)
{
    const Semaphore* s = FindSemaphore(lock);
    return s && !s->mutex;
}

// For an order of locks that only could go wrong, the semaphores in it have to
// be known to work as locks.
bool AllLocks(const std::vector<const Edge*>& path)
{
    for (const Edge* e : path)
    {
        const Semaphore* s = FindSemaphore(e->to->lock);
        if (s && !s->mutex && (s->shared || !s->returned)) return false;
    }
    return true;
}

bool IsAway(const LockThread* t, uintptr_t lock)
{
    for (int i = 0; i < t->count; i++)
        if (t->held[i].lock == lock && t->held[i].away) return true;
    return false;
}

void ReportCircle(const Node* from, const Edge& edge)
{
    std::vector<const Edge*> path{&edge};
    if (!Close(path, from) || !AllLocks(path)) return;
    uint64_t key = 0;
    for (const Edge* e : path) key += Mix(Mix(1, e->holds), e->asks);
    if (!reported.insert(key).second) return;
    LockCycle cycle{false, {}};
    for (size_t s = 0; s < path.size(); s++)
    {
        const Edge* e = path[s];
        const Node* holding = path[(s + path.size() - 1) % path.size()]->to;
        LockStep step = Describe(e->thread, e->holds, e->asks, e->back, e->holdsSite, e->asksSite, holding->type);
        step.semaphore = CountsOnly(holding->lock);
        cycle.steps.push_back(step);
    }
    report(std::move(cycle));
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
        if (from == to) continue; // a semaphore that this thread already has
        uint32_t holds = t->held[i].stack;
        const LockSite* site = t->held[i].site;
        bool have = false;
        for (Edge& e : from->out) have |= e.to == to && e.serial == t->serial && e.locks == held;
        if (have) continue;
        from->out.push_back({to, t->serial, t->id, holds, stack, site, t->pendingSite, IsAway(t, lock), held});
        edges++;
        ReportCircle(from, from->out.back());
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
    t->again = false;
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
    if (!any && !t->runCount.load(std::memory_order_relaxed)) return; // it can't keep anyone waiting
    uint64_t& known = t->known[order >> 56];
    if (any && known != order)
    {
        known = order;
        Remember(t, t->pending, t->pendingStack);
    }
    t->turn.fetch_add(1);
    t->waiting.store(t->pending);
}

bool Has(const LockThread* t, uintptr_t lock)
{
    int count = t->count.load(std::memory_order_relaxed);
    for (int i = 0; i < count; i++)
        if (t->held[i].lock.load(std::memory_order_relaxed) == lock) return true;
    return false;
}

void AskFor(LockThread* t, void* lock, void* frame)
{
    if (!Begin(t, lock, frame)) return;
    if (!Has(t, t->pending)) WaitHolding(t);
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

void WaitFor(LockThread* t, void* task)
{
    int count = t->waitCount.load(std::memory_order_relaxed);
    if (count == kMaxWaits) return;
    t->waits[count].store(reinterpret_cast<uintptr_t>(task), std::memory_order_relaxed);
    t->waitCount.store(count + 1);
    t->turn.fetch_add(1);
}

void StopWaitingForTasks(LockThread* t)
{
    t->gathering = 0;
    if (!t->waitCount.load(std::memory_order_relaxed)) return;
    t->waitCount.store(0);
    t->turn.fetch_add(1);
}

// What keeps a thread waiting, and who could end that.
struct Blocker
{
    LockThread* thread;
    LockStep::Kind kind;
    uintptr_t lock;
    bool indirect;
};

// Every one of a task's needs has to end first, so any of them that never does
// is enough. That isn't so for WhenAny, which is why it isn't in there.
void FindRunners(uintptr_t task, LockStep::Kind kind, bool indirect, std::unordered_set<uintptr_t>& seen, std::vector<Blocker>& found)
{
    if (!seen.insert(task).second || seen.size() > 1000) return;
    bool runs = false;
    for (LockThread* u : threads)
        for (int i = 0; i < u->runCount; i++)
            if (u->runs[i] == task) found.push_back({u, kind, 0, indirect}), runs = true;
    if (runs) return;
    std::vector<uintptr_t> next;
    {
        Needs& n = needs[(task >> 3) * 0x9E3779B97F4A7C15ull >> 55];
        std::lock_guard<Needs> hold(n);
        for (auto& p : n.pairs) if (p.task == task) next.push_back(p.on);
    }
    for (uintptr_t on : next) FindRunners(on, kind, true, seen, found);
}

std::vector<Blocker> FindBlockers(const LockThread* t)
{
    std::vector<Blocker> found;
    if (uintptr_t lock = t->waiting)
    {
        const Semaphore* s = FindSemaphore(lock);
        bool counts = CountsOnly(lock); // so that its own thread waits for it as well
        if (!s || !s->shared)
            for (LockThread* u : threads)
                for (int i = 0; (u != t || counts) && i < u->count; i++)
                    if (u->held[i].lock == lock && !u->held[i].away) return {{u, LockStep::Lock, lock, false}};
    }
    std::unordered_set<uintptr_t> seen;
    for (int i = 0; i < t->waitCount; i++) FindRunners(t->waits[i], t->joining ? LockStep::Thread : LockStep::Task, false, seen, found);
    return found;
}

struct Search
{
    std::vector<std::pair<LockThread*, uint64_t>> now;
    std::unordered_set<LockThread*> done;
    std::vector<Blocker> path; // each blocks the one before

    void Visit(const Blocker& b)
    {
        if (done.count(b.thread)) return;
        auto from = std::find_if(path.begin(), path.end(), [&](const Blocker& p) { return p.thread == b.thread; });
        if (from != path.end())
        {
            std::vector<Blocker> circle(from, path.end());
            circle[0] = b;
            return Found(circle);
        }
        path.push_back(b);
        for (const Blocker& next : FindBlockers(b.thread)) Visit(next);
        path.pop_back();
        done.insert(b.thread);
    }

    void Found(const std::vector<Blocker>& circle)
    {
        // The threads were read one after the other while they ran, so this may
        // be a mix of moments. If all of them still wait in the same turn at
        // the next look, none has moved in between, and none ever will.
        bool same = true;
        uint64_t key = 2;
        for (const Blocker& c : circle)
        {
            std::pair<LockThread*, uint64_t> seen{c.thread, c.thread->turn};
            now.push_back(seen);
            same &= std::find(suspects.begin(), suspects.end(), seen) != suspects.end();
            key += Mix(Mix(2, c.thread->serial), seen.second);
        }
        if (!same || !reported.insert(key).second) return;
        LockCycle cycle{true, {}};
        for (size_t i = 0; i < circle.size(); i++)
        {
            const Blocker& c = circle[i];
            LockThread* t = c.thread;
            uint32_t holds = 0;
            const LockSite* site = nullptr;
            uintptr_t type = 0;
            for (int h = 0; c.lock && h < t->count; h++)
                if (t->held[h].lock == c.lock && !holds) holds = t->held[h].stack, site = t->held[h].site, type = t->held[h].type;
            LockStep step = Describe(t->id, holds, t->pendingStack, t->waiting && IsAway(t, t->waiting), site, t->pendingSite, type);
            step.holdsKind = c.kind;
            step.asksKind = circle[(i + 1) % circle.size()].kind;
            step.indirect = c.indirect;
            step.semaphore = CountsOnly(c.lock);
            cycle.steps.push_back(step);
        }
        report(std::move(cycle));
    }
};
}

void InitializeLocks(void (*to)(LockCycle&&)) { report = to; }

void FindStuckThreads()
{
    std::lock_guard<std::mutex> hold(lockGraph);
    Search search;
    for (LockThread* t : threads) search.Visit({t, LockStep::Lock, 0, false});
    suspects.swap(search.now);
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
    for (auto& [lock, semaphore] : semaphores) all.insert(lock);
    for (LockThread* t : threads)
    {
        for (int i = 0; i < t->count; i++) all.insert(t->held[i].lock);
        if (t->pending && t->pending != kNoLock) all.insert(t->pending);
        for (int i = 0; i < t->runCount; i++) all.insert(t->runs[i]);
        for (int i = 0; i < t->waitCount; i++) all.insert(t->waits[i]);
        if (t->gathering && t->gathering != kThisThread) all.insert(t->gathering);
    }
    for (Needs& n : needs)
        for (auto& p : n.pairs) all.insert(p.task), all.insert(p.on);
    all.erase(0);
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
            to.type = t->held[i].type.load();
            to.lock = lock;
        }
        t->count = kept;
        if (t->pending && t->pending != kNoLock) t->pending = now(t->pending);
        for (int i = 0; i < t->runCount; i++) t->runs[i] = now(t->runs[i]);
        for (int i = 0; i < t->waitCount; i++) t->waits[i] = now(t->waits[i]);
        if (t->gathering && t->gathering != kThisThread) t->gathering = now(t->gathering);
        if (t->waiting) t->waiting = now(t->waiting);
        std::fill(std::begin(t->known), std::end(t->known), 0);
    }

    std::vector<std::pair<uintptr_t, uintptr_t>> pairs;
    for (Needs& n : needs)
        for (int i = 0; i < Needs::kSize; i++)
        {
            auto& p = n.pairs[(n.next + i) % Needs::kSize]; // the oldest first
            uintptr_t task = now(p.task), on = now(p.on);
            if (task && on) pairs.push_back({task, on});
            p = {};
        }
    for (auto& p : pairs) Need(p.first, p.second);

    std::unordered_map<uintptr_t, Semaphore> alive;
    for (auto& [lock, semaphore] : semaphores)
        if (uintptr_t to = now(lock)) alive[to] = semaphore;
    semaphores.swap(alive);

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
    if (t->again) HookLockFree(lock);
    int count = t->count.load(std::memory_order_relaxed);
    if (count == kMaxHeld) return Hit(kLocksHeld);
    t->held[count].lock.store(key, std::memory_order_relaxed);
    t->held[count].stack.store(t->pendingStack, std::memory_order_relaxed);
    t->held[count].site.store(t->pendingSite, std::memory_order_relaxed);
    t->held[count].away.store(false, std::memory_order_relaxed);
    t->held[count].type.store(*static_cast<uintptr_t*>(lock), std::memory_order_relaxed);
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
        t->held[at].type.store(t->held[at + 1].type.load(std::memory_order_relaxed), std::memory_order_relaxed);
    }
    t->count.store(count - 1, std::memory_order_release);
}

void HookSemaphoreMade(void* semaphore, int32_t count)
{
    if (!report || count != 1) return;
    std::lock_guard<std::mutex> hold(lockGraph);
    semaphores[reinterpret_cast<uintptr_t>(semaphore)] = {};
}

void HookMutexMade(void* mutex)
{
    if (!report) return;
    std::lock_guard<std::mutex> hold(lockGraph);
    semaphores[reinterpret_cast<uintptr_t>(mutex)] = {true};
}

WALKED void HookSemaphoreAsk(void* semaphore, int32_t milliseconds, void* cancellation)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(semaphore);
    Semaphore s;
    {
        std::lock_guard<std::mutex> hold(lockGraph);
        const Semaphore* found = FindSemaphore(key);
        s = found ? *found : Semaphore{false, false, true};
    }
    bool had = Has(t, key), forever = milliseconds == -1 && !cancellation;
    if (s.shared)
    {
        t->nextSite = nullptr;
        if (had) HookLockFree(semaphore); // someone else released it
    }
    else if (Begin(t, semaphore, FRAME))
    {
        // Before .NET 10, the locks inside Wait are followed from Wait itself, whose
        // place on the stack is the same. They are nested all the same. On Arm64 the
        // place also depends on the size of the hook's own frame.
        t->pendingFrame += kHookFrame;
        t->again = had && !s.mutex;
        // Having one already is no proof that it waits for itself, unless
        // it's known that nobody else releases it.
        if (forever && (!had || (!s.mutex && s.returned))) WaitHolding(t);
    }
}

void HookSemaphoreFree(void* semaphore, int32_t count)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(semaphore);
    bool had = Has(t, key);
    {
        std::lock_guard<std::mutex> hold(lockGraph);
        auto s = semaphores.find(key);
        if (s == semaphores.end()) return;
        if (!had || count != 1) s->second.shared = true;
        else if (!s->second.returned)
        {
            // Now it is known to work as a lock, which earlier orders waited for.
            s->second.returned = true;
            auto node = nodes.find(key);
            if (node != nodes.end())
                for (const Edge& e : node->second->out) ReportCircle(node->second, e);
        }
    }
    HookLockFree(semaphore);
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

void HookRun(void* task)
{
    LockThread* t = Self();
    int count = t->runCount.load(std::memory_order_relaxed);
    if (!report || !task || count == kMaxRuns) return;
    t->runs[count].store(reinterpret_cast<uintptr_t>(task), std::memory_order_relaxed);
    t->runCount.store(count + 1, std::memory_order_release);
}

void HookRunThrough(void** task) { HookRun(*task); }

void HookRunDone(void* task)
{
    LockThread* t = Self();
    for (int i = t->runCount.load(std::memory_order_relaxed) - 1; i >= 0; i--)
        if (t->runs[i].load(std::memory_order_relaxed) == reinterpret_cast<uintptr_t>(task)) return t->runCount.store(i, std::memory_order_release);
}

// One that can be cancelled or takes a limited time isn't stuck.
WALKED void HookThreadWait(void* thread, int32_t milliseconds)
{
    LockThread* t = Self();
    if (milliseconds != -1 || !Begin(t, reinterpret_cast<void*>(kNoLock), FRAME)) return;
    t->joining = true;
    WaitFor(t, thread);
}

WALKED void HookTaskWait(int32_t milliseconds, void* cancellation)
{
    LockThread* t = Self();
    if (milliseconds != -1 || cancellation || !Begin(t, reinterpret_cast<void*>(kNoLock), FRAME)) return;
    t->joining = false;
    t->gathering = kThisThread;
}

void HookGather(void* promise) { Self()->gathering = reinterpret_cast<uintptr_t>(promise); }

void HookTaskAwaited(void* task)
{
    LockThread* t = Self();
    if (t->gathering == kThisThread) WaitFor(t, task);
    else if (t->gathering && report) Need(t->gathering, reinterpret_cast<uintptr_t>(task));
}

void HookTaskWaited()
{
    LockThread* t = Self();
    if (t->pending == kNoLock) t->pending = 0;
    StopWaitingForTasks(t);
}

void HookDepends(void* task, void* on)
{
    if (!report || !task || !on) return;
    HookRunDone(task); // whoever goes on with it can be another thread
    Need(reinterpret_cast<uintptr_t>(task), reinterpret_cast<uintptr_t>(on));
}

void HookContinues(void* task, void* on, void* cancellation)
{
    if (!cancellation) HookDepends(task, on);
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
    StopWaitingForTasks(t);
    SetAway(t, key, false); // Wait takes the lock again before it throws
}
}
}
