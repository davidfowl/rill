// The hooks for locks, threads and tasks, and what each thread knows about itself.
#include "lock_state.h"

#include <algorithm>

namespace race
{
// ---------------------------------------------------------------- threads --

bool LockThread::Has(uintptr_t lock) const
{
    int n = count;
    for (int i = 0; i < n; i++)
        if (held[i].lock.load(std::memory_order_relaxed) == lock) return true;
    return false;
}

bool LockThread::IsAway(uintptr_t lock) const
{
    int n = count;
    for (int i = 0; i < n; i++)
        if (held[i].lock == lock && held[i].away) return true;
    return false;
}

bool LockThread::Runs(uintptr_t task) const
{
    return std::ranges::any_of(std::span(runs).first(runCount), [&](uintptr_t r) { return r == task; });
}

bool LockThread::WaitsFor(uintptr_t task) const
{
    return std::ranges::any_of(std::span(waits).first(waitCount), [&](uintptr_t w) { return w == task; });
}

void LockThread::Reset(int threadId, uint64_t newSerial)
{
    id = threadId;
    serial = newSerial;
    pending = pendingFrame = 0;
    nextSite = pendingSite = askSite = nullptr;
    ignoring = again = false;
    gathering = siteFrame = askFrame = suspendFrame = queued = releasing = 0;
    known.fill(0);
}

void LockThread::AddAddresses(Addresses& to) const
{
    for (int i = 0; i < count; i++) to.insert(held[i].lock);
    for (int i = 0; i < runCount; i++) to.insert(runs[i]);
    for (int i = 0; i < waitCount; i++) to.insert(waits[i]);
    for (const Claim& c : claims) to.insert(c.semaphore);
    to.insert({pending, waiting, gathering, releasing, queued});
}

void LockThread::Move(const Moves& now)
{
    // One that is gone isn't held, whatever we missed.
    int kept = 0;
    for (int i = 0; i < count; i++)
    {
        uintptr_t lock = now(held[i].lock);
        if (!lock) continue;
        Held& to = held[kept++];
        to.Set(held[i]);
        to.lock = lock;
    }
    count = kept;
    for (int i = 0; i < runCount; i++) runs[i] = now(runs[i]);
    for (int i = 0; i < waitCount; i++) waits[i] = now(waits[i]);
    for (Claim& c : claims) c.semaphore = now(c.semaphore);
    std::erase_if(claims, [](const Claim& c) { return !c.semaphore; });
    claimCount = claims.size();
    if (pending != kNoLock) pending = now(pending);
    if (gathering != kThisThread) gathering = now(gathering);
    waiting = now(waiting);
    releasing = now(releasing);
    queued = now(queued);
    known.fill(0);
}

namespace
{
std::vector<LockThread*> unused GUARDED_BY(lockGraph);

thread_local LockThread* self;
struct LockThreadHolder
{
    LockThread* thread = nullptr;
    ~LockThreadHolder()
    {
        if (!thread) return;
        self = nullptr;
        Hold hold(lockGraph);
        thread->count = 0;
        thread->waiting = 0;
        thread->runCount = 0;
        thread->waitCount = 0;
        thread->turn++;
        while (!thread->claims.empty()) semaphores.GiveToNobody(thread->claims.back().semaphore);
        std::erase(lockThreads, thread);
        unused.push_back(thread);
    }
};
[[clang::always_destroy]] thread_local LockThreadHolder selfHolder;

__attribute__((noinline)) LockThread* Start()
{
    int id = ThreadId();
    Hold hold(lockGraph);
    LockThread* t;
    if (unused.empty()) t = new LockThread();
    else t = unused.back(), unused.pop_back();
    t->Reset(id, ++serials);
    lockThreads.push_back(t);
    selfHolder.thread = t;
    return self = t;
}

inline LockThread* Self()
{
    LockThread* t = self;
    return LIKELY(t != nullptr) ? t : Start();
}

inline bool Nested(const LockThread* t, void* frame)
{
    // One that ended with an exception which nobody caught yet hasn't said so.
    // Its frame is gone, which shows when a later call comes from as high on
    // the stack.
    return t->pending && AddressOf(frame) < t->pendingFrame;
}

inline bool Begin(LockThread* t, void* lock, void* frame)
{
    const LockSite* site = t->nextSite;
    t->nextSite = nullptr;
    if (!reportCycle || !lock || t->ignoring || Nested(t, frame)) return false;
    t->pendingSite = site;
    t->again = false;
    t->pending = AddressOf(lock);
    t->pendingFrame = AddressOf(frame);
    t->pendingStack = SaveStack(frame);
    return true;
}

// The same for a thread or tasks, which have no lock to wait for.
inline bool BeginWait(LockThread* t, void* frame) { return Begin(t, reinterpret_cast<void*>(kNoLock), frame); }

void AskFor(LockThread* t, void* lock, void* frame)
{
    if (!Begin(t, lock, frame)) return;
    if (!t->Has(t->pending)) WaitHolding(t);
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
    t->waits[count].store(AddressOf(task), std::memory_order_relaxed);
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
}

LockThread* LockSelf() { return Self(); }
bool BeginLock(LockThread* t, void* lock, void* frame) { return Begin(t, lock, frame); }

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
        Hold hold(lockGraph);
        lockOrder.Remember(*t, t->pending, t->pendingStack);
    }
    t->turn.fetch_add(1);
    t->waiting.store(t->pending);
}

