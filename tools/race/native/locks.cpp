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
    // Semaphores that WaitAsync got in a method that this thread still runs, and
    // the place of that method on the stack. Guarded by lockGraph.
    struct Claim { uintptr_t semaphore, frame; };
    std::vector<Claim> claims;
    std::atomic<int> claimCount;
    uintptr_t runFrames[kMaxRuns];
    uintptr_t siteFrame, askFrame, suspendFrame; // of the last call to WaitAsync, and await
    const LockSite* askSite;
    uint32_t askStack;
    uintptr_t queued; // the waiter that the last one added
    uintptr_t releasing;
    uint64_t known[256];            // hashes of orders that are in the graph
};

// A semaphore doesn't know who has it, and any thread may release it. It works
// as a lock only if one thread can have it, and that one is who releases it.
struct Semaphore
{
    bool mutex;
    bool returned; // the thread that took it has released it
    bool shared;   // another one has, or for more than one: not a lock
    // For WaitAsync. One of these has it, or else a thread's list of locks says who.
    bool unknown;       // we can't tell
    LockThread* claim;  // a method that this thread runs, and that hasn't suspended
    uintptr_t holder;   // the task of an async method
    uintptr_t picked;   // the waiter that the last Release gave it to
    bool ended;         // which is over, so whoever reads its result has it
    uint32_t stack;     // where
    const LockSite* site;
    uint64_t epoch;     // changes with who has it
};

