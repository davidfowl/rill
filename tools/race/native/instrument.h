// Rewrites the methods of a module, as it loads, to call the detector.
#pragma once
#include "detector.h"
#include "edges.h"
#include "locks.h"
#include "metadata.h"

namespace race
{
struct Settings
{
    std::vector<std::string> include, exclude; // assembly names, `*` at the end allowed
    bool sockets = true;
    bool locks = true;
};

struct Totals
{
    size_t methods = 0, sites = 0, atomics = 0, skipped = 0, failed = 0;
    bool damaged = false;             // so nothing in the module is rewritten
    std::vector<std::string> unknown; // what this version of .NET should have, but doesn't
    int untested = 0;                 // the version, if it isn't one of those in tests/versions.sh
};

// Where the instructions of a rewritten method came from, sorted by new offset.
using OffsetMap = std::vector<std::pair<uint32_t, uint32_t>>;

struct ModuleInfo
{
    ModuleID id = 0;
    std::string path, name;
    Metadata metadata; // closed once it's unloaded
    bool framework = false;
    std::unordered_map<uint32_t, OffsetMap> offsets; // of every rewritten method
    // Their addresses are in the code, so they stay where they are.
    std::deque<Site> sites;
    std::deque<LockSite> lockSites;
    std::map<uint32_t, char> typeLocks; // that static synchronized methods take
};

class Instrumenter
{
    ICorProfilerInfo10* profiler;
    Settings settings;
    Runtime runtime; // doesn't change after the core library, which is first and alone

    void LookAtRuntime(const Metadata& core, Totals& totals);
    bool IsFramework(const ModuleInfo& module, const std::string& folder) const;

public:
    // The profiler lives as long as the process.
    Instrumenter(ICorProfilerInfo10* p, Settings s) : profiler(p), settings(std::move(s)) {}

    // Null when the module can't be read.
    std::unique_ptr<ModuleInfo> Module(ModuleID module, Totals& totals);
};
}
