#include "detector.h"
#include "platform.h"

#include <algorithm>
#include <atomic>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <mutex>
#include <new>
#include <vector>

namespace race
{
namespace
{
constexpr int kMaxThreads = 2048;
constexpr uint32_t kMaxStacks = 1u << 20;

Options options;
std::atomic<uint64_t> barriers, evictions, stackCount, stacksLost;

struct SpinLock
{
    std::atomic<uint32_t> held{0};
    void lock()
    {
        for (int i = 0; held.exchange(1, std::memory_order_acquire) != 0; i++)
            if (i > 64) YieldThread();
    }
    void unlock() { held.store(0, std::memory_order_release); }
};

// ---------------------------------------------------------------- threads --

std::atomic<int> threadsUsed{0}; // slots ever used: the length of every clock

struct Thread
{
    int slot;
    int id;
    int ignoreSync;
    uint32_t random;
    bool released; // and hasn't touched memory since
    uint64_t staticsSeen;
    uintptr_t stackLow, stackHigh;
    // The last stack captured, since the next access often has the same one.
    uint32_t lastStack;
    uint64_t lastHash;
    char name[16];
    char *arena, *arenaEnd; // for its next SyncVars
    uint64_t arenaFrom;     // the GC after which it got that
#ifdef RACE_UNWIND
    Unwind unwinds[1024]; // by return address, since the last GC
    uint64_t unwindsFrom;
#endif
    uint64_t clock[kMaxThreads]; // clock[slot] is this thread's own time
};

std::mutex threadsLock;
std::vector<int> freeSlots;
Thread* slots[kMaxThreads]; // kept after a thread ends, for reports

struct ThreadHolder
{
    Thread* thread = nullptr;
    ~ThreadHolder()
    {
        if (!thread) return;
        std::lock_guard<std::mutex> hold(threadsLock);
        freeSlots.push_back(thread->slot);
        thread = nullptr;
    }
};

#ifdef __GLIBC__
// A plain load instead of a call. glibc keeps room for a few of these in libraries
// that are loaded late, as this one is. Others don't.
__attribute__((tls_model("initial-exec")))
#endif
thread_local Thread* current;
thread_local ThreadHolder holder;

__attribute__((noinline)) Thread* StartThread()
{
    Thread* t;
    {
        std::lock_guard<std::mutex> hold(threadsLock);
        int slot;
        if (threadsUsed.load() < kMaxThreads && (freeSlots.empty() || threadsUsed.load() < 64))
        {
            // Prefer a new slot: a reused one can't see races with its last owner.
            slot = threadsUsed.load();
            slots[slot] = static_cast<Thread*>(Reserve(sizeof(Thread)));
            slots[slot]->clock[slot] = 1;
            threadsUsed.store(slot + 1);
        }
        else if (!freeSlots.empty())
        {
            slot = freeSlots.front();
            freeSlots.erase(freeSlots.begin());
        }
        else
        {
            fprintf(stderr, "race: more than %d threads at once\n", kMaxThreads);
            abort();
        }
        t = slots[slot];
        uint64_t own = t->clock[slot] + 1;
        memset(t->clock, 0, sizeof(t->clock));
        t->clock[slot] = own;
        t->slot = slot;
    }
    t->ignoreSync = 0;
    t->released = false;
    t->staticsSeen = 0;
    t->lastStack = 0;
    t->lastHash = 0;
    t->random = 2463534242u + t->slot * 7919u;
    t->id = CurrentThreadId();
    StackLimits(&t->stackLow, &t->stackHigh);
    holder.thread = t;
    current = t;
    return t;
}

inline Thread* Self()
{
    Thread* t = current;
    return LIKELY(t != nullptr) ? t : StartThread();
}

void Join(uint64_t* into, const uint64_t* from, int n)
{
    for (int i = 0; i < n; i++) into[i] = std::max(into[i], from[i]);
}

// Waits now and then, so that threads meet in ways they rarely would. Most
// races are near the end of a lock or a hand-over, on one side or the other:
// before a release, and at the first access after one.
inline void MaybeDelay(Thread* t)
{
    if (LIKELY(options.delay == 0)) return;
    uint32_t x = t->random;
    x ^= x << 13, x ^= x >> 17, x ^= x << 5;
    t->random = x;
    if (x % options.delay != 0) return;
    // Mostly long enough for another thread to take a lock, and now and then
    // for it to be woken up and finish something.
    uint32_t most = (x >> 28) == 0 ? 5000000 : 200000;
    SleepFor((x >> 4) % most);
}

// ----------------------------------------------------- synchronization keys --

// What was released to one address. They live until the next GC, which moves
// objects, so none is ever taken out of its list. That's why Find needs no lock.
struct SyncVar
{
    uintptr_t key;
    SyncVar* next;
    int room; // threads the clock has room for, a power of two
    int holder; // of a monitor, before .NET 10: the thread's slot + 1
    uint64_t clock[1];
};

uint64_t generation; // goes up at each GC, while every thread is stopped

constexpr size_t kBuckets = 1 << 20;
struct Bucket
{
    SpinLock lock; // to add to the list, or to change what's in it
    std::atomic<uint32_t> generation; // the list is empty if this isn't the current one
    std::atomic<SyncVar*> first;
};
Bucket buckets[kBuckets]; // memory is only used for the pages that are written to

SpinLock chunksLock;
std::vector<char*> chunks;
size_t chunksUsed; // since the last GC
constexpr size_t kChunk = 256 << 10;

size_t Hash(uintptr_t x)
{
    x ^= x >> 29;
    x *= 0x9E3779B97F4A7C15ull;
    return x >> 32;
}

Bucket& BucketOf(uintptr_t key) { return buckets[Hash(key) % kBuckets]; }

SyncVar* Find(Bucket& bucket, uintptr_t key)
{
    if (bucket.generation.load(std::memory_order_acquire) != generation) return nullptr;
    for (SyncVar* v = bucket.first.load(std::memory_order_acquire); v; v = v->next)
        if (v->key == key) return v;
    return nullptr;
}

SyncVar* NewVar(Thread* t, int threads)
{
    int room = 8;
    while (room < threads) room *= 2;
    size_t bytes = offsetof(SyncVar, clock) + sizeof(uint64_t) * room;
    if (t->arenaFrom != generation || t->arena + bytes > t->arenaEnd)
    {
        std::lock_guard<SpinLock> hold(chunksLock);
        if (chunksUsed == chunks.size()) chunks.push_back(static_cast<char*>(Reserve(kChunk)));
        t->arena = chunks[chunksUsed++];
        t->arenaEnd = t->arena + kChunk;
        t->arenaFrom = generation;
    }
    SyncVar* v = reinterpret_cast<SyncVar*>(t->arena);
    t->arena += bytes;
    v->room = room;
    v->holder = 0;
    memset(v->clock, 0, sizeof(uint64_t) * room);
    return v;
}

inline bool IsKey(void* key) { return reinterpret_cast<uintptr_t>(key) != 0; }

// A release at the same time may be seen in part. What this thread has to see was
// all there before the real operation let it get here, and a little more only
// means more order.
void Acquire(Thread* t, uintptr_t key)
{
    if (SyncVar* v = Find(BucketOf(key), key)) Join(t->clock, v->clock, v->room);
}

// With room for every thread. The bucket's lock is held.
SyncVar* Ensure(Thread* t, Bucket& bucket, uintptr_t key, int threads)
{
    SyncVar* v = Find(bucket, key);
    if (v && v->room >= threads) return v;
    SyncVar* bigger = NewVar(t, threads);
    bigger->key = key;
    if (v)
    {
        bigger->holder = v->holder;
        Join(bigger->clock, v->clock, v->room);
    }
    // The smaller one stays behind it, where nobody looks any more.
    bool empty = bucket.generation.load(std::memory_order_relaxed) != generation;
    bigger->next = empty ? nullptr : bucket.first.load(std::memory_order_relaxed);
    bucket.first.store(bigger, std::memory_order_release);
    bucket.generation.store(generation, std::memory_order_release);
    return bigger;
}

void Release(Thread* t, uintptr_t key, bool free = false)
{
    {
        Bucket& bucket = BucketOf(key);
        std::lock_guard<SpinLock> hold(bucket.lock);
        int threads = threadsUsed.load();
        SyncVar* v = Ensure(t, bucket, key, threads);
        if (free) v->holder = 0;
        // Joined, not replaced: this runs before the real store, so when two
        // threads store at once it can't tell whose value will be read.
        Join(v->clock, t->clock, threads);
    }
    t->clock[t->slot]++;
    t->released = true;
}

// ----------------------------------------------------------------- statics --

SpinLock staticsLock;
uint64_t staticsClock[kMaxThreads];
std::atomic<uint64_t> staticsVersion{0};

// ------------------------------------------------------------------ stacks --

struct Stack
{
    std::atomic<uint64_t> hash; // 0 is free, 1 is being written
    const Site* site;
    uintptr_t frames[kMaxFrames];
};
Stack* stacks;

uint64_t Add(uint64_t hash, uintptr_t pc)
{
    hash = (hash ^ pc) * 1099511628211ull;
    return hash ^ hash >> 31;
}

#ifdef RACE_UNWIND
// Windows x64 has no chain of frame pointers. Its unwind tables are slow to
// read, so each thread remembers what they say about a return address.
inline int Capture(Thread* t, void* frame, uintptr_t* frames, uint64_t* hash)
{
    int n = 0;
    uint64_t h = 1469598103934665603ull;
    uintptr_t at = reinterpret_cast<uintptr_t>(frame);
    uintptr_t pointer = reinterpret_cast<uintptr_t*>(at)[0], pc = reinterpret_cast<uintptr_t*>(at)[1], stack = at + 16;
    // A GC can free code, and another method's can take its place.
    uint64_t now = barriers.load(std::memory_order_relaxed);
    if (t->unwindsFrom != now)
    {
        memset(t->unwinds, 0, sizeof(t->unwinds));
        t->unwindsFrom = now;
    }
    while (pc >= 4096)
    {
        frames[n++] = pc;
        h = Add(h, pc);
        if (n == kMaxFrames || stack < t->stackLow || stack + 8 > t->stackHigh) break;
        Unwind& u = t->unwinds[(pc ^ pc >> 10) & 1023];
        if (u.pc != pc) u = FindUnwind(pc);
        if (!u.caller) break;
        uintptr_t caller = (u.fromFrame ? pointer : stack) + u.caller;
        if (caller <= stack || caller > t->stackHigh) break;
        if (u.saved != Unwind::kUnchanged)
        {
            uintptr_t saved = caller - u.saved;
            if (saved < stack || saved + 8 > t->stackHigh) break;
            pointer = *reinterpret_cast<uintptr_t*>(saved);
        }
        pc = *reinterpret_cast<uintptr_t*>(caller - 8);
        stack = caller;
    }
    *hash = h;
    return n;
}
#else
// Compiled .NET methods keep the usual chain of frame pointers everywhere
// else, so a stack is a few loads. A broken chain ends it early.
inline int Capture(Thread* t, void* frame, uintptr_t* frames, uint64_t* hash)
{
    int n = 0;
    uint64_t h = 1469598103934665603ull;
    uintptr_t at = reinterpret_cast<uintptr_t>(frame);
    while (n < kMaxFrames && at >= t->stackLow && at + 16 <= t->stackHigh && (at & 7) == 0)
    {
        uintptr_t up = reinterpret_cast<uintptr_t*>(at)[0];
        uintptr_t pc = reinterpret_cast<uintptr_t*>(at)[1];
#ifdef __aarch64__
        // .NET signs return addresses where the CPU can check them. The
        // signature is above the 48 bits of the address.
        pc &= (uintptr_t(1) << 48) - 1;
#endif
        if (pc < 4096) break;
        frames[n++] = pc;
        h = Add(h, pc);
        if (up <= at) break;
        at = up;
    }
    *hash = h;
    return n;
}
#endif

uint32_t SaveStack(Thread* t, void* frame, const Site* site)
{
    uintptr_t frames[kMaxFrames];
    uint64_t hash;
    int n = Capture(t, frame, frames, &hash);
    hash = (hash ^ reinterpret_cast<uintptr_t>(site)) * 1099511628211ull;
    hash ^= hash >> 32;
    if (hash < 2) hash = 2;
    if (hash == t->lastHash) return t->lastStack;

    for (uint32_t i = 0; i < 32; i++)
    {
        uint32_t index = (hash + i) & (kMaxStacks - 1);
        if (index == 0) continue;
        Stack& s = stacks[index];
        uint64_t seen = s.hash.load(std::memory_order_acquire);
        while (seen == 1)
        {
            YieldThread();
            seen = s.hash.load(std::memory_order_acquire);
        }
        if (seen == 0)
        {
            if (!s.hash.compare_exchange_strong(seen, 1)) { i--; continue; }
            s.site = site;
            memcpy(s.frames, frames, n * sizeof(uintptr_t));
            stackCount.fetch_add(1, std::memory_order_relaxed);
            s.hash.store(hash, std::memory_order_release);
            seen = hash;
        }
        if (seen == hash)
        {
            t->lastHash = hash;
            t->lastStack = index;
            return index;
        }
    }
    stacksLost.fetch_add(1, std::memory_order_relaxed);
    Hit(kStacksFull);
    return 0;
}

// ----------------------------------------------------------- shadow memory --

// Who last touched some bytes of an 8 byte word.
struct Cell
{
    std::atomic<uint64_t> epoch; // the thread's time << 16 | its slot; 0 is empty
    uint32_t stack;
    std::atomic<uint16_t> access; // the bytes, and kWrite
    uint16_t unused;
};
constexpr uint16_t kWrite = 0x100;
constexpr int kCells = 3;

struct alignas(64) Entry
{
    // The word's address >> 3 and the number of GCs, so that a GC empties the
    // whole table at once. A word that maps to a used entry takes it over.
    std::atomic<uint64_t> tag;
    SpinLock lock;
    uint32_t next;
    Cell cells[kCells];
};
static_assert(sizeof(Entry) == 64, "an entry is one cache line");

Entry* shadow;

// Each 64 KB of memory has its entries together, in the same order. A thread mostly
// touches memory near what it touched before, so the entries are in the CPU's caches
// too, and what a program has just allocated can't push itself out of the table.
constexpr int kBlockBits = 13; // of words
inline Entry& EntryOf(uintptr_t word)
{
    size_t block = Hash(word >> kBlockBits) << kBlockBits;
    return shadow[(block | (word & ((1 << kBlockBits) - 1))) & (options.shadowEntries - 1)];
}

__attribute__((noinline)) void Report(Thread* t, uintptr_t word, const Cell& cell, uint32_t stack, uint16_t access)
{
    if (!options.report || cell.stack == 0 || stack == 0) return;
    Race race{};
    race.address = word << 3;
    auto fill = [](Access& a, uint32_t id, int slot, bool write)
    {
        const Stack& s = stacks[id];
        a.site = s.site;
        memcpy(a.frames, s.frames, sizeof(a.frames));
        while (a.frameCount < kMaxFrames && a.frames[a.frameCount]) a.frameCount++;
        a.thread = slots[slot]->id;
        a.write = write;
    };
    fill(race.current, stack, t->slot, access & kWrite);
    fill(race.previous, cell.stack, cell.epoch.load(std::memory_order_relaxed) & 0xFFFF,
         cell.access.load(std::memory_order_relaxed) & kWrite);
    options.report(race);
}

// Who gets a reference to an object sees what was written to the object before the
// reference was stored, even if that was an ordinary write. .NET guarantees that,
// and pools of objects rely on it. So this thread comes after the one that stored it.
// The time it takes from there is that of now, which is a little too much.
void Learn(Thread* t, uint64_t stored)
{
    int from = stored & 0xFFFF;
    uint64_t seen = std::max(t->clock[from], stored >> 16);
    Join(t->clock, slots[from]->clock, threadsUsed.load());
    t->clock[from] = seen;
}

inline uint64_t TagOf(uintptr_t word) { return generation << 45 | (word & ((1ull << 45) - 1)); }
inline uint64_t EpochOf(Thread* t) { return t->clock[t->slot] << 16 | static_cast<uint64_t>(t->slot); }

// Most accesses repeat one this thread made since it last synchronized.
inline bool Repeats(Thread* t, uintptr_t word, uint16_t access)
{
    Entry& entry = EntryOf(word);
    if (entry.tag.load(std::memory_order_acquire) != TagOf(word)) return false;
    uint64_t epoch = EpochOf(t);
    for (Cell& c : entry.cells)
        if (c.epoch.load(std::memory_order_relaxed) == epoch && (c.access.load(std::memory_order_relaxed) & access) == access) return true;
    return false;
}

__attribute__((noinline)) void Touch(Thread* t, uintptr_t word, uint16_t access, const Site* site, void* frame, uint32_t& stack)
{
    if (Repeats(t, word, access)) return;
    Entry& entry = EntryOf(word);
    uint64_t tag = TagOf(word), epoch = EpochOf(t);
    if (stack == 0) stack = SaveStack(t, frame, site);

    std::lock_guard<SpinLock> hold(entry.lock);
    if (entry.tag.load(std::memory_order_relaxed) != tag)
    {
        uint64_t old = entry.tag.load(std::memory_order_relaxed);
        if (old >> 45 == generation && entry.cells[0].epoch.load(std::memory_order_relaxed))
            evictions.fetch_add(1, std::memory_order_relaxed);
        for (Cell& c : entry.cells) c.epoch.store(0, std::memory_order_relaxed);
        entry.tag.store(tag, std::memory_order_release);
    }

    Cell* put = nullptr;
    for (Cell& c : entry.cells)
    {
        uint64_t was = c.epoch.load(std::memory_order_relaxed);
        if (was == 0)
        {
            if (!put) put = &c;
            continue;
        }
        uint16_t had = c.access.load(std::memory_order_relaxed);
        int other = was & 0xFFFF;
        bool before = other == t->slot || was >> 16 <= t->clock[other];
        if (!before && (had & access & 0xFF) && ((had | access) & kWrite))
        {
            Report(t, word, c, stack, access);
            // Else everything in the object that it reads here would be a race too.
            if (site && site->reference && !(access & kWrite)) Learn(t, was);
            before = true; // reported: the new access can take its place
        }
        // An older access is covered when anything that races with it would
        // race with this one too.
        if (before && (had & ~access & 0xFF) == 0 && ((access & kWrite) || !(had & kWrite)))
        {
            if (put && put->epoch.load(std::memory_order_relaxed)) c.epoch.store(0, std::memory_order_relaxed);
            else put = &c;
        }
    }
    if (!put) put = &entry.cells[entry.next++ % kCells];
    put->access.store(0, std::memory_order_relaxed);
    put->stack = stack;
    put->epoch.store(epoch, std::memory_order_relaxed);
    put->access.store(access, std::memory_order_release);
}

// An atomic operation got the reference in this word.
void LearnFrom(Thread* t, uintptr_t word)
{
    Entry& entry = EntryOf(word);
    uint64_t tag = TagOf(word);
    if (entry.tag.load(std::memory_order_acquire) != tag) return;
    std::lock_guard<SpinLock> hold(entry.lock);
    if (entry.tag.load(std::memory_order_relaxed) != tag) return;
    for (Cell& c : entry.cells)
    {
        uint64_t was = c.epoch.load(std::memory_order_relaxed);
        if (was && (c.access.load(std::memory_order_relaxed) & kWrite) && was >> 16 > t->clock[was & 0xFFFF]) Learn(t, was);
    }
}

inline bool Watched(Thread* t, uintptr_t address)
{
    // Null and small offsets from it are about to throw. A thread's own stack
    // isn't shared.
    return address >= 0x10000 && !(address >= t->stackLow && address < t->stackHigh);
}

__attribute__((noinline)) void Range(Thread* t, void* pointer, size_t size, bool write, const Site* site, void* frame)
{
    if (UNLIKELY(t->released))
    {
        t->released = false;
        MaybeDelay(t);
    }
    uintptr_t address = reinterpret_cast<uintptr_t>(pointer);
    if (size == 0 || !Watched(t, address)) return;
    uint16_t kind = write ? kWrite : 0;
    uint32_t stack = 0;
    uintptr_t word = address >> 3, last = (address + size - 1) >> 3;
    int skip = address & 7;
    if (LIKELY(word == last))
    {
        Touch(t, word, kind | (((1u << size) - 1) << skip & 0xFF), site, frame, stack);
        return;
    }
    Touch(t, word, kind | (0xFFu << skip & 0xFF), site, frame, stack);
    // Beyond 4 KB only some words are checked. Steps are powers of two from
    // address zero, so ranges of different lengths still meet.
    uintptr_t step = 1;
    while ((last - word) / step > 512) step *= 2;
    for (uintptr_t w = (word + step) & ~(step - 1); w < last; w += step)
        if (w > word) Touch(t, w, kind | 0xFF, site, frame, stack);
    int end = ((address + size - 1) & 7) + 1;
    Touch(t, last, kind | ((1u << end) - 1), site, frame, stack);
}

// Whether an access within one word was here before. Everything else takes longer.
inline bool Quick(Thread* t, void* pointer, size_t size, uint16_t kind)
{
    if (size > 8) return false;
    uintptr_t address = reinterpret_cast<uintptr_t>(pointer);
    unsigned bytes = ((1u << size) - 1) << (address & 7);
    return bytes <= 0xFF && !t->released && Repeats(t, address >> 3, kind | bytes);
}
} // namespace

void Initialize(const Options& chosen)
{
    options = chosen;
    shadow = static_cast<Entry*>(Reserve(options.shadowEntries * sizeof(Entry)));
    stacks = static_cast<Stack*>(Reserve(size_t(kMaxStacks) * sizeof(Stack)));
    generation = 1;
}

void Barrier()
{
    barriers.fetch_add(1, std::memory_order_relaxed);
    if (++generation == 1 << 19)
    {
        memset(static_cast<void*>(shadow), 0, options.shadowEntries * sizeof(Entry));
        memset(static_cast<void*>(buckets), 0, sizeof(buckets));
        for (int i = 0; i < threadsUsed.load(); i++) slots[i]->arenaFrom = 0;
        generation = 1;
    }
    chunksUsed = 0; // and every list is empty
}

static std::atomic<uint32_t> limits;
void Hit(Limit limit)
{
    if (!(limits.load(std::memory_order_relaxed) & limit)) limits.fetch_or(limit);
}
uint32_t LimitsHit() { return limits.load(); }

uint32_t SaveStack(void* frame) { return SaveStack(Self(), frame, nullptr); }

int StackFrames(uint32_t stack, uintptr_t* frames)
{
    memcpy(frames, stacks[stack].frames, sizeof(stacks[stack].frames));
    int n = 0;
    while (n < kMaxFrames && frames[n]) n++;
    return n;
}

int ThreadId() { return Self()->id; }

Counters GetCounters()
{
    return {barriers.load(), evictions.load(), stackCount.load(), stacksLost.load()};
}

extern "C"
{
WALKED void HookRead(void* address, const Site* site)
{
    Thread* t = Self();
    if (Quick(t, address, site->size, 0)) return;
    Range(t, address, site->size, false, site, FRAME);
}

WALKED void HookWrite(void* address, const Site* site)
{
    Thread* t = Self();
    if (Quick(t, address, site->size, kWrite)) return;
    Range(t, address, site->size, true, site, FRAME);
}

WALKED void HookReadSized(void* address, const Site* site, uint32_t size)
{
    Range(Self(), address, size, false, site, FRAME);
}

WALKED void HookWriteSized(void* address, const Site* site, uint32_t size)
{
    Range(Self(), address, size, true, site, FRAME);
}

WALKED void HookCopy(void* destination, void* source, size_t size, const Site* site)
{
    Thread* t = Self();
    Range(t, source, size, false, site, FRAME);
    Range(t, destination, size, true, site, FRAME);
}

WALKED void HookFill(void* destination, size_t size, const Site* site)
{
    Range(Self(), destination, size, true, site, FRAME);
}

void HookAcquire(void* key)
{
    Thread* t = Self();
    if (t->ignoreSync == 0 && IsKey(key)) Acquire(t, reinterpret_cast<uintptr_t>(key));
}

void HookAcquireReference(void* key)
{
    Thread* t = Self();
    if (t->ignoreSync != 0 || !IsKey(key)) return;
    Acquire(t, reinterpret_cast<uintptr_t>(key));
    LearnFrom(t, reinterpret_cast<uintptr_t>(key) >> 3);
}

void HookAcquireIf(int32_t taken, void* key)
{
    if (taken & 0xFF) HookAcquire(key);
}

void HookRelease(void* key)
{
    Thread* t = Self();
    if (t->ignoreSync != 0 || !IsKey(key)) return;
    MaybeDelay(t);
    Release(t, reinterpret_cast<uintptr_t>(key));
}

void HookAcquireRelease(void* key)
{
    HookAcquire(key);
    HookRelease(key);
}

// A thread that ends without letting go of a mutex wrote nothing down about it.
// So who gets one like that comes after every thread that has ended.
static SpinLock endedLock;
static uint64_t endedClock[kMaxThreads];

void HookThreadEnds()
{
    Thread* t = Self();
    std::lock_guard<SpinLock> hold(endedLock);
    Join(endedClock, t->clock, threadsUsed.load());
    t->clock[t->slot]++;
}

static void AfterEnded()
{
    Thread* t = Self();
    std::lock_guard<SpinLock> hold(endedLock);
    Join(t->clock, endedClock, threadsUsed.load());
}

void HookMonitorTaken(int32_t taken, void* lock)
{
    Thread* t = Self();
    if (!(taken & 0xFF) || t->ignoreSync != 0 || !IsKey(lock)) return;
    uintptr_t key = reinterpret_cast<uintptr_t>(lock);
    Bucket& bucket = BucketOf(key);
    std::lock_guard<SpinLock> hold(bucket.lock);
    int threads = threadsUsed.load();
    SyncVar* v = Ensure(t, bucket, key, threads);
    Join(t->clock, v->clock, v->room);
    // The last holder let go where the detector can't see it. That was at some
    // time before now, so what it has done by now is a little too much.
    if (v->holder && v->holder != t->slot + 1) Join(t->clock, slots[v->holder - 1]->clock, threads);
    v->holder = t->slot + 1;
}

void HookMonitorFree(void* lock)
{
    Thread* t = Self();
    if (t->ignoreSync != 0 || !IsKey(lock)) return;
    MaybeDelay(t);
    Release(t, reinterpret_cast<uintptr_t>(lock), true);
}

constexpr int32_t kAbandoned = 0x80, kTimedOut = 0x102;

void HookWaited(int32_t result, void* handle)
{
    if (result < 0 || result == kTimedOut) return;
    HookAcquire(handle);
    if (result == kAbandoned) AfterEnded();
}

void HookWaitedMany(int32_t result, void** span, int32_t all)
{
    // A ReadOnlySpan<IntPtr>: the address of the first, then how many.
    void** handles = static_cast<void**>(span[0]);
    int count = *reinterpret_cast<int*>(span + 1);
    if (result < 0 || result == kTimedOut) return;
    bool abandoned = result >= kAbandoned && result < kAbandoned + count;
    if (abandoned) AfterEnded();
    if (all & 0xFF)
        for (int i = 0; i < count; i++) HookAcquire(handles[i]);
    else if ((result -= abandoned ? kAbandoned : 0) < count)
        HookAcquire(handles[result]);
}

// Three clocks: of the writers at the lock's own address, and of the readers and
// the upgradeable readers at the next ones, which nothing else uses.
static void* Readers(void* lock) { return static_cast<char*>(lock) + 1; }
static void* Upgraders(void* lock) { return static_cast<char*>(lock) + 2; }

void HookWriterTaken(int32_t taken, void* lock)
{
    if (!(taken & 0xFF)) return;
    HookAcquire(lock);
    HookAcquire(Readers(lock));
}

void HookUpgraderTaken(int32_t taken, void* lock)
{
    if (!(taken & 0xFF)) return;
    HookAcquire(lock);
    HookAcquire(Upgraders(lock));
}

void HookReaderLeaves(void* lock) { HookRelease(Readers(lock)); }

void HookUpgraderLeaves(void* lock)
{
    HookRelease(Readers(lock));
    HookRelease(Upgraders(lock));
}

void HookIgnoreEnter() { Self()->ignoreSync++; }

void HookIgnoreLeave() { Self()->ignoreSync--; }

void HookStaticsReady()
{
    Thread* t = Self();
    {
        std::lock_guard<SpinLock> hold(staticsLock);
        Join(staticsClock, t->clock, threadsUsed.load());
        staticsVersion.fetch_add(1, std::memory_order_release);
    }
    t->clock[t->slot]++;
}

void HookStatics()
{
    Thread* t = Self();
    uint64_t version = staticsVersion.load(std::memory_order_acquire);
    if (LIKELY(t->staticsSeen == version)) return;
    std::lock_guard<SpinLock> hold(staticsLock);
    Join(t->clock, staticsClock, threadsUsed.load());
    t->staticsSeen = staticsVersion.load(std::memory_order_relaxed);
}
}
}