void LetGo(LockThread* t, uintptr_t lock)
{
    int count = t->count.load(std::memory_order_relaxed), at = count - 1;
    while (at >= 0 && t->held[at].lock.load(std::memory_order_relaxed) != lock) at--;
    if (at < 0 || !lock) return;
    StopWaiting(t);
    for (; at + 1 < count; at++) t->held[at].Set(t->held[at + 1]);
    t->count.store(count - 1, std::memory_order_release);
}

// ------------------------------------------------------------------ tasks --

void TaskNeeds::Add(uintptr_t task, uintptr_t on, bool only)
{
    Bucket& b = At(task);
    Hold hold(b.lock);
    Pair* free = nullptr;
    for (Pair& p : b.pairs)
    {
        if (only && p.task == task) p = {};
        if (!free && !p.task) free = &p;
    }
    if (!free) free = &b.pairs[b.next++ % b.pairs.size()];
    *free = {task, on};
}

void TaskNeeds::Clear(uintptr_t task)
{
    Bucket& b = At(task);
    Hold hold(b.lock);
    for (Pair& p : b.pairs)
        if (p.task == task) p = {};
}

std::vector<uintptr_t> TaskNeeds::Of(uintptr_t task)
{
    std::vector<uintptr_t> all;
    Bucket& b = At(task);
    Hold hold(b.lock);
    for (const Pair& p : b.pairs)
        if (p.task == task) all.push_back(p.on);
    return all;
}

uintptr_t TaskNeeds::WhoNeeds(uintptr_t on)
{
    uintptr_t who = 0;
    for (Bucket& b : buckets)
    {
        Hold hold(b.lock);
        for (const Pair& p : b.pairs)
            if (p.on == on) who = p.task;
    }
    return who;
}

void TaskNeeds::AddAddresses(Addresses& to)
{
    for (Bucket& b : buckets)
    {
        Hold hold(b.lock);
        for (const Pair& p : b.pairs) to.insert({p.task, p.on});
    }
}

void TaskNeeds::Move(const Moves& now)
{
    std::vector<Pair> alive;
    for (Bucket& b : buckets)
    {
        Hold hold(b.lock);
        for (size_t i = 0; i < b.pairs.size(); i++)
        {
            Pair& p = b.pairs[(b.next + i) % b.pairs.size()]; // the oldest first
            Pair to{now(p.task), now(p.on)};
            if (to.task && to.on) alive.push_back(to);
            p = {};
        }
    }
    for (const Pair& p : alive) Add(p.task, p.on);
}

// --------------------------------------------------------------- the rest --

void InitializeLocks(void (*report)(LockCycle&&)) { reportCycle = report; }

std::vector<uint32_t> StillHeld()
{
    Hold hold(lockGraph);
    std::vector<uint32_t> stacks;
    for (const LockThread* t : lockThreads)
        for (int i = 0; i < t->count; i++) stacks.push_back(t->held[i].stack);
    return stacks;
}

