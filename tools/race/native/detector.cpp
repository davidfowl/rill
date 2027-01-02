#include "detector.h"
#include "mutex.h"
#include "platform.h"
#include "stacks.h"

#include <algorithm>
#include <array>
#include <atomic>
#include <cstring>
#include <deque>
#include <vector>

namespace race
{
namespace
{
constexpr int kMaxThreads = 2048;

Options options;
std::atomic<uint64_t> barriers, evictions;
std::atomic<bool> tooManyThreads; // since when orders are missing, so races can't be told

// ---------------------------------------------------------------- threads --

std::atomic<int> threadsUsed{0}; // slots ever used: the length of every clock

// By slot, how far along the threads were when this was written down. Others read
// one while its thread adds to it. They may see a part of that, which is fine: what
// they have to see was there before the real operation let them get here, and a little
// more only means more order. They aren't atomic as loops over them have to be quick.
using Clock = std::array<uint64_t, kMaxThreads>;

struct Thread
{
    int slot; // kMaxThreads if it got none, and isn't followed
    int id;
    int ignoreSync;
    uint32_t random;
    bool released; // and hasn't touched memory since. Always, without a slot
    uint64_t staticsSeen;
    StackWalker walker;
    char *arena, *arenaEnd; // for its next SyncVars
    uint64_t arenaFrom;     // the GC after which it got that
    std::atomic<uint64_t> began; // the slot's time when this thread got it
    Clock clock; // clock[slot] is this thread's own time
    Clock past;  // what the slot's earlier threads knew
};

Mutex threadsLock;
std::deque<int> freeSlots GUARDED_BY(threadsLock);
std::vector<Thread*> unfollowed GUARDED_BY(threadsLock); // free ones without a slot
std::array<Thread*, kMaxThreads> slots; // kept after a thread ends, for reports

#ifdef __GLIBC__
// A plain load instead of a call. glibc keeps room for a few of these in libraries
// that are loaded late, as this one is. Others don't.
__attribute__((tls_model("initial-exec")))
#endif
thread_local Thread* current;

struct ThreadHolder
{
    Thread* thread = nullptr;
    ~ThreadHolder()
    {
        if (!thread) return;
        current = nullptr;
        Hold hold(threadsLock);
        if (thread->slot == kMaxThreads) unfollowed.push_back(thread);
        else freeSlots.push_back(thread->slot);
    }
};
[[clang::always_destroy]] thread_local ThreadHolder holder;

Thread* NewThread()
{
    Hold hold(threadsLock);
    int used = threadsUsed.load();
    if (used < kMaxThreads && (freeSlots.empty() || used < 64))
    {
        // Prefer a new slot: a reused one can't see races with its last owner.
        Thread* t = slots[used] = ReserveArray<Thread>(1).data();
        t->slot = used;
        t->clock[used] = 1;
        threadsUsed.store(used + 1);
        return t;
    }
    if (freeSlots.empty())
    {
        Hit(kThreads);
        tooManyThreads = true;
        Thread* t;
        if (unfollowed.empty()) t = ReserveArray<Thread>(1).data();
        else t = unfollowed.back(), unfollowed.pop_back();
        t->slot = kMaxThreads;
        return t;
    }
    Thread* t = slots[freeSlots.front()];
    freeSlots.pop_front();
    // See Learn, which may read this at the same time.
    for (int i = 0; i < used; i++) t->past[i] = std::max(t->past[i], t->clock[i]);
    uint64_t own = t->clock[t->slot] + 1;
    t->began.store(own, std::memory_order_release);
    std::atomic_thread_fence(std::memory_order_release);
    std::fill_n(t->clock.begin(), used, 0);
    t->clock[t->slot] = own;
    return t;
}

// Its own time. Only for one that has a slot, which is then a good index.
inline uint64_t& Now(Thread* t) { return t->clock.data()[t->slot]; }

inline bool Followed(const Thread* t) { return t->slot != kMaxThreads; }

__attribute__((noinline)) Thread* StartThread()
{
    Thread* t = NewThread();
    bool followed = Followed(t);
    t->ignoreSync = followed ? 0 : 1;
    t->released = !followed;
    t->staticsSeen = 0;
    t->random = 2463534242u + t->slot * 7919u;
    t->id = CurrentThreadId();
    t->walker.Start();
    holder.thread = t;
    return current = t;
}

inline Thread* Self()
{
    Thread* t = current;
    return LIKELY(t != nullptr) ? t : StartThread();
}

void Join(std::span<uint64_t> into, std::span<const uint64_t> from, int n)
{
    uint64_t* __restrict to = into.first(n).data();
    const uint64_t* __restrict with = from.first(n).data();
    for (int i = 0; i < n; i++) to[i] = std::max(to[i], with[i]);
}

// Everything that the thread which had the slot at that time knows by now. If it
// has ended, that's in `past`, with what others knew that had the slot before.
void JoinThread(Thread* t, int slot, uint64_t time)
{
    const Thread& other = *slots[slot];
    int threads = threadsUsed.load();
    Join(t->clock, other.clock, threads);
    std::atomic_thread_fence(std::memory_order_acquire);
    if (time < other.began.load(std::memory_order_acquire)) Join(t->clock, other.past, threads);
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
    uint64_t holderTime; // when it got it

    std::span<uint64_t> Times() { return {reinterpret_cast<uint64_t*>(this + 1), static_cast<size_t>(room)}; } // right behind it
};

uint64_t generation; // goes up at each GC, while every thread is stopped

constexpr size_t kBuckets = 1 << 20;
struct Bucket
{
    SpinLock lock; // to add to the list, or to change what's in it
    std::atomic<uint32_t> generation; // the list is empty if this isn't the current one
    std::atomic<SyncVar*> first;
};
std::array<Bucket, kBuckets> buckets; // memory is only used for the pages that are written to

SpinLock chunksLock;
std::vector<std::span<char>> chunks GUARDED_BY(chunksLock);
size_t chunksUsed GUARDED_BY(chunksLock); // since the last GC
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
    size_t bytes = sizeof(SyncVar) + sizeof(uint64_t) * room;
    static_assert(sizeof(SyncVar) + sizeof(Clock) <= kChunk);
    if (t->arenaFrom != generation || static_cast<size_t>(t->arenaEnd - t->arena) < bytes)
    {
        Hold hold(chunksLock);
        if (chunksUsed == chunks.size()) chunks.push_back(ReserveArray<char>(kChunk));
        std::span<char> chunk = chunks[chunksUsed++];
        t->arena = chunk.data();
        t->arenaEnd = t->arena + chunk.size();
        t->arenaFrom = generation;
    }
    SyncVar* v = reinterpret_cast<SyncVar*>(t->arena);
    t->arena += bytes;
    v->room = room;
    v->holder = 0;
    std::ranges::fill(v->Times(), 0);
    return v;
}

inline bool IsKey(void* key) { return reinterpret_cast<uintptr_t>(key) != 0; }

// A release at the same time may be seen in part, see Clock.
void Acquire(Thread* t, uintptr_t key)
{
    if (SyncVar* v = Find(BucketOf(key), key)) Join(t->clock, v->Times(), v->room);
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
        bigger->holderTime = v->holderTime;
        Join(bigger->Times(), v->Times(), v->room);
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
        Hold hold(bucket.lock);
        int threads = threadsUsed.load();
        SyncVar* v = Ensure(t, bucket, key, threads);
        if (free) v->holder = 0;
        // Joined, not replaced: this runs before the real store, so when two
        // threads store at once it can't tell whose value will be read.
        Join(v->Times(), t->clock, threads);
    }
    Now(t)++;
    t->released = true;
}