// The task that WaitAsync returns when it has to wait.
struct Waiter
{
    uintptr_t semaphore;
    uintptr_t task; // of the async method that awaits it, or 0
    uint32_t stack;
    const LockSite* site;
    uint64_t serial;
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
std::vector<uint64_t> suspects;
std::unordered_map<uintptr_t, Waiter> waiters;
std::unordered_multimap<uintptr_t, uintptr_t> holders; // from the task of an async method to its semaphores
std::atomic<size_t> waiterCount, holderCount, endedCount;          // to know without the lock that there are none
size_t edges;
uint64_t serials;

// Which task needs which other one before it can end. Those of a task go when it
// ends, and an async method has only its last await. It has room for a limited
// number, so with many tasks that wait at once some deadlocks can be missed. Any
// old ones do no harm: a task that has ended isn't run by any thread.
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

Needs& NeedsAt(uintptr_t task) { return needs[(task >> 3) * 0x9E3779B97F4A7C15ull >> 55]; }

void Need(uintptr_t task, uintptr_t on, bool only = false)
{
    Needs& n = NeedsAt(task);
    std::lock_guard<Needs> hold(n);
    int at = -1;
    for (int i = 0; i < Needs::kSize; i++)
    {
        if (only && n.pairs[i].task == task) n.pairs[i] = {};
        if (at < 0 && !n.pairs[i].task) at = i;
    }
    n.pairs[at < 0 ? n.next++ % Needs::kSize : at] = {task, on};
}

void NeedNothing(uintptr_t task)
{
    Needs& n = NeedsAt(task);
    std::lock_guard<Needs> hold(n);
    for (auto& p : n.pairs) if (p.task == task) p = {};
}

// Notes who has a semaphore now: a method that t runs, or a task, or nobody we know.
void Give(uintptr_t semaphore, LockThread* t, uintptr_t frame, uintptr_t task)
{
    auto found = semaphores.find(semaphore);
    if (found == semaphores.end()) return;
    Semaphore& s = found->second;
    if (s.claim)
    {
        auto& c = s.claim->claims;
        c.erase(std::remove_if(c.begin(), c.end(), [&](const LockThread::Claim& x) { return x.semaphore == semaphore; }), c.end());
        s.claim->claimCount = c.size();
    }
    if (s.holder)
    {
        auto range = holders.equal_range(s.holder);
        for (auto i = range.first; i != range.second; ++i)
            if (i->second == semaphore) { holders.erase(i); break; }
    }
    if (s.ended) s.ended = false, endedCount--;
    s.claim = t;
    s.holder = task;
    s.unknown = !t && !task;
    s.epoch = ++serials;
    if (t) t->claims.push_back({semaphore, frame}), t->claimCount = t->claims.size();
    if (task) holders.insert({task, semaphore});
    holderCount = holders.size();
}

// The task is over or about to be, and nobody is known to wait for it. Whoever
// reads its result has the semaphore.
void GiveToReader(uintptr_t semaphore, uintptr_t task)
{
    Give(semaphore, nullptr, 0, task);
    auto s = semaphores.find(semaphore);
    if (s != semaphores.end()) s->second.ended = true, endedCount++;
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
        while (!thread->claims.empty()) Give(thread->claims.back().semaphore, nullptr, 0, 0);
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
    t->siteFrame = t->askFrame = t->suspendFrame = t->releasing = t->queued = 0;
    t->askSite = nullptr;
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

// Someone that keeps another one waiting: a thread, or an async method that no
// thread runs right now.
struct Blocker
{
    LockThread* thread;
    uintptr_t task;
    LockStep::Kind kind;    // what it has: a lock, or the task that it runs, or itself
    uintptr_t lock;
    bool indirect;
    LockStep::Kind asked;   // what the other one waits for
    const Waiter* through;  // and this is the task that waits for the lock in its place

    bool operator==(const Blocker& b) const { return thread == b.thread && task == b.task; }
};

LockThread* RunnerOf(uintptr_t task)
{
    for (LockThread* t : threads)
        for (int i = 0; i < t->runCount; i++)
            if (t->runs[i] == task) return t;
    return nullptr;
}

// Who has a lock, unless that can't be told.
bool FindHolder(uintptr_t lock, const LockThread* asker, LockStep::Kind asked, const Waiter* through, std::vector<Blocker>& found)
{
    const Semaphore* s = FindSemaphore(lock);
    Blocker b{nullptr, 0, LockStep::Lock, lock, false, asked, through};
    if (s && (s->shared || s->unknown || s->ended)) return false;
    if (s && s->claim) b.thread = s->claim;
    else if (s && s->holder)
    {
        b.thread = RunnerOf(s->holder);
        if (!b.thread) b.task = s->holder;
    }
    for (LockThread* u : threads)
        for (int i = 0; !b.thread && !b.task && (u != asker || CountsOnly(lock)) && i < u->count; i++)
            if (u->held[i].lock == lock && !u->held[i].away) b.thread = u;
    if (!b.thread && !b.task) return false;
    found.push_back(b);
    return true;
}

std::vector<uintptr_t> NeedsOf(uintptr_t task)
{
    std::vector<uintptr_t> all;
    Needs& n = NeedsAt(task);
    std::lock_guard<Needs> hold(n);
    for (auto& p : n.pairs) if (p.task == task) all.push_back(p.on);
    return all;
}

// Every one of a task's needs has to end first, so any of them that never does
// is enough. That isn't so for WhenAny, which is why it isn't in there.
void FindRunners(uintptr_t task, LockStep::Kind kind, bool indirect, std::unordered_set<uintptr_t>& seen, std::vector<Blocker>& found)
{
    if (!seen.insert(task).second || seen.size() > 1000) return;
    bool runs = false;
    for (LockThread* u : threads)
        for (int i = 0; i < u->runCount; i++)
            if (u->runs[i] == task) found.push_back({u, 0, kind, 0, indirect, kind, nullptr}), runs = true;
    if (runs) return;
    auto waiter = waiters.find(task);
    if (waiter != waiters.end())
    {
        FindHolder(waiter->second.semaphore, nullptr, kind, &waiter->second, found);
        return;
    }
    for (uintptr_t on : NeedsOf(task)) FindRunners(on, kind, true, seen, found);
}

std::vector<Blocker> FindBlockers(const Blocker& b)
{
    std::vector<Blocker> found;
    std::unordered_set<uintptr_t> seen;
    if (b.task)
    {
        for (uintptr_t on : NeedsOf(b.task))
        {
            auto waiter = waiters.find(on);
            if (waiter == waiters.end()) FindRunners(on, LockStep::Task, false, seen, found);
            else FindHolder(waiter->second.semaphore, nullptr, LockStep::Lock, &waiter->second, found);
        }
        return found;
    }
    const LockThread* t = b.thread;
    uintptr_t lock = t->waiting;
    if (lock && FindHolder(lock, t, LockStep::Lock, nullptr, found)) return found;
    for (int i = 0; i < t->waitCount; i++) FindRunners(t->waits[i], t->joining ? LockStep::Thread : LockStep::Task, false, seen, found);
    return found;
}

struct Search
{
    std::vector<uint64_t> now;
    std::vector<Blocker> path; // each blocks the one before
    std::unordered_set<uintptr_t> done;

    void Visit(const Blocker& b)
    {
        uintptr_t id = b.task ? b.task : reinterpret_cast<uintptr_t>(b.thread);
        if (done.count(id)) return;
        auto from = std::find(path.begin(), path.end(), b);
        if (from != path.end())
        {
            std::vector<Blocker> circle(from, path.end());
            circle[0] = b;
            return Found(circle);
        }
        path.push_back(b);
        for (const Blocker& next : FindBlockers(b)) Visit(next);
        path.pop_back();
        done.insert(id);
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
            const Semaphore* s = FindSemaphore(c.lock);
            uint64_t seen = c.thread ? Mix(Mix(2, c.thread->serial), c.thread->turn) : 5;
            if (s) seen = Mix(seen, s->epoch);
            if (c.through) seen = Mix(seen, c.through->serial);
            now.push_back(seen);
            same &= std::find(suspects.begin(), suspects.end(), seen) != suspects.end();
            key += seen;
        }
        // To wait for itself it has to be the only one that could release it.
        const Blocker& first = circle[0];
        const Semaphore* own = circle.size() == 1 && first.asked == LockStep::Lock ? FindSemaphore(first.lock) : nullptr;
        if (own && !own->mutex && !own->returned) return;
        if (!same || !reported.insert(key).second) return;
        LockCycle cycle{true, {}};
        for (size_t i = 0; i < circle.size(); i++)
        {
            const Blocker &c = circle[i], &next = circle[(i + 1) % circle.size()];
            const LockThread* t = c.thread;
            const Semaphore* s = FindSemaphore(c.lock);
            uint32_t holds = 0;
            const LockSite* site = nullptr;
            uintptr_t type = 0;
            if (s && (s->claim || s->holder)) holds = s->stack, site = s->site, type = *reinterpret_cast<uintptr_t*>(c.lock);
            for (int h = 0; t && c.lock && h < t->count; h++)
                if (t->held[h].lock == c.lock && !holds) holds = t->held[h].stack, site = t->held[h].site, type = t->held[h].type;
            uint32_t asks = t ? t->pendingStack : next.asked == LockStep::Lock ? next.through->stack : 0;
            const LockSite* asksSite = t ? t->pendingSite : next.asked == LockStep::Lock ? next.through->site : nullptr;
            LockStep step = Describe(t ? t->id : 0, holds, asks, t && t->waiting && IsAway(t, t->waiting), site, asksSite, type);
            if (next.through && next.asked != LockStep::Lock)
            {
                step.wanted.count = StackFrames(next.through->stack, step.wanted.frames);
                step.wantedSite = next.through->site;
            }
            step.holdsKind = c.kind;
            step.asksKind = next.asked;
            step.indirect = c.indirect;
            step.semaphore = CountsOnly(c.lock);
            cycle.steps.push_back(step);
        }
        report(std::move(cycle));
    }
};

// Whether the code that t runs belongs to who has the semaphore: to the async
// method itself, or to one that it awaits.
bool IsMine(const LockThread* t, const Semaphore& s)
{
    if (s.claim) return s.claim == t;
    if (!s.holder) return false;
    std::unordered_set<uintptr_t> seen;
    std::vector<Blocker> found;
    FindRunners(s.holder, LockStep::Task, false, seen, found);
    return std::any_of(found.begin(), found.end(), [&](const Blocker& b) { return b.thread == t; });
}

// An async method or task has ended. What it still has goes to who waits for
// it, as with a LockAsync that returns something to dispose of.
void PassOn(uintptr_t semaphore, uintptr_t task)
{
    for (LockThread* t : threads)
        for (int i = 0; i < t->waitCount; i++)
            if (t->waits[i] == task) return Give(semaphore, t, t->pendingFrame, 0);
    uintptr_t next = 0;
    for (Needs& n : needs)
    {
        std::lock_guard<Needs> hold(n);
        for (auto& p : n.pairs) if (p.on == task) next = p.task;
    }
    if (next) Give(semaphore, nullptr, 0, next);
    else GiveToReader(semaphore, task);
}
}

