// Finds deadlocks: threads that take the same locks in different orders, and
// threads that are waiting for each other right now.
#pragma once
#include "detector.h"
#include <vector>

namespace race
{
struct LockStack
{
    uintptr_t frames[kMaxFrames];
    int count;
};

// One thread of a cycle: it holds one lock and asks for the next one's.
struct LockStep
{
    int thread;
    char threadName[16];
    LockStack holds, asks;
    bool back; // it let go of that one in Monitor.Wait, and needs it again
};

struct LockCycle
{
    bool stuck; // happening now, not only possible
    std::vector<LockStep> steps;
};

// Called inside a hook: must be quick.
void InitializeLocks(void (*report)(LockCycle&&));

// Looks for threads that have been waiting for each other since the last call.
void FindStuckThreads();

// A GC moves locks and frees them. Ask for the addresses before, and give the
// new ones after, 0 for a lock that is gone.
std::vector<uintptr_t> LockAddresses();
void MoveLocks(const std::vector<uintptr_t>& from, const std::vector<uintptr_t>& to);

// This thread caught an exception. If it was asking for a lock, it no longer is.
extern "C" void LockCallFailed();

extern "C"
{
    void HookLockAsk(void* lock);   // about to wait for it as long as it takes
    void HookLockTry(void* lock);   // the same, but may give up
    void HookLockTryFor(void* lock, int32_t milliseconds); // one of the two: -1 is forever
    void HookLockTaken(void* lock); // got it
    void HookLockTakenIf(int32_t taken, void* lock);
    void HookLockFree(void* lock);
    void HookLockWait(void* lock);  // Monitor.Wait lets go of it for a while
    void HookLockWaited(void* lock);
}
}
