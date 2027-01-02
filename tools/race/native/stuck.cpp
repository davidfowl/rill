// Looks for threads and async methods that wait for each other right now.
//
// It keeps its own stacks of what is left to do: a program can have thousands of
// tasks that wait for one another, and some systems give threads little room.
#include "lock_state.h"

#include <algorithm>
#include <optional>

namespace race
{
namespace
{
using Kind = LockStep::Kind;

// Someone that keeps another one waiting: a thread, or an async method that no
// thread runs right now.
struct Blocker
{
    LockThread* thread = nullptr;
    uintptr_t task = 0;
    Kind kind = Kind::Lock;          // what it has: a lock, or the task that it runs, or itself
    uintptr_t lock = 0;
    bool indirect = false;
    Kind asked = Kind::Lock;         // what the other one waits for
    const Waiter* through = nullptr; // and this is the task that waits for the lock in its place

    bool operator==(const Blocker& b) const { return thread == b.thread && task == b.task; }
    uintptr_t Id() const { return task ? task : AddressOf(thread); }
};

// Who has a lock, unless that can't be told.
std::optional<Blocker> HolderOf(uintptr_t lock, const LockThread* asker, Kind asked, const Waiter* through) REQUIRES(lockGraph)
{
    const Semaphore* s = semaphores.Find(lock);
    Blocker b{.lock = lock, .asked = asked, .through = through};
    if (s && (s->shared || s->unknown || s->ended)) return {};
    if (s && s->claim) b.thread = s->claim;
    else if (s && s->holder)
    {
        b.thread = RunnerOf(s->holder);
        if (!b.thread) b.task = s->holder;
    }
    else
    {
        bool itself = s && !s->mutex; // can be what it waits for
        for (LockThread* t : lockThreads)
            if (!b.thread && (t != asker || itself) && t->Has(lock) && !t->IsAway(lock)) b.thread = t;
        if (!b.thread) return {};
    }
    return b;
}

// Who has to do something before a task can end. Every one of its needs has to end
// first, so any of them that never does is enough. That isn't so for WhenAny, which
// is why it isn't in there.
void FindRunners(uintptr_t of, Kind kind, Addresses& seen, std::vector<Blocker>& found) REQUIRES(lockGraph)
{
    std::vector<uintptr_t> left{of};
    while (!left.empty())
    {
        uintptr_t task = left.back();
        left.pop_back();
        if (seen.size() > 1000) return;
        if (!seen.insert(task).second) continue;
        bool runs = false;
        for (LockThread* t : lockThreads)
            if (t->Runs(task)) found.push_back({.thread = t, .kind = kind, .indirect = task != of, .asked = kind}), runs = true;
        if (runs) continue;
        if (const Waiter* w = semaphores.FindWaiter(task))
        {
            if (auto b = HolderOf(w->semaphore, nullptr, kind, w)) found.push_back(*b);
            continue;
        }
        std::vector<uintptr_t> needs = taskNeeds.Of(task);
        left.insert(left.end(), needs.rbegin(), needs.rend());
    }
}

std::vector<Blocker> FindBlockers(const Blocker& b) REQUIRES(lockGraph)
{
    std::vector<Blocker> found;
    Addresses seen;
    if (b.task)
    {
        for (uintptr_t on : taskNeeds.Of(b.task))
        {
            const Waiter* w = semaphores.FindWaiter(on);
            if (!w) FindRunners(on, Kind::Task, seen, found);
            else if (auto holder = HolderOf(w->semaphore, nullptr, Kind::Lock, w)) found.push_back(*holder);
        }
        return found;
    }
    const LockThread* t = b.thread;
    if (uintptr_t lock = t->waiting)
        if (auto holder = HolderOf(lock, t, Kind::Lock, nullptr)) return {*holder};
    for (int i = 0; i < t->waitCount; i++) FindRunners(t->waits[i], t->joining ? Kind::Thread : Kind::Task, seen, found);
    return found;
}

std::unordered_set<uint64_t> suspects GUARDED_BY(lockGraph), reported GUARDED_BY(lockGraph);

struct Search
{
    std::unordered_set<uint64_t> now;
    Addresses done;

