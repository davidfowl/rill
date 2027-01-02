// What locks.cpp, lock_order.cpp, semaphores.cpp and stuck.cpp share: who has
// which lock, who waits for what, and in which orders locks were taken.
//
// Each thread writes down its own state without a lock. Everything else is
// guarded by lockGraph, which is held only for short work that can't start a GC.
// Objects are known by their address, which each GC changes.
#pragma once
#include "locks.h"
#include "mutex.h"

#include <array>
#include <atomic>
#include <cstdint>
#include <memory>
#include <unordered_map>
#include <unordered_set>
#include <vector>

namespace race
{
constexpr int kMaxHeld = 32;     // locks beyond this aren't followed
constexpr int kMaxRuns = 64;     // tasks that run inside each other on one thread
constexpr int kMaxWaits = 64;    // tasks that one thread waits for at once
constexpr uintptr_t kNoLock = 1; // pending, when it's for a task or thread
constexpr uintptr_t kThisThread = 1;

inline Mutex lockGraph;
inline void (*reportCycle)(LockCycle&&); // null if nobody wants to know

inline uintptr_t AddressOf(const void* object) { return reinterpret_cast<uintptr_t>(object); }
// An object starts with a pointer to its type, which is also its ClassID. Only
// for one that the hook was given, as a GC moves the others.
inline uintptr_t TypeOfObject(const void* object) { return LoadWord(AddressOf(object)); }

inline uint64_t Mix(uint64_t h, uint64_t x)
{
    h = (h ^ x) * 0x9E3779B97F4A7C15ull;
    return h ^ h >> 32;
}

// Where objects went in a GC: 0 if they're gone.
class Moves
{
    std::unordered_map<uintptr_t, uintptr_t> moved;

public:
    Moves(std::span<const uintptr_t> from, std::span<const uintptr_t> to)
    {
        for (size_t i = 0; i < std::min(from.size(), to.size()); i++) moved[from[i]] = to[i];
    }
    uintptr_t operator()(uintptr_t object) const
    {
        auto found = moved.find(object);
        return found == moved.end() ? 0 : found->second;
    }
};
using Addresses = std::unordered_set<uintptr_t>;

// ---------------------------------------------------------------- threads --

struct Held
{
    std::atomic<uintptr_t> lock;
    std::atomic<uint32_t> stack;
    std::atomic<const LockSite*> site;
    std::atomic<uintptr_t> type;
    std::atomic<bool> away; // inside Monitor.Wait

    // Only the thread itself writes, and who reads looks at `count` first.
    void Set(uintptr_t l, uint32_t s, const LockSite* from, uintptr_t t, bool a)
    {
        lock.store(l, std::memory_order_relaxed);
        stack.store(s, std::memory_order_relaxed);
        site.store(from, std::memory_order_relaxed);
        type.store(t, std::memory_order_relaxed);
        away.store(a, std::memory_order_relaxed);
    }
    void Set(const Held& h) { Set(h.lock, h.stack, h.site, h.type, h.away); }
};

// Written by its own thread. FindStuckThreads reads it from another.
struct LockThread
{
    int id = 0;
    uint64_t serial = 0; // never reused, unlike the ID and this object
    std::atomic<int> count{0};
    std::array<Held, kMaxHeld> held{};

    // The runtime's lock methods call each other. Only the outermost counts,
    // which is the one highest on the stack.
    uintptr_t pending = 0, pendingFrame = 0;
    uint32_t pendingStack = 0;
    const LockSite *nextSite = nullptr, *pendingSite = nullptr;
    bool ignoring = false;
    bool again = false; // pending is a semaphore that it took before, so someone else has to release it first

    std::atomic<uintptr_t> waiting{0}; // for this lock, while it holds up others
    std::atomic<int> runCount{0};      // the tasks it runs and the thread it is
    std::array<std::atomic<uintptr_t>, kMaxRuns> runs{};
    std::atomic<int> waitCount{0}; // for all of these tasks, or for one thread
    std::array<std::atomic<uintptr_t>, kMaxWaits> waits{};
    std::atomic<bool> joining{false};
    uintptr_t gathering = 0;       // what waits for tasks: a task, or kThisThread
    std::atomic<uint64_t> turn{0}; // changes whenever waiting does
    // Semaphores that WaitAsync got in a method that this thread still runs, and
    // the place of that method on the stack.
    struct Claim
    {
        uintptr_t semaphore, frame;
    };
    std::vector<Claim> claims GUARDED_BY(lockGraph);
    std::atomic<size_t> claimCount{0};
    std::array<uintptr_t, kMaxRuns> runFrames{};
    uintptr_t siteFrame = 0, askFrame = 0, suspendFrame = 0; // of the last call to WaitAsync, and await
    const LockSite* askSite = nullptr;
    uint32_t askStack = 0;
    uintptr_t queued = 0; // the waiter that the last one added
    uintptr_t releasing = 0;
    std::array<uint64_t, 256> known{}; // hashes of orders that are in the graph