// ----------------------------------------------------------------- statics --

SpinLock staticsLock;
Clock staticsClock GUARDED_BY(staticsLock);
std::atomic<uint64_t> staticsVersion{0};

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
    std::array<Cell, kCells> cells;
};
static_assert(sizeof(Entry) == 64, "an entry is one cache line");

std::span<Entry> shadow;

// Each 64 KB of memory has its entries together, in the same order. A thread mostly
// touches memory near what it touched before, so the entries are in the CPU's caches
// too, and what a program has just allocated can't push itself out of the table.
constexpr int kBlockBits = 13; // of words
inline Entry& EntryOf(uintptr_t word)
{
    size_t block = Hash(word >> kBlockBits) << kBlockBits;
    // Unchecked, as this is most of what the detector does. The mask keeps it inside.
    return shadow.data()[(block | (word & ((1 << kBlockBits) - 1))) & (options.shadowEntries - 1)];
}

__attribute__((noinline)) void Report(Thread* t, uintptr_t word, const Cell& cell, uint32_t stack, uint16_t access)
{
    if (!options.report || cell.stack == 0 || stack == 0 || tooManyThreads.load(std::memory_order_relaxed)) return;
    Race race{};
    race.address = word << 3;
    uint64_t epoch = cell.epoch.load(std::memory_order_relaxed);
    race.current = {stack, t->id, {}, (access & kWrite) != 0};
    race.previous = {cell.stack, slots[epoch & 0xFFFF]->id, {}, (cell.access.load(std::memory_order_relaxed) & kWrite) != 0};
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
    JoinThread(t, from, stored >> 16);
    t->clock[from] = seen;
}

