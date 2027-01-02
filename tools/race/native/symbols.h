// Turns addresses into methods and places in them, as the reports need. Only for
// a thread that isn't running managed code, and only one at a time.
#pragma once
#include "com.h"
#include "instrument.h"
#include "locks.h"

namespace race
{
struct Frame
{
    const ModuleInfo* module = nullptr;
    uint32_t method = 0, offset = 0; // in the original IL
    std::string name;
};

class Symbols
{
    ComPtr<ICorProfilerInfo10> profiler;
    std::unordered_map<ModuleID, std::unique_ptr<ModuleInfo>> modules;

    // What is known of code that is gone: everything that a report can still need.
    // Sites point to their module, so those stay, without their metadata.
    std::vector<std::unique_ptr<ModuleInfo>> unloaded;
    std::unordered_map<uint32_t, std::vector<Frame>> retiredStacks;
    std::unordered_map<const Site*, std::string> retiredMembers;
    std::unordered_map<const LockSite*, std::string> retiredNames;

    FunctionID FunctionAt(uintptr_t pc, ReJITID& rejit) const;
    ModuleID ModuleOf(FunctionID function, mdToken& token) const;
    std::optional<uint32_t> OffsetAt(uintptr_t pc, FunctionID function, ReJITID rejit) const;
    std::optional<Frame> Resolve(uintptr_t pc) const;
    std::string FindMember(const Site& site) const;
    std::string FindName(const LockSite& site) const;

public:
    void Start(ComPtr<ICorProfilerInfo10> info) { profiler = std::move(info); }

    void Add(std::unique_ptr<ModuleInfo> module);
    // The module is about to be unloaded, and its code can't be asked about after this.
    void Retire(ModuleID id);

    // Innermost first. For an access, the first is where that is.
    std::vector<Frame> Frames(uint32_t stack) const;
    std::string Member(const Site& site) const; // the field, if there is one
    std::string Name(const LockSite& site) const;
    std::string NameOfType(ClassID type) const;
};
}
