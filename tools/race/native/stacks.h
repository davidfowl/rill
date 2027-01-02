// Where a thread is: its stack is walked in a hook, and kept in a table that
// gives equal ones the same number.
#pragma once
#include "detector.h"
#include "platform.h"

#include <array>
#include <atomic>
#include <functional>
#include <span>

namespace race
{
// What a thread needs to walk its own stack quickly.
struct StackWalker
{
    uintptr_t low, high; // the stack's limits
    // The last one, since the next access often has the same.
    uint32_t lastStack;
    std::atomic<uint64_t> lastHash;
#ifdef RACE_UNWIND
    std::array<Unwind, 1024> unwinds; // by return address, since the last GC
    uint64_t unwindsFrom;
#endif

    void Start();
    // From a hook's own frame. 0 if the table is full.
    uint32_t Save(void* frame, const Site* site);

private:
    int Capture(void* frame, std::span<uintptr_t, kMaxFrames> frames, uint64_t& hash);
};

void InitializeStacks();
uint64_t StackCount();
uint64_t StacksLost();

// Code is about to be unloaded. A stack for which `gone` returns true is never
// given out again, as other code can get the same addresses. Its number, its site
// and its frames stay as they are.
void RetireStacks(const std::function<bool(uint32_t stack, const Site* site, std::span<const uintptr_t> frames)>& gone);
}
