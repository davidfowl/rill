// Rewrites the methods of a module, as it loads, to call the detector.
#pragma once
#include "detector.h"
#include "il.h"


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
    ModuleID id;
    std::string path, name;
    IMetaDataImport2* import = nullptr;
    IMetaDataEmit* emit = nullptr;
    bool framework = false;
    std::unordered_map<uint32_t, OffsetMap> offsets; // of every rewritten method
};

std::string Narrow(const WCHAR* text);
std::string TypeName(IMetaDataImport2* import, mdToken type);
std::string MethodName(IMetaDataImport2* import, mdToken method);
std::string ParameterName(IMetaDataImport2* import, mdToken method, uint32_t number); // from 1
std::string MemberName(IMetaDataImport2* import, mdToken member);

// Null when the module can't be read. `info` lives as long as the process.
ModuleInfo* InstrumentModule(ICorProfilerInfo10* profiler, ModuleID module, const Settings& settings, Totals& totals);
}