void InitializeLocks(void (*to)(LockCycle&&)) { report = to; }

void FindStuckThreads()
{
    std::lock_guard<std::mutex> hold(lockGraph);
    Search search;
    for (LockThread* t : threads) search.Visit({t, 0, LockStep::Lock, 0, false, LockStep::Lock, nullptr});
    for (auto& [task, semaphore] : holders)
        if (!RunnerOf(task)) search.Visit({nullptr, task, LockStep::Lock, semaphore, false, LockStep::Lock, nullptr});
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
    for (auto& [task, semaphore] : holders) all.insert(task);
    for (auto& [task, waiter] : waiters) all.insert(task), all.insert(waiter.semaphore), all.insert(waiter.task);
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
        for (auto& c : t->claims) c.semaphore = now(c.semaphore);
        t->claims.erase(std::remove_if(t->claims.begin(), t->claims.end(), [](const LockThread::Claim& c) { return !c.semaphore; }), t->claims.end());
        t->claimCount = t->claims.size();
        if (t->releasing) t->releasing = now(t->releasing);
        if (t->queued) t->queued = now(t->queued);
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
        if (uintptr_t to = now(lock))
        {
            alive[to] = semaphore;
            alive[to].picked = now(semaphore.picked);
            // A method that is gone, and never released it, doesn't have it.
            if (semaphore.holder && !(alive[to].holder = now(semaphore.holder))) alive[to].unknown = true, alive[to].ended = false;
        }
    semaphores.swap(alive);
    holders.clear();
    for (auto& [lock, semaphore] : semaphores)
        if (semaphore.holder) holders.insert({semaphore.holder, lock});
    holderCount = holders.size();
    endedCount = std::count_if(semaphores.begin(), semaphores.end(), [](auto& s) { return s.second.ended; });
    std::unordered_map<uintptr_t, Waiter> waiting;
    for (auto& [task, waiter] : waiters)
        if (uintptr_t to = now(task), lock = now(waiter.semaphore); to && lock)
            waiting[to] = {lock, now(waiter.task), waiter.stack, waiter.site, waiter.serial};
    waiters.swap(waiting);
    waiterCount = waiters.size();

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

// The place of the method that called the hook, which is the same for every
// call from there.
#if defined(__aarch64__) || defined(_M_ARM64)
#define CALLER reinterpret_cast<uintptr_t>(*reinterpret_cast<void**>(FRAME))
#else
#define CALLER reinterpret_cast<uintptr_t>(FRAME)
#endif

void HookLockSite(const LockSite* site)
{
    LockThread* t = Self();
    t->nextSite = site;
    t->siteFrame = CALLER;
}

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
        bool mine = had || IsMine(t, s->second);
        if (count != 1 || (!mine && !s->second.unknown && !s->second.ended)) s->second.shared = true;
        else if (mine && !s->second.returned)
        {
            // Now it is known to work as a lock, which earlier orders waited for.
            s->second.returned = true;
            auto node = nodes.find(key);
            if (node != nodes.end())
                for (const Edge& e : node->second->out) ReportCircle(node->second, e);
        }
        if (s->second.claim || s->second.holder) Give(key, nullptr, 0, 0);
        s->second.unknown = false;
        s->second.picked = 0;
    }
    t->releasing = key;
    HookLockFree(semaphore);
}

