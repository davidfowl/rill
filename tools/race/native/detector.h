// The part that knows about threads, clocks and memory, and nothing about .NET.
#pragma once
#include <array>
#include <cstddef>
#include <cstdint>
#include <span>

namespace race
{
struct ModuleInfo;
constexpr int kMaxFrames = 12;

// One place in a method's IL that reads or writes memory. Its address is
// compiled into the instrumented method, so sites are never freed.
struct Site
{
    const ModuleInfo* module;
    uint32_t method;      // methodDef token
    uint32_t offset;      // offset in the original IL
    uint32_t member;      // field or type token, or 0
    uint16_t size;        // bytes, or 0 when the hook is given the size
    bool write;
    bool atomic = false;  // an Interlocked update: then write is false, so that only plain writes race with it
    bool reference = false; // of an object
};

// One side of a race, as handed to the reporter.
struct Access
{
    uint32_t stack; // which has the site too
    int thread;     // OS thread id
    std::array<char, 16> threadName;
    bool write;
};

struct Race
{
    uintptr_t address;
    Access current, previous;
};

struct Options
{
    size_t shadowEntries = size_t(1) << 21; // 64 bytes each, a power of two
    uint32_t delay = 0;                     // about one hook in this many waits
    void (*report)(const Race&) = nullptr;  // called inside a hook: must be quick
};

void Initialize(const Options& options);

// Every thread is stopped and memory is about to move, or has just moved.
void Barrier();

struct Counters
{
    uint64_t barriers, evictions, stacks, stacksLost;
};
Counters GetCounters();

// Room that ran out, after which something may be missed. Each is a bit.
enum Limit : uint32_t { kStacksFull = 1, kLocksHeld = 2, kLockOrders = 4, kReportsWaiting = 8, kLockCycles = 16, kThreads = 32 };
void Hit(Limit limit);
uint32_t LimitsHit();

// Gives this thread's stack a number, from a hook's own frame, or 0 if there is
// no room. A number stays good, and 0 has no frames.
uint32_t SaveStack(void* frame);
std::span<const uintptr_t> StackFrames(uint32_t stack); // return addresses, innermost first
const Site* StackSite(uint32_t stack);                  // of the access, if it was saved for one
int ThreadId();
uint64_t GarbageCollections();
// No thread may think that its last stack was this one.
void ForgetStack(uint64_t hash);

// The functions that instrumented code calls. A GC can't start during a call:
// they're called like a managed method, without leaving cooperative mode.
extern "C"
{
    void HookRead(void* address, const Site* site);
    void HookWrite(void* address, const Site* site);
    void HookReadSized(void* address, const Site* site, uint32_t size);
    void HookWriteSized(void* address, const Site* site, uint32_t size);
    void HookCopy(void* destination, void* source, size_t size, const Site* site);
    void HookFill(void* destination, size_t size, const Site* site);

    void HookAcquire(void* key);
    void HookAcquireReference(void* key); // of an object, which an ordinary write may have put there
    void HookAcquireIf(int32_t taken, void* key);
    void HookRelease(void* key);
    void HookAcquireRelease(void* key);
    // A wait on handles is over: the runtime's result, and which it was for.
    void HookWaited(int32_t result, void* handle);
    void HookWaitedMany(int32_t result, void** span, int32_t all);
    void HookThreadEnds();
    void HookMonitorTaken(int32_t taken, void* lock);
    void HookMonitorFree(void* lock);
    // ReaderWriterLockSlim, where readers aren't ordered with each other.
    void HookWriterTaken(int32_t taken, void* lock);
    void HookUpgraderTaken(int32_t taken, void* lock);
    void HookReaderLeaves(void* lock);
    void HookUpgraderLeaves(void* lock);

    void HookIgnoreEnter();
    void HookIgnoreLeave();

    // A static constructor has finished; a thread is about to use a static.
    void HookStaticsReady();
    void HookStatics();
}
}
