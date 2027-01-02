#include "stacks.h"

#include <algorithm>
#include <cstring>

namespace race
{
namespace
{
constexpr uint32_t kMaxStacks = 1u << 20;

struct Stack
{
    static constexpr uint64_t kFree = 0, kBusy = 1, kRetired = 2; // others are hashes
    std::atomic<uint64_t> hash;
    const Site* site;
    std::array<uintptr_t, kMaxFrames> frames; // up to the first 0

    std::span<const uintptr_t> Frames() const { return {frames.begin(), std::find(frames.begin(), frames.end(), 0)}; }
};
std::span<Stack> stacks;
std::atomic<uint64_t> stackCount, stacksLost;

uint64_t Add(uint64_t hash, uintptr_t pc)
{
    hash = (hash ^ pc) * 1099511628211ull;
    return hash ^ hash >> 31;
}
}

void InitializeStacks() { stacks = ReserveArray<Stack>(kMaxStacks); }
uint64_t StackCount() { return stackCount.load(); }
uint64_t StacksLost() { return stacksLost.load(); }

void StackWalker::Start()
{
    StackLimits(&low, &high);
    lastStack = 0;
    lastHash.store(0, std::memory_order_relaxed);
}

#ifdef RACE_UNWIND
// Windows x64 has no chain of frame pointers. Its unwind tables are slow to
// read, so each thread remembers what they say about a return address.
inline int StackWalker::Capture(void* frame, std::span<uintptr_t, kMaxFrames> frames, uint64_t& hash)
{
    int n = 0;
    hash = 1469598103934665603ull;
    uintptr_t at = reinterpret_cast<uintptr_t>(frame);
    uintptr_t pointer = LoadWord(at), pc = LoadWord(at + 8), stack = at + 16;
    // A GC can free code, and another method's can take its place.
    uint64_t now = GarbageCollections();
    if (unwindsFrom != now)
    {
        unwinds.fill({});
        unwindsFrom = now;
    }
    while (pc >= 4096)
    {
        frames[n++] = pc;
        hash = Add(hash, pc);
        if (n == kMaxFrames || stack < low || stack + 8 > high) break;
        Unwind& u = unwinds[(pc ^ pc >> 10) % unwinds.size()];
        if (u.pc != pc) u = FindUnwind(pc);
        if (!u.caller) break;
        uintptr_t caller = (u.fromFrame ? pointer : stack) + u.caller;
        if (caller <= stack || caller > high) break;
        if (u.saved != Unwind::kUnchanged)
        {
            uintptr_t saved = caller - u.saved;
            if (saved < stack || saved + 8 > high) break;
            pointer = LoadWord(saved);
        }
        pc = LoadWord(caller - 8);
        stack = caller;
    }
    return n;
}
#else
// Compiled .NET methods keep the usual chain of frame pointers everywhere
// else, so a stack is a few loads. A broken chain ends it early.
inline int StackWalker::Capture(void* frame, std::span<uintptr_t, kMaxFrames> frames, uint64_t& hash)
{
    int n = 0;
    hash = 1469598103934665603ull;
    uintptr_t at = reinterpret_cast<uintptr_t>(frame);
    while (n < kMaxFrames && at >= low && at + 16 <= high && (at & 7) == 0)
    {
        uintptr_t up = LoadWord(at), pc = LoadWord(at + 8);
#ifdef __aarch64__
        // .NET signs return addresses where the CPU can check them. The
        // signature is above the 48 bits of the address.
        pc &= (uintptr_t(1) << 48) - 1;
#endif
        if (pc < 4096) break;
        frames[n++] = pc;
        hash = Add(hash, pc);
        if (up <= at) break;
        at = up;
    }
    return n;
}
#endif

uint32_t StackWalker::Save(void* frame, const Site* site)
{
    std::array<uintptr_t, kMaxFrames> frames;
    uint64_t hash;
    int n = Capture(frame, frames, hash);
    hash = (hash ^ reinterpret_cast<uintptr_t>(site)) * 1099511628211ull;
    hash ^= hash >> 32;
    hash = std::max(hash, Stack::kRetired + 1);
    if (hash == lastHash.load(std::memory_order_relaxed)) return lastStack;

    for (uint32_t i = 0; i < 32; i++)
    {
        uint32_t index = (hash + i) & (kMaxStacks - 1);
        if (index == 0) continue;
        Stack& s = stacks[index];
        uint64_t seen = s.hash.load(std::memory_order_acquire);
        if (seen == Stack::kFree && s.hash.compare_exchange_strong(seen, Stack::kBusy, std::memory_order_acquire))
        {
            s.site = site;
            std::copy_n(frames.begin(), n, s.frames.begin());
            stackCount.fetch_add(1, std::memory_order_relaxed);
            s.hash.store(hash, std::memory_order_release);
            seen = hash;
        }
        while (seen == Stack::kBusy)
        {
            YieldThread();
            seen = s.hash.load(std::memory_order_acquire);
        }
        if (seen == hash)
        {
            lastStack = index;
            lastHash.store(hash, std::memory_order_relaxed);
            return index;
        }
    }
    stacksLost.fetch_add(1, std::memory_order_relaxed);
    Hit(kStacksFull);
    return 0;
}

std::span<const uintptr_t> StackFrames(uint32_t stack) { return stacks[stack].Frames(); }
const Site* StackSite(uint32_t stack) { return stacks[stack].site; }

void RetireStacks(const std::function<bool(uint32_t, const Site*, std::span<const uintptr_t>)>& gone)
{
    for (uint32_t i = 1; i < stacks.size(); i++)
    {
        Stack& s = stacks[i];
        // One that is being written is of code that runs, so that stays.
        uint64_t hash = s.hash.load(std::memory_order_acquire);
        if (hash <= Stack::kRetired || !gone(i, s.site, s.Frames())) continue;
        s.hash.store(Stack::kRetired, std::memory_order_relaxed);
        ForgetStack(hash);
    }
}
}
