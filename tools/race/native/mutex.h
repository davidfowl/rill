// Locks that the compiler checks: with -Wthread-safety, to touch something that
// is GUARDED_BY a lock without having it is an error. The standard library's
// own locks say nothing about that, except in Clang's version of it.
#pragma once
#include "platform.h"

#include <atomic>
#include <cstdint>
#include <mutex>

#define GUARDED_BY(x) __attribute__((guarded_by(x)))
#define REQUIRES(...) __attribute__((requires_capability(__VA_ARGS__)))
#define EXCLUDES(...) __attribute__((locks_excluded(__VA_ARGS__)))
#define UNCHECKED __attribute__((no_thread_safety_analysis))

namespace race
{
class __attribute__((capability("mutex"))) Mutex
{
    std::mutex mutex;

public:
    void lock() __attribute__((acquire_capability())) { mutex.lock(); }
    void unlock() __attribute__((release_capability())) { mutex.unlock(); }
};

// For a few instructions, in hooks.
class __attribute__((capability("mutex"))) SpinLock
{
    std::atomic<uint32_t> held{0};

public:
    void lock() __attribute__((acquire_capability()))
    {
        for (int i = 0; held.exchange(1, std::memory_order_acquire) != 0; i++)
            if (i > 64) YieldThread();
    }
    void unlock() __attribute__((release_capability())) { held.store(0, std::memory_order_release); }
};

template <class T> class __attribute__((scoped_lockable)) Hold
{
    T& lock;

public:
    explicit Hold(T& l) __attribute__((acquire_capability(l))) : lock(l) { lock.lock(); }
    ~Hold() __attribute__((release_capability())) { lock.unlock(); }
    Hold(const Hold&) = delete;
    Hold& operator=(const Hold&) = delete;
};
}
