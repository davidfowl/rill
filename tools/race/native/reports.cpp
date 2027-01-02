#include "reports.h"
#include "platform.h"

namespace race
{
namespace
{
bool StartsWithAny(std::string_view name, std::initializer_list<std::string_view> prefixes)
{
    return std::ranges::any_of(prefixes, [&](std::string_view p) { return name.starts_with(p); });
}

// Memory that the framework reads and writes on behalf of its caller.
bool ForCaller(const Frame& f)
{
    return f.module->framework &&
           StartsWithAny(f.name, {"System.Buffer.", "System.SpanHelpers.", "System.Span`1.", "System.ReadOnlySpan`1.", "System.Memory`1.",
                                  "System.ReadOnlyMemory`1.", "System.MemoryExtensions.", "System.Array.", "System.Collections.",
                                  "System.Text.StringBuilder", "System.Runtime.InteropServices.Marshal.", "System.Linq.",
                                  "System.Runtime.CompilerServices.Unsafe."});
}

// The methods of the lock itself say nothing.
bool IsLockMethod(const Frame& f)
{
    return StartsWithAny(f.name, {"System.Threading.Monitor.", "System.Threading.Lock", "System.Threading.ReaderWriterLockSlim.",
                                  "System.Threading.Semaphore", "System.Threading.WaitHandle."});
}
bool IsWaitMethod(const Frame& f)
{
    return StartsWithAny(f.name, {"System.Threading.Tasks.Task", "System.Threading.Thread.", "System.Runtime.CompilerServices."});
}

const Frame* FirstOfUser(std::span<const Frame> frames)
{
    auto first = std::ranges::find_if_not(frames, ForCaller);
    return first != frames.end() && !first->module->framework ? &*first : nullptr;
}

Json Describe(std::span<const Frame> frames)
{
    Json list = Json::List();
    for (const Frame& f : frames)
        list.Add(Json().Add("module", f.module->path).Add("token", f.method).Add("offset", f.offset).Add("name", f.name).Add("framework", f.module->framework));
    return list;
}

const char* NameOf(LockStep::Kind kind) { return kind == LockStep::Kind::Lock ? "" : kind == LockStep::Kind::Task ? "task" : "thread"; }
std::string_view NameOf(const std::array<char, 16>& thread) { return {thread.begin(), std::ranges::find(thread, 0)}; }
}

void Reporter::Start(ComPtr<ICorProfilerInfo10> info, const Options& chosen)
{
    options = chosen;
    // Child processes inherit the setting, so each has its own file.
    if (!options.log.empty()) log = CreateLog(options.log + "." + std::to_string(CurrentProcessId()));
    if (!log) log = stderr;
    {
        Hold hold(writeLock);
        symbols.Start(std::move(info));
    }
    thread = std::thread([this] { Run(); });
}

void Reporter::Stop()
{
    {
        Hold hold(queueLock);
        stopping = true;
    }
    ready.notify_one();
    if (thread.joinable()) thread.join();
    Hold hold(writeLock);
    if (options.verbose) WriteTotals();
    fflush(log);
}

void Reporter::Queue(const Race& race)
{
    // The same race comes again and again.
    static std::array<std::atomic<uint64_t>, 4096> seen;
    auto place = [](const Access& a)
    {
        auto frames = StackFrames(a.stack);
        return reinterpret_cast<uintptr_t>(StackSite(a.stack)) ^ (frames.size() > 1 ? frames[1] * 31 : 0);
    };
    uint64_t a = place(race.current), b = place(race.previous);
    uint64_t key = (a + b) * 0x9E3779B97F4A7C15ull ^ (a ^ b);
    if (seen[key >> 52].exchange(key) == key) return;
    Hold hold(queueLock);
    if (stopping) return;
    if (races.size() > 10000) return Hit(kReportsWaiting);
    races.push_back(race);
    for (Access* access : {&races.back().current, &races.back().previous}) NameOfThread(access->thread, access->threadName);
    ready.notify_one();
}

void Reporter::Queue(LockCycle&& cycle)
{
    for (LockStep& step : cycle.steps) NameOfThread(step.thread, step.threadName);
    Hold hold(queueLock);
    if (stopping) return;
    if (cycles.size() > 1000) return Hit(kReportsWaiting);
    cycles.push_back(std::move(cycle));
    ready.notify_one();
}

void Reporter::ModuleLoaded(std::unique_ptr<ModuleInfo> module, const Totals& totals)
{
    if (!totals.unknown.empty())
    {
        std::string names;
        for (const std::string& n : totals.unknown) names += (names.empty() ? "" : ", ") + n;
        WriteMissed("this version of .NET isn't known, and reports may be wrong. It has no " + names);
    }
    if (totals.untested) WriteMissed(".NET " + std::to_string(totals.untested) + " isn't tested, and reports may be wrong");
    if (!module->framework && totals.failed)
        WriteMissed(std::to_string(totals.failed) + " methods of " + module->name + " couldn't be read, and aren't checked");
    if (totals.damaged) WriteMissed(module->name + " is damaged, and isn't checked");
    if (options.verbose)
        fprintf(log, "#%s%s: %zu methods, %zu accesses, %zu atomics, %zu skipped, %zu failed\n", module->name.c_str(),
                module->framework ? " (framework)" : "", totals.methods, totals.sites, totals.atomics, totals.skipped, totals.failed);
    Hold hold(queueLock);
    modules.push_back(std::move(module));
}

void Reporter::ModuleUnloads(ModuleID id)
{
    Hold hold(writeLock);
    WriteQueued(); // while what it's about can still be asked
    symbols.Retire(id);
}

void Reporter::Run()
{
    constexpr auto kLookAgain = std::chrono::milliseconds(500);
    auto looked = std::chrono::steady_clock::now();
    for (bool last = false; !last;)
    {
        {
            Hold hold(queueLock);
            ready.wait_for(queueLock, kLookAgain, [&]() REQUIRES(queueLock) { return stopping || !races.empty() || !cycles.empty(); });
        }
        {
            Hold hold(writeLock);
            last = !WriteQueued();
        }
        auto time = std::chrono::steady_clock::now();
        if (last || !options.deadlocks || time - looked < kLookAgain * 4 / 5) continue;
        looked = time;
        FindStuckThreads();
    }
}

bool Reporter::WriteQueued()
{
    std::vector<Race> someRaces;
    std::vector<LockCycle> someCycles;
    std::vector<std::unique_ptr<ModuleInfo>> newModules;
    bool last;
    {
        Hold hold(queueLock);
        someRaces.swap(races);
        someCycles.swap(cycles);
        newModules.swap(modules);
        last = stopping;
    }
    for (auto& module : newModules) symbols.Add(std::move(module));
    for (const Race& race : someRaces) Write(race);
    for (const LockCycle& cycle : someCycles) Write(cycle);
    WriteLimits();
    fflush(log);
    return !last;
}

void Reporter::Write(const Json& line)
{
    std::string text = line.Text() + "\n";
    fwrite(text.data(), 1, text.size(), log);
}

void Reporter::Write(const Race& race)
{
    std::vector<Frame> now = symbols.Frames(race.current.stack), before = symbols.Frames(race.previous.stack);
    const Frame *a = FirstOfUser(now), *b = FirstOfUser(before);
    if (!a || !b)
    {
        hidden++;
        if (!options.framework || now.empty() || before.empty()) return;
        a = &now[0], b = &before[0];
    }
    auto key = [](const Frame& f) { return Key(f.module, f.method, f.offset); };
    if (!reported.insert(std::minmax({key(*a), key(*b)})).second) return;
    char address[32];
    snprintf(address, sizeof(address), "0x%llx", static_cast<unsigned long long>(race.address));
    Write(Json().Add("address", address).Add("pid", CurrentProcessId()).Add("current", Describe(race.current, now)).Add("previous", Describe(race.previous, before)));
}

Json Reporter::Describe(const Access& access, std::span<const Frame> frames)
{
    const Site& site = *StackSite(access.stack);
    Json to;
    to.Add("write", access.write);
    if (site.atomic) to.Add("atomic", true);
    return std::move(to.Add("thread", access.thread).Add("threadName", NameOf(access.threadName)).Add("member", symbols.Member(site)).Add("frames", race::Describe(frames)));
}

Json Reporter::Describe(const LockSite* site)
{
    if (!site) return Json::Null();
    static constexpr auto kinds = std::to_array<const char*>({"", "this", "parameter", "local", "field", "type", "method"});
    return std::move(Json().Add("kind", kinds[static_cast<size_t>(site->kind)]).Add("name", symbols.Name(*site)).Add("element", site->element)
        .Add("module", site->module->path).Add("method", site->method).Add("offset", site->offset)
        .Add("local", site->kind == LockSite::Kind::Local ? static_cast<int>(site->token) : -1));
}

Json Reporter::Describe(const LockStep& step, bool& users)
{
    Json to;
    to.Add("thread", step.thread).Add("threadName", NameOf(step.threadName));
    auto stack = [&](const char* name, uint32_t number, bool waits) REQUIRES(writeLock)
    {
        std::vector<Frame> frames = symbols.Frames(number);
        auto first = std::ranges::find_if_not(frames, [&](const Frame& f) { return IsLockMethod(f) || (waits && IsWaitMethod(f)); });
        frames.erase(frames.begin(), first);
        users |= !frames.empty() && !frames[0].module->framework;
        to.Add(name, race::Describe(frames));
    };
    bool waits = step.asksKind != LockStep::Kind::Lock;
    stack("holds", step.holds, false);
    stack("asks", step.asks, waits);
    stack("wanted", step.wanted, waits);
    return std::move(to.Add("back", step.back).Add("type", symbols.NameOfType(step.type)).Add("runs", NameOf(step.holdsKind)).Add("awaits", NameOf(step.asksKind))
        .Add("indirect", step.indirect).Add("semaphore", step.semaphore)
        .Add("holdsLock", Describe(step.holdsSite)).Add("asksLock", Describe(step.asksSite)).Add("wantedLock", Describe(step.wantedSite)));
}

// A lock that the framework takes for itself isn't the program's business,
// unless one of its own is in the same cycle.
void Reporter::Write(const LockCycle& cycle)
{
    bool users = false;
    Json steps = Json::List();
    for (const LockStep& step : cycle.steps) steps.Add(Describe(step, users));
    if (!users && !options.framework) hidden++;
    else Write(Json().Add("stuck", cycle.stuck).Add("pid", CurrentProcessId()).Add("steps", steps));
}

// Silence after one of these doesn't mean that all is well.
void Reporter::WriteLimits()
{
    uint32_t now = LimitsHit(), added = now & ~limitsReported;
    limitsReported = now;
    if (added & kStacksFull) WriteMissed("there were too many different stacks to keep, so some accesses aren't checked");
    if (added & kLocksHeld) WriteMissed("a thread held more than 32 locks, and deadlocks with the rest aren't seen");
    if (added & kLockOrders) WriteMissed("there were more than 262,144 orders of locks, and later ones aren't checked for deadlocks");
    if (added & kLockCycles) WriteMissed("there were so many orders of locks that not every way around them was checked for deadlocks");
    if (added & kReportsWaiting) WriteMissed("there were too many reports at once");
    if (added & kThreads) WriteMissed("more than 2,048 threads ran at once, and races aren't checked from there on");
}

void Reporter::WriteMissed(const std::string& what) { Write(Json().Add("missed", what)); }

void Reporter::WriteTotals()
{
    for (uint32_t stack : StillHeld())
    {
        std::string where;
        for (const Frame& f : symbols.Frames(stack)) where += (where.empty() ? "" : " < ") + f.name;
        fprintf(log, "#still held: %s\n", where.c_str());
    }
    Counters c = GetCounters();
    fprintf(log, "#%zu races, %zu hidden in the framework, %llu GCs, %llu words evicted, %llu stacks (%llu lost)\n", reported.size(), hidden,
            static_cast<unsigned long long>(c.barriers), static_cast<unsigned long long>(c.evictions),
            static_cast<unsigned long long>(c.stacks), static_cast<unsigned long long>(c.stacksLost));
}
}