void HookSemaphoreFreed() { Self()->releasing = 0; }

WALKED void HookSemaphoreAskAsync(void* semaphore)
{
    LockThread* t = Self();
    t->askSite = t->nextSite;
    t->askFrame = t->siteFrame;
    t->nextSite = nullptr;
    t->queued = 0;
    t->askStack = report ? SaveStack(FRAME) : 0;
}

void HookSemaphoreTakenAsync(int32_t taken, void* semaphore)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(semaphore);
    if (!report || !(taken & 0xFF) || t->queued || t->pending == key) return;
    std::lock_guard<std::mutex> hold(lockGraph);
    auto s = semaphores.find(key);
    if (s == semaphores.end() || s->second.shared) return;
    s->second.stack = t->askStack;
    s->second.site = t->askSite;
    Give(key, t->askSite ? t : nullptr, t->askFrame, 0);
}

void HookSemaphoreQueued(void* waiter, void* semaphore)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(semaphore);
    t->queued = reinterpret_cast<uintptr_t>(waiter);
    if (!report || t->pending == key) return; // Wait, which got in line behind WaitAsync
    std::lock_guard<std::mutex> hold(lockGraph);
    const Semaphore* s = FindSemaphore(key);
    if (!s || s->shared) return;
    waiters[reinterpret_cast<uintptr_t>(waiter)] = {key, 0, t->askStack, t->askSite, ++serials};
    waiterCount = waiters.size();
}