    // Follows who blocks whom from here, each way once.
    void From(const Blocker& start) REQUIRES(lockGraph)
    {
        struct Level
        {
            std::vector<Blocker> blockers;
            size_t next = 0;
        };
        std::vector<Blocker> path; // each blocks the one before
        std::vector<Level> levels{{{start}}};
        while (!levels.empty())
        {
            Level& level = levels.back();
            if (level.next == level.blockers.size())
            {
                levels.pop_back();
                if (path.empty()) return;
                done.insert(path.back().Id());
                path.pop_back();
                continue;
            }
            Blocker b = level.blockers[level.next++];
            if (done.count(b.Id())) continue;
            if (auto from = std::ranges::find(path, b); from != path.end())
            {
                std::vector<Blocker> circle(from, path.end());
                circle[0] = b;
                Found(circle);
                continue;
            }
            path.push_back(b);
            levels.push_back({FindBlockers(b)});
        }
    }

    void Found(std::span<const Blocker> circle) REQUIRES(lockGraph)
    {
        // The threads were read one after the other while they ran, so this may
        // be a mix of moments. If all of them still wait in the same turn at
        // the next look, none has moved in between, and none ever will.
        bool same = true;
        uint64_t key = 2;
        for (const Blocker& c : circle)
        {
            uint64_t seen = c.thread ? Mix(Mix(2, c.thread->serial), c.thread->turn) : 5;
            if (const Semaphore* s = semaphores.Find(c.lock)) seen = Mix(seen, s->epoch);
            if (c.through) seen = Mix(seen, c.through->serial);
            now.insert(seen);
            same &= suspects.count(seen) != 0;
            key += seen;
        }
        // To wait for itself it has to be the only one that could release it.
        const Blocker& first = circle[0];
        const Semaphore* own = circle.size() == 1 && first.asked == Kind::Lock ? semaphores.Find(first.lock) : nullptr;
        if (own && !own->mutex && !own->returned) return;
        if (!same || !reported.insert(key).second) return;
        LockCycle cycle{.stuck = true};
        for (size_t i = 0; i < circle.size(); i++) cycle.steps.push_back(Describe(circle[i], circle[(i + 1) % circle.size()]));
        reportCycle(std::move(cycle));
    }

    static LockStep Describe(const Blocker& b, const Blocker& next) REQUIRES(lockGraph)
    {
        LockStep step;
        const Semaphore* s = semaphores.Find(b.lock);
        // What it holds. Not read from the lock, which this thread can't keep in place.
        if (s && (s->claim || s->holder)) step.holds = s->stack, step.holdsSite = s->site, step.type = s->type;
        const LockThread* t = b.thread;
        for (int i = 0; t && b.lock && !step.holds && i < t->count; i++)
            if (const Held& h = t->held[i]; h.lock == b.lock) step.holds = h.stack, step.holdsSite = h.site, step.type = h.type;
        if (t)
        {
            step.thread = t->id;
            step.asks = t->pendingStack, step.asksSite = t->pendingSite;
            step.back = t->waiting && t->IsAway(t->waiting);
        }
        else if (next.asked == Kind::Lock && next.through) step.asks = next.through->stack, step.asksSite = next.through->site;
        if (next.asked != Kind::Lock && next.through) step.wanted = next.through->stack, step.wantedSite = next.through->site;
        step.holdsKind = b.kind;
        step.asksKind = next.asked;
        step.indirect = b.indirect;
        step.semaphore = semaphores.CountsOnly(b.lock);
        return step;
    }
};
}

LockThread* RunnerOf(uintptr_t task)
{
    auto t = std::ranges::find_if(lockThreads, [&](const LockThread* l) { return l->Runs(task); });
    return t == lockThreads.end() ? nullptr : *t;
}

bool RunsFor(const LockThread* t, uintptr_t task)
{
    Addresses seen;
    std::vector<Blocker> found;
    FindRunners(task, Kind::Task, seen, found);
    return std::ranges::any_of(found, [&](const Blocker& b) { return b.thread == t; });
}

void FindStuckThreads()
{
    Hold hold(lockGraph);
    Search search;
    for (LockThread* t : lockThreads) search.From({.thread = t});
    for (auto& [task, semaphore] : semaphores.Holders())
        if (!RunnerOf(task)) search.From({.task = task, .lock = semaphore});
    suspects.swap(search.now);
}
}