inline uint64_t TagOf(uintptr_t word) { return generation << 45 | (word & ((1ull << 45) - 1)); }
inline uint64_t EpochOf(Thread* t) { return Now(t) << 16 | static_cast<uint64_t>(t->slot); }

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
    if (stack == 0) stack = t->walker.Save(frame, site);

    Hold hold(entry.lock);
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
    Hold hold(entry.lock);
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
    return address >= 0x10000 && !(address >= t->walker.low && address < t->walker.high);
}

__attribute__((noinline)) void Range(Thread* t, void* pointer, size_t size, bool write, const Site* site, void* frame)
{
    if (UNLIKELY(t->released))
    {
        if (!Followed(t)) return;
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
    shadow = ReserveArray<Entry>(options.shadowEntries);
    InitializeStacks();
    generation = 1;
}

// Every thread is stopped, so nobody has these locks.
void Barrier() UNCHECKED
{
    barriers.fetch_add(1, std::memory_order_relaxed);
    if (++generation == 1 << 19)
    {
        memset(static_cast<void*>(shadow.data()), 0, shadow.size_bytes());
        memset(static_cast<void*>(buckets.data()), 0, sizeof(buckets));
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

uint32_t SaveStack(void* frame) { return Self()->walker.Save(frame, nullptr); }

int ThreadId() { return Self()->id; }
uint64_t GarbageCollections() { return barriers.load(std::memory_order_relaxed); }

void ForgetStack(uint64_t hash)
{
    Hold hold(threadsLock);
    for (int i = 0; i < threadsUsed.load(); i++)
    {
        uint64_t expected = hash;
        slots[i]->walker.lastHash.compare_exchange_strong(expected, 0);
    }
}

Counters GetCounters()
{
    return {barriers.load(), evictions.load(), StackCount(), StacksLost()};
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
static Clock endedClock GUARDED_BY(endedLock);

void HookThreadEnds()
{
    Thread* t = Self();
    if (!Followed(t)) return;
    Hold hold(endedLock);
    Join(endedClock, t->clock, threadsUsed.load());
    Now(t)++;
}

static void AfterEnded()
{
    Thread* t = Self();
    if (!Followed(t)) return;
    Hold hold(endedLock);
    Join(t->clock, endedClock, threadsUsed.load());
}

void HookMonitorTaken(int32_t taken, void* lock)
{
    Thread* t = Self();
    if (!(taken & 0xFF) || t->ignoreSync != 0 || !IsKey(lock)) return;
    uintptr_t key = reinterpret_cast<uintptr_t>(lock);
    Bucket& bucket = BucketOf(key);
    Hold hold(bucket.lock);
    int threads = threadsUsed.load();
    SyncVar* v = Ensure(t, bucket, key, threads);
    Join(t->clock, v->Times(), v->room);
    // The last holder let go where the detector can't see it. That was at some
    // time before now, so what it has done by now is a little too much.
    if (v->holder && v->holder != t->slot + 1) JoinThread(t, v->holder - 1, v->holderTime);
    v->holder = t->slot + 1;
    v->holderTime = Now(t);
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
    struct HandleSpan
    {
        void** first;
        int32_t count;
    };
    const auto& given = *reinterpret_cast<const HandleSpan*>(span);
    std::span<void*> handles(given.first, std::max(given.count, 0));
    int count = static_cast<int>(handles.size());
    if (result < 0 || result == kTimedOut) return;
    bool abandoned = result >= kAbandoned && result < kAbandoned + count;
    if (abandoned) AfterEnded();
    if (all & 0xFF)
        for (void* handle : handles) HookAcquire(handle);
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
    if (!Followed(t)) return;
    {
        Hold hold(staticsLock);
        Join(staticsClock, t->clock, threadsUsed.load());
        staticsVersion.fetch_add(1, std::memory_order_release);
    }
    Now(t)++;
}

void HookStatics()
{
    Thread* t = Self();
    uint64_t version = staticsVersion.load(std::memory_order_acquire);
    if (LIKELY(t->staticsSeen == version) || !Followed(t)) return;
    Hold hold(staticsLock);
    Join(t->clock, staticsClock, threadsUsed.load());
    t->staticsSeen = staticsVersion.load(std::memory_order_relaxed);
}
}
}