// With a time limit or a CancellationToken this isn't the waiter but a task
// around it, which then has the semaphore if the waiter gets it. But it isn't
// stuck without it, so this is no need of the task.
void HookSemaphoreResult(void* task)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(task);
    if (!t->queued || t->queued == key) return;
    std::lock_guard<std::mutex> hold(lockGraph);
    auto w = waiters.find(t->queued);
    if (w != waiters.end())
    {
        w->second.task = key;
        return;
    }
    // It has got the semaphore in the meantime. The task around it may even be
    // over, and what ran on the way isn't all known. But nobody else can have it,
    // since the caller doesn't have the task yet.
    for (auto& s : semaphores)
        if (s.second.picked == t->queued) return GiveToReader(s.first, key);
}

// It was its turn, or it gave up.
void HookSemaphoreUnqueued(void* semaphore, void* waiter)
{
    LockThread* t = Self();
    uintptr_t key = reinterpret_cast<uintptr_t>(semaphore);
    if (!waiterCount.load(std::memory_order_relaxed)) return;
    std::lock_guard<std::mutex> hold(lockGraph);
    auto w = waiters.find(reinterpret_cast<uintptr_t>(waiter));
    if (w == waiters.end()) return;
    auto s = semaphores.find(key);
    if (t->releasing == key && s != semaphores.end())
    {
        s->second.picked = w->first;
        s->second.stack = w->second.stack;
        s->second.site = w->second.site;
        if (w->second.task) Give(key, nullptr, 0, w->second.task);
        else GiveToReader(key, w->first);
    }
    waiters.erase(w);
    waiterCount = waiters.size();
}

void HookSuspending() { Self()->suspendFrame = CALLER; }

void HookSuspended(void* task)
{
    LockThread* t = Self();
    uintptr_t frame = t->suspendFrame;
    t->suspendFrame = 0;
    if (!t->claimCount.load(std::memory_order_relaxed)) return;
    std::lock_guard<std::mutex> hold(lockGraph);
    // Its own, and those of methods that it called and that have returned. A
    // method further up the stack keeps what it has.
    std::vector<LockThread::Claim> claims = t->claims;
    for (auto& c : claims)
        if (c.frame <= frame) Give(c.semaphore, nullptr, 0, reinterpret_cast<uintptr_t>(task));
}

void HookTaskEnded(void* task)
{
    LockThread* t = Self();
    if (!report) return;
    NeedNothing(reinterpret_cast<uintptr_t>(task));
    if (!t->claimCount.load(std::memory_order_relaxed) && !holderCount.load(std::memory_order_relaxed)) return;
    uintptr_t key = reinterpret_cast<uintptr_t>(task);
    std::lock_guard<std::mutex> hold(lockGraph);
    std::vector<uintptr_t> has;
    auto range = holders.equal_range(key);
    for (auto i = range.first; i != range.second; ++i) has.push_back(i->second);
    for (int i = 0; i < t->runCount; i++)
        if (t->runs[i] == key)
            for (auto& c : t->claims) if (c.frame < t->runFrames[i]) has.push_back(c.semaphore);
    for (uintptr_t semaphore : has) PassOn(semaphore, key);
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
    t->runFrames[count] = CALLER;
    t->runCount.store(count + 1, std::memory_order_release);
}

void HookTaskRead(void* task)
{
    if (!endedCount.load(std::memory_order_relaxed)) return;
    LockThread* t = Self();
    uintptr_t frame = CALLER;
    std::lock_guard<std::mutex> hold(lockGraph);
    std::vector<uintptr_t> has;
    auto range = holders.equal_range(reinterpret_cast<uintptr_t>(task));
    for (auto i = range.first; i != range.second; ++i)
        if (semaphores[i->second].ended) has.push_back(i->second);
    for (uintptr_t semaphore : has) Give(semaphore, t, frame, 0);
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

void HookAwaits(void* task, void* on)
{
    if (!report || !task || !on) return;
    HookRunDone(task);
    Need(reinterpret_cast<uintptr_t>(task), reinterpret_cast<uintptr_t>(on), true);
    if (!waiterCount.load(std::memory_order_relaxed)) return;
    std::lock_guard<std::mutex> hold(lockGraph);
    auto w = waiters.find(reinterpret_cast<uintptr_t>(on));
    if (w != waiters.end()) w->second.task = reinterpret_cast<uintptr_t>(task);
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