    bool Has(uintptr_t lock) const;
    bool IsAway(uintptr_t lock) const;
    bool Runs(uintptr_t task) const;
    bool WaitsFor(uintptr_t task) const;

    // Another thread gets this object. Nobody else can see it meanwhile.
    void Reset(int threadId, uint64_t newSerial);
    void AddAddresses(Addresses& to) const REQUIRES(lockGraph);
    void Move(const Moves& now) REQUIRES(lockGraph);
};

inline std::vector<LockThread*> lockThreads GUARDED_BY(lockGraph); // that run, and never freed
inline uint64_t serials GUARDED_BY(lockGraph);

LockThread* LockSelf();
// From a method that asks for a lock. False if one that called it did already.
bool BeginLock(LockThread* t, void* lock, void* frame);
// It won't go on without the pending lock, and keeps the others meanwhile.
void WaitHolding(LockThread* t) EXCLUDES(lockGraph);
void LetGo(LockThread* t, uintptr_t lock);

// The task of a thread that runs it, or null.
LockThread* RunnerOf(uintptr_t task) REQUIRES(lockGraph);
// Whether the code that t runs belongs to a task: to the async method itself, or
// to one that it awaits.
bool RunsFor(const LockThread* t, uintptr_t task) REQUIRES(lockGraph);

// ------------------------------------------------------------------ tasks --

// Which task needs which other one before it can end. Those of a task go when it
// ends, and an async method has only its last await. It has room for a limited
// number, so with many tasks that wait at once some deadlocks can be missed. Any
// old ones do no harm: a task that has ended isn't run by any thread.
class TaskNeeds
{
    struct Pair
    {
        uintptr_t task, on;
    };
    struct Bucket
    {
        SpinLock lock;
        uint8_t next GUARDED_BY(lock) = 0;
        std::array<Pair, 8> pairs GUARDED_BY(lock){};
    };
    std::array<Bucket, 512> buckets;
    Bucket& At(uintptr_t task) { return buckets[(task >> 3) * 0x9E3779B97F4A7C15ull >> 55]; }

public:
    void Add(uintptr_t task, uintptr_t on, bool only = false);
    void Clear(uintptr_t task);
    std::vector<uintptr_t> Of(uintptr_t task);
    uintptr_t WhoNeeds(uintptr_t on); // one of them, or 0
    void AddAddresses(Addresses& to);
    void Move(const Moves& now);
};
inline TaskNeeds taskNeeds;

// ------------------------------------------------------------- semaphores --

// A semaphore doesn't know who has it, and any thread may release it. It works
// as a lock only if one thread can have it, and that one is who releases it.
struct Semaphore
{
    uintptr_t type = 0;
    bool mutex = false;
    bool returned = false; // the thread that took it has released it
    bool shared = false;   // another one has, or for more than one: not a lock
    // For WaitAsync. One of these has it, or else a thread's list of locks says who.
    bool unknown = false;        // we can't tell
    LockThread* claim = nullptr; // a method that this thread runs, and that hasn't suspended
    uintptr_t holder = 0;        // the task of an async method
    uintptr_t picked = 0;        // the waiter that the last Release gave it to
    bool ended = false;          // the task is over, so whoever reads its result has it
    uint32_t stack = 0;          // where
    const LockSite* site = nullptr;
    uint64_t epoch = 0; // changes with who has it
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

class Semaphores
{
    std::unordered_map<uintptr_t, Semaphore> all GUARDED_BY(lockGraph);
    std::unordered_map<uintptr_t, Waiter> waiters GUARDED_BY(lockGraph);
    std::unordered_multimap<uintptr_t, uintptr_t> holders GUARDED_BY(lockGraph); // from the task of an async method to its semaphores
    std::atomic<size_t> waiterCount{0}, holderCount{0}, endedCount{0};           // to know without the lock that there are none

    void Give(Semaphore& s, uintptr_t semaphore, LockThread* t, uintptr_t frame, uintptr_t task) REQUIRES(lockGraph);

public:
    bool AnyWaiters() const { return waiterCount.load(std::memory_order_relaxed); }
    bool AnyHolders() const { return holderCount.load(std::memory_order_relaxed); }
    bool AnyEnded() const { return endedCount.load(std::memory_order_relaxed); }

