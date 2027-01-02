// Rewrites the methods of a module, as it loads, to call the detector.
#pragma once
#include "com.h"
#include "detector.h"
#include "il.h"
#include "locks.h"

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
    size_t modules = 0, methods = 0, sites = 0, atomics = 0, skipped = 0, failed = 0;
    std::vector<std::string> unknown; // what this version of .NET should have, but doesn't
    int untested = 0;                 // the version, if it isn't one of those in tests/versions.sh
};

// Where the instructions of a rewritten method came from, sorted by new offset.
using OffsetMap = std::vector<std::pair<uint32_t, uint32_t>>;

struct ModuleInfo
{
    ModuleID id = 0;
    std::string path, name;
    ComPtr<IMetaDataImport2> import; // null once it's unloaded
    ComPtr<IMetaDataEmit> emit;
    bool framework = false;
    std::unordered_map<uint32_t, OffsetMap> offsets; // of every rewritten method
    // Their addresses are in the code, so they stay where they are.
    std::deque<Site> sites;
    std::deque<LockSite> lockSites;
    std::map<uint32_t, char> typeLocks; // that static synchronized methods take
};

std::string Narrow(const WCHAR* text);
std::string TypeName(IMetaDataImport2* import, mdToken type);
std::string MethodName(IMetaDataImport2* import, mdToken method);
std::string ParameterName(IMetaDataImport2* import, mdToken method, uint32_t number); // from 1
std::string MemberName(IMetaDataImport2* import, mdToken member);

// Null when the module can't be read.
std::unique_ptr<ModuleInfo> InstrumentModule(ICorProfilerInfo10* profiler, ModuleID module, const Settings& settings, Totals& totals);
}
