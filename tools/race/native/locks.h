// Finds deadlocks: threads that take the same locks in different orders, and
// threads that are waiting for each other right now.
#pragma once
#include "detector.h"

#include <vector>

namespace race
{
// A call that takes a lock, and where the code got that lock from. Its address
// is compiled into the method, like that of a Site.
struct LockSite
{
    enum class Kind { Unknown, This, Parameter, Local, Field, Type, Result };
    const ModuleInfo* module;
    uint32_t method;  // methodDef token
    uint32_t offset;  // in the original IL
    Kind kind;
    uint32_t token;   // of the field, type or method, or the number of the parameter or local
    bool element;     // the lock is in an array or list that came from there
};

// One thread of a cycle: it holds one lock and asks for the next one's.
struct LockStep
{
    // It can also hold up a task by running it, or a thread by being it, and
    // wait for one of those.
    enum class Kind { Lock, Task, Thread };

    int thread = 0; // for an async method that no thread runs right now
    std::array<char, 16> threadName{};
    // Stacks, or 0. The last is where the task that it waits for asks for the next lock.
    uint32_t holds = 0, asks = 0, wanted = 0;
    // The same, or null if it's not the program that took it.
    const LockSite *holdsSite = nullptr, *asksSite = nullptr, *wantedSite = nullptr;
    uintptr_t type = 0; // ClassID of the lock it holds
    bool back = false;  // it let go of that one in Monitor.Wait, and needs it again
    Kind holdsKind = Kind::Lock, asksKind = Kind::Lock;
    bool semaphore = false; // what it holds is one, which another thread could let go of
    bool indirect = false;  // the task it runs isn't the one waited for, but that one needs it
};

struct LockCycle
{
    bool stuck = false; // happening now, not only possible
    std::vector<LockStep> steps;
};

// Called inside a hook: must be quick.
void InitializeLocks(void (*report)(LockCycle&&));

// Looks for threads that have been waiting for each other since the last call.
void FindStuckThreads();

// A GC moves locks and frees them. Ask for the addresses before, and give the
// new ones after, 0 for a lock that is gone.
std::vector<uintptr_t> LockAddresses();
void MoveLocks(std::span<const uintptr_t> from, std::span<const uintptr_t> to);

// The stacks that took locks which nobody let go of. For --verbose: one in the
// framework means that the table in edges.cpp misses a way to do that.
std::vector<uint32_t> StillHeld();

// This thread caught an exception. If it was asking for a lock, it no longer is.
extern "C" void LockCallFailed();

extern "C"
{
    void HookLocksIgnore();                  // until HookLocksFollow
    void HookLocksFollow();
    void HookLockSite(const LockSite* site); // the next call is to take a lock
    void HookLockAsk(void* lock);   // about to wait for it as long as it takes
    void HookLockTry(void* lock);   // the same, but may give up
    void HookLockTryFor(void* lock, int32_t milliseconds); // one of the two: -1 is forever
    void HookLockTaken(void* lock); // got it
    void HookLockTakenIf(int32_t taken, void* lock);
    void HookLockFree(void* lock);
    // Semaphores that one thread at a time can have, and mutexes. Others are ignored.
    void HookSemaphoreMade(void* semaphore, int32_t count);
    void HookMutexMade(void* mutex);
    void HookSemaphoreAsk(void* semaphore, int32_t milliseconds, void* cancellation);
    void HookSemaphoreFree(void* semaphore, int32_t count);
    void HookSemaphoreFreed();
    // The same for WaitAsync. An async method that has a semaphore takes it along
    // from thread to thread, so it's the method's task that has it.
    void HookSemaphoreAskAsync(void* semaphore);
    void HookSemaphoreQueued(void* waiter, void* semaphore); // waits, as a task
    void HookSemaphoreResult(void* task); // what WaitAsync returns
    void HookSemaphoreUnqueued(void* semaphore, void* waiter);
    void HookSemaphoreTakenAsync(int32_t taken, void* semaphore);
    void HookSuspending();           // the next call suspends the method that it's in
    void HookSuspended(void* task);  // and this is the task of that method
    void HookTaskEnded(void* task);
    void HookTaskRead(void* task);   // this thread goes on with its result
    void HookLockWait(void* lock);  // Monitor.Wait lets go of it for a while
    void HookLockWaited(void* lock);
    void HookRun(void* task);       // this thread runs a task, or is a thread
    void HookRunThrough(void** task);
    void HookRunDone(void* task);
    void HookThreadWait(void* thread, int32_t milliseconds);     // Join
    void HookTaskWait(int32_t milliseconds, void* cancellation); // for the tasks that follow in HookTaskAwaited
    void HookGather(void* promise); // the same, but a task waits for them, not this thread
    void HookTaskAwaited(void* task);
    void HookTaskWaited();
    void HookDepends(void* task, void* on); // one task can't end before the other
    void HookAwaits(void* task, void* on);  // the same for an async method, which awaits one at a time
    void HookContinues(void* task, void* on, void* cancellation);
}
}
