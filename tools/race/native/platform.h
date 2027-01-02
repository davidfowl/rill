// What differs between operating systems.
#pragma once
#include <array>
#include <cstddef>
#include <cstdint>
#include <cstdio>
#include <span>
#include <string>
#ifdef _WIN32
#include <intrin.h>
#endif

#if defined(_WIN32) && defined(__x86_64__)
#define RACE_UNWIND 1 // see StackWalker
#endif

#define LIKELY(x) __builtin_expect(!!(x), 1)
#define UNLIKELY(x) __builtin_expect(!!(x), 0)

// In a hook: where the caller's frame pointer and the return address are, next
// to each other. The stack is walked from there, so the frame has to exist
// until the walk is over, and the last call of a hook can't become a jump.
// Clang's frame pointer may be elsewhere on Windows x64, but pushing the
// caller's is the first thing a function does.
#ifdef RACE_UNWIND
#define FRAME (static_cast<void**>(_AddressOfReturnAddress()) - 1)
#else
#define FRAME __builtin_frame_address(0)
#endif
#define WALKED __attribute__((disable_tail_calls))

// The place of the method that called the hook, which is the same for every
// call from there.
#if defined(__aarch64__) || defined(_M_ARM64)
#define CALLER reinterpret_cast<uintptr_t>(*reinterpret_cast<void**>(FRAME))
#else
#define CALLER reinterpret_cast<uintptr_t>(FRAME)
#endif

namespace race
{
// Zeroed memory that costs nothing until it's touched, and is never freed.
void* Reserve(size_t bytes);

// The same for a table. All zeroes has to be a good value of T.
template <class T> std::span<T> ReserveArray(size_t count) { return {static_cast<T*>(Reserve(count * sizeof(T))), count}; }

// What is in memory that isn't the detector's: the program's stack and objects.
inline uintptr_t LoadWord(uintptr_t address) { return *reinterpret_cast<const uintptr_t*>(address); }

void YieldThread();
void SleepFor(uint32_t nanoseconds);
int CurrentThreadId();
int CurrentProcessId();
void StackLimits(uintptr_t* low, uintptr_t* high);

// Left as it is if the thread has no name, or has ended.
void NameOfThread(int id, std::array<char, 16>& name);

// The path is UTF-8. Another process can read the file while it's open.
FILE* CreateLog(const std::string& path);
const char* Setting(const char* name); // null if it's empty or not set

#ifdef RACE_UNWIND
// How to get from a call to the caller of the method that makes it.
struct Unwind
{
    static constexpr int32_t kUnchanged = INT32_MIN; // the frame pointer is the caller's

    uintptr_t pc;       // the call returns to here, 0 if this entry is free
    int32_t caller;     // the caller's stack pointer, from this one's or its frame pointer. 0 if it isn't known
    int32_t saved;      // how far below that the caller's frame pointer is, which can be above
    bool fromFrame;
};
Unwind FindUnwind(uintptr_t pc);
#endif
}
