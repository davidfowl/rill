#include "lock_state.h"

#include <algorithm>

namespace race
{
Semaphore* Semaphores::Find(uintptr_t semaphore)
{
    auto s = all.find(semaphore);
    return s == all.end() ? nullptr : &s->second;
}

bool Semaphores::CountsOnly(uintptr_t lock)
{
    const Semaphore* s = Find(lock);
    return s && !s->mutex;
}

std::vector<uintptr_t> Semaphores::HeldBy(uintptr_t task)
{
    std::vector<uintptr_t> has;
    auto [from, to] = holders.equal_range(task);
    for (auto i = from; i != to; ++i) has.push_back(i->second);
    return has;
}

Waiter* Semaphores::FindWaiter(uintptr_t task)
{
    auto w = waiters.find(task);
    return w == waiters.end() ? nullptr : &w->second;
}

void Semaphores::AddWaiter(uintptr_t task, const Waiter& w)
{
    waiters[task] = w;
    waiterCount = waiters.size();
}

void Semaphores::RemoveWaiter(uintptr_t task)
{
    waiters.erase(task);
    waiterCount = waiters.size();
}

void Semaphores::Give(Semaphore& s, uintptr_t semaphore, LockThread* t, uintptr_t frame, uintptr_t task)
{
    if (s.claim)
    {
        std::erase_if(s.claim->claims, [&](const LockThread::Claim& c) { return c.semaphore == semaphore; });
        s.claim->claimCount = s.claim->claims.size();
    }
    if (s.holder)
    {
        auto [from, to] = holders.equal_range(s.holder);
        auto entry = std::find_if(from, to, [&](const auto& h) { return h.second == semaphore; });
        if (entry != to) holders.erase(entry);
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

void Semaphores::GiveToMethod(uintptr_t semaphore, LockThread* t, uintptr_t frame)
{
    if (Semaphore* s = Find(semaphore)) Give(*s, semaphore, t, frame, 0);
}

void Semaphores::GiveToTask(uintptr_t semaphore, uintptr_t task)
{
    if (Semaphore* s = Find(semaphore)) Give(*s, semaphore, nullptr, 0, task);
}

void Semaphores::GiveToNobody(uintptr_t semaphore) { GiveToTask(semaphore, 0); }

void Semaphores::GiveToReader(uintptr_t semaphore, uintptr_t task)
{
    Semaphore* s = Find(semaphore);
    if (!s) return;
    Give(*s, semaphore, nullptr, 0, task);
    s->ended = true;
    endedCount++;
}

void Semaphores::PassOn(uintptr_t semaphore, uintptr_t task)
{
    for (LockThread* t : lockThreads)
        if (t->WaitsFor(task)) return GiveToMethod(semaphore, t, t->pendingFrame);
    if (uintptr_t next = taskNeeds.WhoNeeds(task)) GiveToTask(semaphore, next);
    else GiveToReader(semaphore, task);
}

uintptr_t Semaphores::PickedFor(uintptr_t waiter)
{
    for (auto& [semaphore, s] : all)
        if (s.picked == waiter) return semaphore;
    return 0;
}

void Semaphores::AddAddresses(Addresses& to)
{
    for (auto& [semaphore, s] : all) to.insert({semaphore, s.holder, s.picked});
    for (auto& [task, w] : waiters) to.insert({task, w.semaphore, w.task});
}

void Semaphores::Move(const Moves& now)
{
    std::unordered_map<uintptr_t, Semaphore> alive;
    holders.clear();
    endedCount = 0;
    for (auto& [address, was] : all)
    {
        uintptr_t to = now(address);
        if (!to) continue;
        Semaphore& s = alive[to] = was;
        s.picked = now(was.picked);
        s.holder = now(was.holder);
        // A method that is gone, and never released it, doesn't have it.
        if (was.holder && !s.holder) s.unknown = true, s.ended = false;
        if (s.holder) holders.insert({s.holder, to});
        if (s.ended) endedCount++;
    }
    all.swap(alive);
    holderCount = holders.size();

    std::unordered_map<uintptr_t, Waiter> waiting;
    for (auto& [task, w] : waiters)
        if (uintptr_t to = now(task), semaphore = now(w.semaphore); to && semaphore)
            waiting[to] = {semaphore, now(w.task), w.stack, w.site, w.serial};
    waiters.swap(waiting);
    waiterCount = waiters.size();
}

extern "C"
{
void HookSemaphoreMade(void* semaphore, int32_t count)
{
    if (!reportCycle || count != 1) return;
    Hold hold(lockGraph);
    semaphores.Add(AddressOf(semaphore), {.type = TypeOfObject(semaphore)});
}

void HookMutexMade(void* mutex)
{
    if (!reportCycle) return;
    Hold hold(lockGraph);
    semaphores.Add(AddressOf(mutex), {.type = TypeOfObject(mutex), .mutex = true});
}

WALKED void HookSemaphoreAsk(void* semaphore, int32_t milliseconds, void* cancellation)
{
    LockThread* t = LockSelf();
    uintptr_t key = AddressOf(semaphore);
    bool shared = true, mutex = false, returned = false;
    {
        Hold hold(lockGraph);
        if (const Semaphore* s = semaphores.Find(key)) shared = s->shared, mutex = s->mutex, returned = s->returned;
    }
    bool had = t->Has(key), forever = milliseconds == -1 && !cancellation;
    if (shared)
    {
        t->nextSite = nullptr;
        if (had) LetGo(t, key); // someone else released it
    }
    else if (BeginLock(t, semaphore, FRAME))
    {
        // Before .NET 10, the locks inside Wait are followed from Wait itself, whose
        // place on the stack is the same. They are nested all the same. On Arm64 the
        // place also depends on the size of the hook's own frame.
        constexpr uintptr_t kHookFrame = 512; // at most, in bytes
        t->pendingFrame += kHookFrame;
        t->again = had && !mutex;
        // Having one already is no proof that it waits for itself, unless
        // it's known that nobody else releases it.
        if (forever && (!had || (!mutex && returned))) WaitHolding(t);
    }
}

void HookSemaphoreFree(void* semaphore, int32_t count)
{
    LockThread* t = LockSelf();
    uintptr_t key = AddressOf(semaphore);
    bool had = t->Has(key);
    {
        Hold hold(lockGraph);
        Semaphore* s = semaphores.Find(key);
        if (!s) return;
        bool mine = had || (s->claim ? s->claim == t : s->holder && RunsFor(t, s->holder));
        if (count != 1 || (!mine && !s->unknown && !s->ended)) s->shared = true;
        else if (mine && !s->returned)
        {
            s->returned = true;
            lockOrder.Confirm(key);
        }
        if (s->claim || s->holder) semaphores.GiveToNobody(key);
        s->unknown = false;
        s->picked = 0;
    }
    t->releasing = key;
    LetGo(t, key);
}

void HookSemaphoreFreed() { LockSelf()->releasing = 0; }

WALKED void HookSemaphoreAskAsync(void*)
{
    LockThread* t = LockSelf();
    t->askSite = t->nextSite;
    t->askFrame = t->siteFrame;
    t->nextSite = nullptr;
    t->queued = 0;
    t->askStack = reportCycle ? SaveStack(FRAME) : 0;
}

void HookSemaphoreTakenAsync(int32_t taken, void* semaphore)
{
    LockThread* t = LockSelf();
    uintptr_t key = AddressOf(semaphore);
    if (!reportCycle || !(taken & 0xFF) || t->queued || t->pending == key) return;
    Hold hold(lockGraph);
    Semaphore* s = semaphores.Find(key);
    if (!s || s->shared) return;
    s->stack = t->askStack;
    s->site = t->askSite;
    if (t->askSite) semaphores.GiveToMethod(key, t, t->askFrame);
    else semaphores.GiveToNobody(key);
}

void HookSemaphoreQueued(void* waiter, void* semaphore)
{
    LockThread* t = LockSelf();
    uintptr_t key = AddressOf(semaphore);
    t->queued = AddressOf(waiter);
    if (!reportCycle || t->pending == key) return; // Wait, which got in line behind WaitAsync
    Hold hold(lockGraph);
    const Semaphore* s = semaphores.Find(key);
    if (!s || s->shared) return;
    semaphores.AddWaiter(t->queued, {key, 0, t->askStack, t->askSite, ++serials});
}

// With a time limit or a CancellationToken this isn't the waiter but a task
// around it, which then has the semaphore if the waiter gets it. But it isn't
// stuck without it, so this is no need of the task.
void HookSemaphoreResult(void* task)
{
    LockThread* t = LockSelf();
    uintptr_t key = AddressOf(task);
    if (!t->queued || t->queued == key) return;
    Hold hold(lockGraph);
    if (Waiter* w = semaphores.FindWaiter(t->queued)) w->task = key;
    // Or it has got the semaphore in the meantime. The task around it may even be
    // over, and what ran on the way isn't all known. But nobody else can have it,
    // since the caller doesn't have the task yet.
    else if (uintptr_t semaphore = semaphores.PickedFor(t->queued)) semaphores.GiveToReader(semaphore, key);
}

// It was its turn, or it gave up.
void HookSemaphoreUnqueued(void* semaphore, void* waiter)
{
    LockThread* t = LockSelf();
    uintptr_t key = AddressOf(semaphore), task = AddressOf(waiter);
    if (!semaphores.AnyWaiters()) return;
    Hold hold(lockGraph);
    const Waiter* w = semaphores.FindWaiter(task);
    if (!w) return;
    if (Semaphore* s = semaphores.Find(key); s && t->releasing == key)
    {
        s->picked = task;
        s->stack = w->stack;
        s->site = w->site;
        if (w->task) semaphores.GiveToTask(key, w->task);
        else semaphores.GiveToReader(key, task);
    }
    semaphores.RemoveWaiter(task);
}

void HookSuspended(void* task)
{
    LockThread* t = LockSelf();
    uintptr_t frame = t->suspendFrame;
    t->suspendFrame = 0;
    if (!t->claimCount.load(std::memory_order_relaxed)) return;
    Hold hold(lockGraph);
    // Its own, and those of methods that it called and that have returned. A
    // method further up the stack keeps what it has.
    for (const auto& c : std::vector(t->claims))
        if (c.frame <= frame) semaphores.GiveToTask(c.semaphore, AddressOf(task));
}

void HookTaskEnded(void* task)
{
    LockThread* t = LockSelf();
    if (!reportCycle) return;
    uintptr_t key = AddressOf(task);
    taskNeeds.Clear(key);
    if (!t->claimCount.load(std::memory_order_relaxed) && !semaphores.AnyHolders()) return;
    Hold hold(lockGraph);
    std::vector<uintptr_t> has = semaphores.HeldBy(key);
    for (int i = 0; i < t->runCount; i++)
        if (t->runs[i] == key)
            for (const auto& c : t->claims)
                if (c.frame < t->runFrames[i]) has.push_back(c.semaphore);
    for (uintptr_t semaphore : has) semaphores.PassOn(semaphore, key);
}

void HookTaskRead(void* task)
{
    if (!semaphores.AnyEnded()) return;
    LockThread* t = LockSelf();
    uintptr_t frame = CALLER;
    Hold hold(lockGraph);
    for (uintptr_t semaphore : semaphores.HeldBy(AddressOf(task)))
        if (const Semaphore* s = semaphores.Find(semaphore); s && s->ended) semaphores.GiveToMethod(semaphore, t, frame);
}

// Suspending and site hooks are in locks.cpp, with what else notes a place.
void HookAwaits(void* task, void* on)
{
    if (!reportCycle || !task || !on) return;
    HookRunDone(task);
    taskNeeds.Add(AddressOf(task), AddressOf(on), true);
    if (!semaphores.AnyWaiters()) return;
    Hold hold(lockGraph);
    if (Waiter* w = semaphores.FindWaiter(AddressOf(on))) w->task = AddressOf(task);
}
}
}