std::vector<uintptr_t> LockAddresses()
{
    Hold hold(lockGraph);
    Addresses all;
    for (const LockThread* t : lockThreads) t->AddAddresses(all);
    taskNeeds.AddAddresses(all);
    semaphores.AddAddresses(all);
    lockOrder.AddAddresses(all);
    all.erase(0);
    all.erase(kNoLock);
    return {all.begin(), all.end()};
}

void MoveLocks(std::span<const uintptr_t> from, std::span<const uintptr_t> to)
{
    Hold hold(lockGraph);
    Moves now(from, to);
    for (LockThread* t : lockThreads) t->Move(now);
    taskNeeds.Move(now);
    semaphores.Move(now);
    lockOrder.Move(now);
}

extern "C"
{
void HookLocksIgnore() { Self()->ignoring = true; }

void HookLocksFollow() { Self()->ignoring = false; }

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
    uintptr_t key = AddressOf(lock);
    if (!key || t->pending != key) return;
    t->pending = 0;
    StopWaiting(t);
    if (t->again) LetGo(t, key);
    int count = t->count.load(std::memory_order_relaxed);
    if (count == kMaxHeld) return Hit(kLocksHeld);
    t->held[count].Set(key, t->pendingStack, t->pendingSite, TypeOfObject(lock), false);
    t->count.store(count + 1, std::memory_order_release);
}

void HookLockTakenIf(int32_t taken, void* lock)
{
    LockThread* t = Self();
    if (taken & 0xFF) HookLockTaken(lock);
    else if (t->pending == AddressOf(lock)) t->pending = 0;
}

void HookLockFree(void* lock) { LetGo(Self(), AddressOf(lock)); }

void HookSuspending() { Self()->suspendFrame = CALLER; }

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
    uintptr_t key = AddressOf(lock);
    if (!key || t->pending != key) return;
    t->pending = 0;
    StopWaiting(t);
    SetAway(t, key, false);
}

void HookRun(void* task)
{
    LockThread* t = Self();
    int count = t->runCount.load(std::memory_order_relaxed);
    if (!reportCycle || !task || count == kMaxRuns) return;
    t->runs[count].store(AddressOf(task), std::memory_order_relaxed);
    t->runFrames[count] = CALLER;
    t->runCount.store(count + 1, std::memory_order_release);
}

void HookRunThrough(void** task) { HookRun(*task); }

void HookRunDone(void* task)
{
    LockThread* t = Self();
    for (int i = t->runCount.load(std::memory_order_relaxed) - 1; i >= 0; i--)
        if (t->runs[i].load(std::memory_order_relaxed) == AddressOf(task)) return t->runCount.store(i, std::memory_order_release);
}

// One that can be cancelled or takes a limited time isn't stuck.
WALKED void HookThreadWait(void* thread, int32_t milliseconds)
{
    LockThread* t = Self();
    if (milliseconds != -1 || !BeginWait(t, FRAME)) return;
    t->joining = true;
    WaitFor(t, thread);
}

WALKED void HookTaskWait(int32_t milliseconds, void* cancellation)
{
    LockThread* t = Self();
    if (milliseconds != -1 || cancellation || !BeginWait(t, FRAME)) return;
    t->joining = false;
    t->gathering = kThisThread;
}

void HookGather(void* promise) { Self()->gathering = AddressOf(promise); }

void HookTaskAwaited(void* task)
{
    LockThread* t = Self();
    if (t->gathering == kThisThread) WaitFor(t, task);
    else if (t->gathering && reportCycle) taskNeeds.Add(t->gathering, AddressOf(task));
}

void HookTaskWaited()
{
    LockThread* t = Self();
    if (t->pending == kNoLock) t->pending = 0;
    StopWaitingForTasks(t);
}

void HookDepends(void* task, void* on)
{
    if (!reportCycle || !task || !on) return;
    HookRunDone(task); // whoever goes on with it can be another thread
    taskNeeds.Add(AddressOf(task), AddressOf(on));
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
