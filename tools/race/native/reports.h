// Turns what the hooks find into lines of JSON, which cli/Reports.cs reads, on a
// thread of its own: the runtime only answers questions about code to threads that
// aren't running any.
#pragma once
#include "json.h"
#include "mutex.h"
#include "symbols.h"

namespace race
{
class Reporter
{
public:
    struct Options
    {
        bool framework = false; // also what is only the framework's business
        bool verbose = false;
        bool deadlocks = true;
        std::string log; // a path, or empty for stderr
    };

    void Start(ComPtr<ICorProfilerInfo10> info, const Options& chosen);
    void Stop();

    // From inside a hook, so these only hand it over.
    void Queue(const Race& race);
    void Queue(LockCycle&& cycle);

    void ModuleLoaded(std::unique_ptr<ModuleInfo> module, const Totals& totals);
    // Returns when nothing will ask the runtime about its code any more.
    void ModuleUnloads(ModuleID id);

private:
    using Key = std::tuple<const ModuleInfo*, uint32_t, uint32_t>; // a place in the IL

    Options options;
    FILE* log = nullptr;
    std::thread thread;

    Mutex queueLock;
    std::condition_variable_any ready;
    std::vector<Race> races GUARDED_BY(queueLock);
    std::vector<LockCycle> cycles GUARDED_BY(queueLock);
    std::vector<std::unique_ptr<ModuleInfo>> modules GUARDED_BY(queueLock); // that are new
    bool stopping GUARDED_BY(queueLock) = false;

    Mutex writeLock; // taken before queueLock
    Symbols symbols GUARDED_BY(writeLock);
    std::set<std::pair<Key, Key>> reported GUARDED_BY(writeLock);
    size_t hidden GUARDED_BY(writeLock) = 0;
    uint32_t limitsReported GUARDED_BY(writeLock) = 0;

    void Run();
    bool WriteQueued() REQUIRES(writeLock); // false after the last time
    void Write(const Race& race) REQUIRES(writeLock);
    void Write(const LockCycle& cycle) REQUIRES(writeLock);
    void WriteLimits() REQUIRES(writeLock);
    void Write(const Json& line);
    void WriteMissed(const std::string& what);
    void WriteTotals() REQUIRES(writeLock);
    Json Describe(const LockSite* site) REQUIRES(writeLock);
    Json Describe(const LockStep& step, bool& users) REQUIRES(writeLock);
    Json Describe(const Access& access, std::span<const Frame> frames) REQUIRES(writeLock);
};
}
