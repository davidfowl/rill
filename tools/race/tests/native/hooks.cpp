// Calls the hooks as rewritten code would, at moments that a real program
// rarely gets to. Objects are made up, and so is the GC.
#include "test.h"

#include "../../native/detector.h"
#include "../../native/lock_state.h"
#include "../../native/stacks.h"

#include <atomic>
#include <chrono>
#include <memory>
#include <random>
#include <set>
#include <vector>
#ifndef _WIN32
#include <pthread.h>
#endif

using namespace race;

namespace
{
// What the hooks know about objects: they start with the address of their type.
struct Object
{
    uintptr_t type = 1;
    int64_t fields[4] = {};
};
using Reference = std::unique_ptr<Object>;
Reference New() { return std::make_unique<Object>(); }

std::atomic<int> races, stuck, possible;
LockSite here{};

// The sanitizers make everything many times slower.
#if defined(__has_feature)
#if __has_feature(address_sanitizer)
constexpr int kLess = 10;
#else
constexpr int kLess = 1;
#endif
#else
constexpr int kLess = 1;
#endif

void Start()
{
    Options options;
    options.shadowEntries = 1 << 16;
    options.report = [](const Race&) { races++; };
    Initialize(options);
    InitializeLocks([](LockCycle&& cycle) { cycle.stuck ? stuck++ : possible++; });
}

// Everything moves, as in a compacting GC. What was there can't be read any more.
void Collect(std::initializer_list<Reference*> objects, const std::function<void()>& meanwhile = [] {})
{
    Barrier();
    std::vector<uintptr_t> from = LockAddresses(), to(from.size());
    std::vector<Reference> moved;
    for (Reference* object : objects)
    {
        Reference now = std::make_unique<Object>(**object);
        for (size_t i = 0; i < from.size(); i++)
            if (from[i] == reinterpret_cast<uintptr_t>(object->get())) to[i] = reinterpret_cast<uintptr_t>(now.get());
        moved.push_back(std::move(now));
    }
    auto next = moved.begin();
    for (Reference* object : objects) object->swap(*next++);
    moved.clear();
    meanwhile();
    MoveLocks(from, to);
}

// WaitAsync, which gets the semaphore at once.
void TakeAsync(Object* semaphore, Object* task)
{
    HookLockSite(&here);
    HookSemaphoreAskAsync(semaphore);
    HookSemaphoreResult(task);
    HookSemaphoreTakenAsync(1, semaphore);
}

void Release(Object* semaphore)
{
    HookSemaphoreFree(semaphore, 1);
    HookSemaphoreFreed();
}

// The program's other threads go on while the detector looks for deadlocks, and
// a GC can begin at any time.
void SearchDuringGC()
{
    Start();
    Reference semaphore = New(), task = New();
    HookSemaphoreMade(semaphore.get(), 1);
    HookRun(task.get());
    TakeAsync(semaphore.get(), task.get());
    Release(semaphore.get());
    TakeAsync(semaphore.get(), task.get());
    HookSemaphoreAsk(semaphore.get(), -1, nullptr); // it waits for itself
    FindStuckThreads();
    Collect({&semaphore, &task}, [] { FindStuckThreads(); });
    FindStuckThreads();
    FindStuckThreads();
    CHECK(stuck == 1);
}

// WaitAsync with a time limit has to wait, another thread releases the
// semaphore, and there is a GC, all before WaitAsync returns.
void GCInsideWaitAsync()
{
    Start();
    Reference semaphore = New(), task = New(), waiter = New(), wrapper = New();
    HookSemaphoreMade(semaphore.get(), 1);
    std::atomic<int> step{0};
    auto reach = [&](int n) { while (step < n) std::this_thread::yield(); };
    std::thread other([&]
    {
        HookRun(task.get());
        TakeAsync(semaphore.get(), task.get());
        Release(semaphore.get());
        TakeAsync(semaphore.get(), task.get());
        step = 1;
        reach(2);
        HookSemaphoreFree(semaphore.get(), 1);
        HookSemaphoreUnqueued(semaphore.get(), waiter.get());
        HookSemaphoreFreed();
        step = 3;
    });
    reach(1);
    HookLockSite(&here);
    HookSemaphoreAskAsync(semaphore.get());
    HookSemaphoreQueued(waiter.get(), semaphore.get());
    step = 2;
    reach(3);
    other.join();
    Collect({&semaphore, &task, &waiter, &wrapper});
    HookSemaphoreResult(wrapper.get());
    HookSemaphoreTakenAsync(0, semaphore.get());
    HookTaskRead(wrapper.get());
    HookRun(task.get());
    HookSemaphoreAsk(semaphore.get(), -1, nullptr);
    FindStuckThreads();
    FindStuckThreads();
    CHECK(stuck == 1);
}

// Two locks at a time of many, always the lower one first, as with accounts
// that have numbers.
void ManyOrders()
{
    Start();
    std::vector<Object> locks(400);
    std::vector<std::thread> threads;
    auto began = std::chrono::steady_clock::now();
    auto both = [&](size_t a, size_t b)
    {
        for (size_t i : {a, b}) HookLockAsk(&locks[i]), HookLockTaken(&locks[i]);
        for (size_t i : {b, a}) HookLockFree(&locks[i]);
    };
    for (unsigned n = 0; n < 8; n++)
        threads.emplace_back([&, n]
        {
            std::minstd_rand random(n + 1);
            for (int i = 0; i < 10000 / kLess; i++)
            {
                size_t a = random() % 399, b = a + 1 + random() % (399 - a);
                both(a, b);
            }
        });
    for (std::thread& t : threads) t.join();
    CHECK(possible == 0);
    OnThread([&] { both(399, 0); });
    CHECK(possible > 0);
    // And it stays quick after that.
    OnThread([&] { for (size_t i = 0; i < 399; i++) both(i, 399), both(0, i + 1); });
    CHECK(std::chrono::steady_clock::now() - began < std::chrono::seconds(20));
}

// One lock that stays, and a new one inside it each time.
void NewLockInside()
{
    Start();
    Object outer;
    std::vector<Object> inner(210000 / kLess);
    auto began = std::chrono::steady_clock::now();
    for (Object& o : inner)
    {
        HookLockAsk(&outer), HookLockTaken(&outer);
        HookLockAsk(&o), HookLockTaken(&o);
        HookLockFree(&o), HookLockFree(&outer);
    }
    // And the other way around.
    Object last;
    for (size_t i = 0; i < 5000 / kLess; i++)
    {
        HookLockAsk(&inner[i]), HookLockTaken(&inner[i]);
        HookLockAsk(&last), HookLockTaken(&last);
        HookLockFree(&last), HookLockFree(&inner[i]);
    }
    CHECK(possible == 0);
    CHECK(std::chrono::steady_clock::now() - began < std::chrono::seconds(10));
}

// Random orders, compared with a slow search that is easy to get right.
void RandomOrders()
{
    Start();
    struct Order { size_t from, to, thread; };
    int with = 0, rounds = 3000 / kLess;
    for (int round = 0; round < rounds; round++)
    {
        std::minstd_rand random(round + 1);
        size_t count = 3 + random() % 8;
        std::vector<Object> locks(count), later(count);
        std::vector<LockThread> threads(2 + random() % 5);
        for (size_t t = 0; t < threads.size(); t++) threads[t].Reset(t, t + 1);
        std::vector<Order> orders;
        LockOrder order;
        possible = 0;
        Hold hold(lockGraph);
        bool expected = false;
        // From the last order's lock back to its first.
        std::function<bool(std::vector<Order>&)> closes = [&](std::vector<Order>& path)
        {
            for (const Order& o : orders)
            {
                bool fits = o.from == path.back().to;
                for (const Order& p : path) fits &= p.thread != o.thread && p.from != o.from;
                if (!fits) continue;
                path.push_back(o);
                if (o.to == path.front().from || (path.size() < 5 && closes(path))) return true;
                path.pop_back();
            }
            return false;
        };
        for (uint32_t i = 0; i < 3 * count; i++)
        {
            size_t from = random() % count, to = random() % count, thread = random() % threads.size();
            if (from > to && random() % 4) std::swap(from, to); // mostly in order
            if (from == to) continue;
            LockThread& t = threads[thread];
            t.held[0].Set(AddressOf(&locks[from]), 2 * i + 2, nullptr, 1, false);
            t.count = 1;
            order.Remember(t, AddressOf(&locks[to]), 2 * i + 3);
            orders.push_back({from, to, thread});
            std::vector<Order> path{orders.back()};
            expected |= closes(path);
            CHECK((possible > 0) == expected);
            if (random() % 8) continue;
            // A GC, in which one of them may go.
            size_t gone = random() % (2 * count);
            std::vector<uintptr_t> before, after;
            for (size_t n = 0; n < count; n++) before.push_back(AddressOf(&locks[n])), after.push_back(n == gone ? 0 : AddressOf(&later[n]));
            order.Move(Moves(before, after));
            locks.swap(later);
            std::erase_if(orders, [&](const Order& o) { return o.from == gone || o.to == gone; });
        }
        with += expected;
    }
    CHECK(with > rounds / 10 && with < rounds * 9 / 10); // or the test shows little
}

// Thousands of async methods that each wait for the next one, looked at by a
// thread with as little room as some systems give.
void LongChain()
{
    Start();
    std::vector<Object> tasks(4000), semaphores(4000);
    for (size_t i = 0; i < tasks.size(); i++)
    {
        HookSemaphoreMade(&semaphores[i], 1);
        HookRun(&tasks[i]);
        HookSuspending();
        TakeAsync(&semaphores[i], &tasks[i]);
        HookSuspended(&tasks[i]);
        HookRunDone(&tasks[i]);
    }
    for (size_t i = 0; i + 1 < tasks.size(); i++) HookDepends(&tasks[i], &tasks[i + 1]);
#ifndef _WIN32
    pthread_attr_t small;
    pthread_attr_init(&small);
    pthread_attr_setstacksize(&small, 128 << 10);
    pthread_t thread;
    CHECK(pthread_create(&thread, &small, [](void*) -> void* { FindStuckThreads(); return nullptr; }, nullptr) == 0);
    pthread_join(thread, nullptr);
#endif
    FindStuckThreads();
    CHECK(stuck == 0);
}

// Code that is unloaded, after which the same addresses are another method's.
void RetiredStacks()
{
    Start();
    static const Site first{nullptr, 1}, second{nullptr, 2};
    static StackWalker walker;
    walker.Start();
    auto save = [&](const Site* site) { return walker.Save(__builtin_frame_address(0), site); };
    uint32_t was[2] = {save(&first), save(&second)};
    CHECK(was[0] && was[1] && was[0] != was[1]);
    for (int i = 0; i < 2; i++) CHECK(save(i ? &second : &first) == was[i]);
    size_t frames = StackFrames(was[0]).size();
    CHECK(frames > 0);
    RetireStacks([&](uint32_t, const Site* site, std::span<const uintptr_t>) { return site == &first; });
    CHECK(StackFrames(was[0]).size() == frames && StackSite(was[0]) == &first);
    walker.Start();
    CHECK(save(&first) != was[0]);
    CHECK(save(&second) == was[1]);
}

// One thread fills an object and hands it over under a lock. The next one
// publishes it with an ordinary write, which is a race, and ends. What is in the
// object was there before, also if other threads have the ended one's place now.
void ReferenceFromEndedThread()
{
    Start();
    static const Site value{0, 1, 0, 0, 8, true}, reads{0, 2, 0, 0, 8, false};
    static const Site publishes{0, 3, 0, 0, 8, true, false, true}, gets{0, 4, 0, 0, 8, false, false, true};
    auto many = [] { for (int i = 0; i < 200; i++) OnThread([] { HookStatics(), HookIgnoreEnter(), HookIgnoreLeave(); }); };
    many();
    Reference object = New(), gate = New(), variable = New();
    std::atomic<int> step{0};
    auto reach = [&](int n) { while (step < n) std::this_thread::yield(); };
    std::thread reader([&]
    {
        HookStatics(), HookIgnoreEnter(), HookIgnoreLeave();
        step = 1;
        reach(2);
        HookRead(&variable->fields[0], &gets);
        HookRead(&object->fields[0], &reads);
    });
    reach(1);
    std::thread maker([&] { HookWrite(&object->fields[0], &value); HookRelease(gate.get()); reach(2); });
    std::thread giver([&]
    {
        std::this_thread::sleep_for(std::chrono::milliseconds(100));
        HookAcquire(gate.get());
        HookWrite(&variable->fields[0], &publishes);
    });
    giver.join();
    many();
    step = 2;
    reader.join();
    maker.join();
    CHECK(races == 1);
}

void ManyThreads()
{
    Start();
    std::atomic<int> started{0};
    std::vector<std::thread> threads;
    Object object;
    for (int i = 0; i < 2100; i++)
        threads.emplace_back([&]
        {
            HookAcquireRelease(&object);
            started++;
            while (started < 2100) std::this_thread::sleep_for(std::chrono::milliseconds(1));
        });
    for (std::thread& t : threads) t.join();
}
}

int main(int count, char** arguments)
{
    return RunTest({{"search-during-gc", SearchDuringGC}, {"gc-inside-wait-async", GCInsideWaitAsync}, {"many-orders", ManyOrders},
                    {"reference-from-ended-thread", ReferenceFromEndedThread}, {"many-threads", ManyThreads}, {"new-lock-inside", NewLockInside},
                    {"random-orders", RandomOrders}, {"long-chain", LongChain}, {"retired-stacks", RetiredStacks}}, count, arguments);
}