    void Add(uintptr_t semaphore, const Semaphore& s) REQUIRES(lockGraph) { all[semaphore] = s; }
    Semaphore* Find(uintptr_t semaphore) REQUIRES(lockGraph);
    bool CountsOnly(uintptr_t lock) REQUIRES(lockGraph); // not a mutex or an ordinary lock
    const std::unordered_multimap<uintptr_t, uintptr_t>& Holders() REQUIRES(lockGraph) { return holders; }
    std::vector<uintptr_t> HeldBy(uintptr_t task) REQUIRES(lockGraph);

    Waiter* FindWaiter(uintptr_t task) REQUIRES(lockGraph);
    void AddWaiter(uintptr_t task, const Waiter& w) REQUIRES(lockGraph);
    void RemoveWaiter(uintptr_t task) REQUIRES(lockGraph);

    // Notes who has a semaphore now.
    void GiveToMethod(uintptr_t semaphore, LockThread* t, uintptr_t frame) REQUIRES(lockGraph);
    void GiveToTask(uintptr_t semaphore, uintptr_t task) REQUIRES(lockGraph);
    void GiveToNobody(uintptr_t semaphore) REQUIRES(lockGraph); // that we know
    // The task is over or about to be, and nobody is known to wait for it. Whoever
    // reads its result has the semaphore.
    void GiveToReader(uintptr_t semaphore, uintptr_t task) REQUIRES(lockGraph);
    // An async method or task has ended. What it still has goes to who waits for
    // it, as with a LockAsync that returns something to dispose of.
    void PassOn(uintptr_t semaphore, uintptr_t task) REQUIRES(lockGraph);
    // The one that the last Release gave to this waiter, or 0.
    uintptr_t PickedFor(uintptr_t waiter) REQUIRES(lockGraph);

    void AddAddresses(Addresses& to) REQUIRES(lockGraph);
    void Move(const Moves& now) REQUIRES(lockGraph);
};
inline Semaphores semaphores;

// ----------------------------------------------------------------- orders --

// Which locks were taken while others were held. Two threads that take the same
// ones in different orders make a circle.
//
// A program has many orders and hardly any circle. So the locks are kept in a
// line, in which every edge goes forwards: as long as that works there is no circle,
// and a new edge that fits costs nothing. Edges that close one are left out of
// that. Only when there are any is it worth looking for circles that could hang.
class LockOrder
{
    struct Node;
    struct Edge
    {
        Node* to;
        uint64_t serial; // of the thread
        int thread;
        uint32_t holds, asks; // stacks
        const LockSite *holdsSite, *asksSite;
        bool back;                // it is in Monitor.Wait, see LockStep
        bool closes;              // a circle of edges, that may or may not be able to hang
        std::vector<Node*> locks; // everything the thread held
    };
    struct Node
    {
        uintptr_t lock, type;
        int64_t place; // in the line
        uint64_t seen; // by this search
        std::vector<Edge> out;
        std::vector<Node*> in; // where edges that don't close a circle come from
    };
    using Path = std::vector<const Edge*>;

    std::unordered_map<uintptr_t, std::unique_ptr<Node>> nodes GUARDED_BY(lockGraph);
    std::unordered_set<uint64_t> known GUARDED_BY(lockGraph); // hashes of the edges
    std::unordered_set<uint64_t> reported GUARDED_BY(lockGraph);
    size_t edges GUARDED_BY(lockGraph) = 0, closing GUARDED_BY(lockGraph) = 0;
    int64_t first GUARDED_BY(lockGraph) = 0, last GUARDED_BY(lockGraph) = 0;
    uint64_t searches GUARDED_BY(lockGraph) = 0;

    Node* NodeOf(uintptr_t lock, uintptr_t type) REQUIRES(lockGraph);
    bool PutInLine(Node* from, Node* to) REQUIRES(lockGraph);
    bool FindWay(Path& path, const Node* end, int& steps) REQUIRES(lockGraph);
    bool AllLocks(const Path& path) REQUIRES(lockGraph);
    void Report(const Node* from, const Edge& edge) REQUIRES(lockGraph);

public:
    // This thread asks for a lock with the others that it holds.
    void Remember(const LockThread& t, uintptr_t lock, uint32_t stack) REQUIRES(lockGraph);
    // A semaphore is now known to work as a lock, which earlier orders waited for.
    void Confirm(uintptr_t semaphore) REQUIRES(lockGraph);
    void AddAddresses(Addresses& to) REQUIRES(lockGraph);
    void Move(const Moves& now) REQUIRES(lockGraph);
};
inline LockOrder lockOrder;
}
