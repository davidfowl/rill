#ifndef _WIN32
#include "platform.h"

#include <algorithm>
#include <cstdlib>

#include <pthread.h>
#include <sched.h>
#include <sys/mman.h>
#include <time.h>
#include <unistd.h>
#ifdef __linux__
#include <sys/syscall.h>
#endif

namespace race
{
void* Reserve(size_t bytes)
{
    void* p = mmap(nullptr, bytes, PROT_READ | PROT_WRITE, MAP_PRIVATE | MAP_ANONYMOUS | MAP_NORESERVE, -1, 0);
    if (p == MAP_FAILED)
    {
        fprintf(stderr, "race: out of memory\n");
        abort();
    }
    return p;
}

void YieldThread() { sched_yield(); }

void SleepFor(uint32_t nanoseconds)
{
    timespec wait{0, static_cast<long>(nanoseconds)};
    nanosleep(&wait, nullptr);
}

int CurrentProcessId() { return getpid(); }

FILE* CreateLog(const std::string& path) { return fopen(path.c_str(), "w"); }

const char* Setting(const char* name)
{
    const char* value = getenv(name);
    return value && *value ? value : nullptr;
}

#ifdef __linux__
int CurrentThreadId() { return static_cast<int>(syscall(SYS_gettid)); }

void StackLimits(uintptr_t* low, uintptr_t* high)
{
    pthread_attr_t attributes;
    void* start = nullptr;
    size_t size = 0;
    if (pthread_getattr_np(pthread_self(), &attributes) == 0)
    {
        pthread_attr_getstack(&attributes, &start, &size);
        pthread_attr_destroy(&attributes);
    }
    *low = reinterpret_cast<uintptr_t>(start);
    *high = *low + size;
}

void NameOfThread(int id, std::array<char, 16>& name)
{
    char path[64];
    snprintf(path, sizeof(path), "/proc/self/task/%d/comm", id);
    if (FILE* f = fopen(path, "r"))
    {
        if (fgets(name.data(), name.size(), f)) std::replace(name.begin(), name.end(), '\n', '\0');
        fclose(f);
    }
}
#else
int CurrentThreadId()
{
    uint64_t id = 0;
    pthread_threadid_np(nullptr, &id);
    return static_cast<int>(id);
}

void StackLimits(uintptr_t* low, uintptr_t* high)
{
    *high = reinterpret_cast<uintptr_t>(pthread_get_stackaddr_np(pthread_self()));
    *low = *high - pthread_get_stacksize_np(pthread_self());
}

void NameOfThread(int, std::array<char, 16>&) {}
#endif
}
#endif
