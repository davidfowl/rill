#include "symbols.h"
#include "stacks.h"

namespace race
{
namespace
{
uint32_t OriginalOffset(const ModuleInfo& module, uint32_t method, uint32_t offset)
{
    auto map = module.offsets.find(method);
    if (map == module.offsets.end()) return offset;
    uint32_t found = 0;
    for (auto& [now, was] : map->second)
        if (now <= offset) found = was;
    return found;
}
}

FunctionID Symbols::FunctionAt(uintptr_t pc, ReJITID& rejit) const
{
    FunctionID function = 0;
    return SUCCEEDED(profiler->GetFunctionFromIP3(reinterpret_cast<LPCBYTE>(pc), &function, &rejit)) ? function : 0;
}

ModuleID Symbols::ModuleOf(FunctionID function, mdToken& token) const
{
    ModuleID module = 0;
    return SUCCEEDED(profiler->GetFunctionInfo(function, nullptr, &module, &token)) ? module : 0;
}

// Where in the IL that runs, so in the rewritten method.
std::optional<uint32_t> Symbols::OffsetAt(uintptr_t pc, FunctionID function, ReJITID rejit) const
{
    std::array<UINT_PTR, 16> starts;
    ULONG32 count = 0;
    if (FAILED(profiler->GetNativeCodeStartAddresses(function, rejit, starts.size(), &count, starts.data()))) return {};
    for (UINT_PTR start : std::span(starts).first(std::min<size_t>(count, starts.size())))
    {
        std::array<COR_PRF_CODE_INFO, 4> code;
        ULONG32 parts = 0;
        if (FAILED(profiler->GetCodeInfo4(start, code.size(), &parts, code.data()))) continue;
        uint32_t native = 0;
        bool inside = false;
        for (const COR_PRF_CODE_INFO& part : std::span(code).first(std::min<size_t>(parts, code.size())))
        {
            inside = pc >= part.startAddress && pc - part.startAddress < part.size;
            native += static_cast<uint32_t>(inside ? pc - part.startAddress : part.size);
            if (inside) break;
        }
        if (!inside) continue;
        ULONG32 entries = 0;
        profiler->GetILToNativeMapping3(start, 0, &entries, nullptr);
        std::vector<COR_DEBUG_IL_TO_NATIVE_MAP> map(entries);
        if (map.empty() || FAILED(profiler->GetILToNativeMapping3(start, entries, &entries, map.data()))) return {};
        map.resize(std::min<size_t>(entries, map.size()));
        std::optional<uint32_t> found;
        uint32_t best = 0;
        for (const COR_DEBUG_IL_TO_NATIVE_MAP& m : map)
            if (static_cast<int32_t>(m.ilOffset) >= 0 && m.nativeStartOffset <= native && m.nativeStartOffset >= best)
                best = m.nativeStartOffset, found = m.ilOffset;
        return found;
    }
    return {};
}

std::optional<Frame> Symbols::Resolve(uintptr_t pc) const
{
    pc--; // from the return address into the call
    ReJITID rejit = 0;
    mdToken token = 0;
    FunctionID function = FunctionAt(pc, rejit);
    if (!function) return {};
    auto module = modules.find(ModuleOf(function, token));
    if (module == modules.end()) return {};
    const ModuleInfo& info = *module->second;
    Frame frame{&info, token, 0, MethodName(info.import.Get(), token)};
    if (auto offset = OffsetAt(pc, function, rejit)) frame.offset = OriginalOffset(info, token, *offset);
    return frame;
}

std::vector<Frame> Symbols::Frames(uint32_t stack) const
{
    if (auto known = retiredStacks.find(stack); known != retiredStacks.end()) return known->second;
    std::vector<Frame> frames;
    const Site* site = StackSite(stack);
    if (site)
    {
        // It's a method of a module that is gone, in which nothing else runs any more.
        if (!site->module->import) return frames;
        frames.push_back({site->module, site->method, site->offset, MethodName(site->module->import.Get(), site->method)});
    }
    bool innermost = true;
    for (uintptr_t pc : StackFrames(stack))
    {
        std::optional<Frame> frame = Resolve(pc);
        bool atAccess = std::exchange(innermost, false) && site; // the method with that, or one it's inlined in
        if (!frame) continue;
        if (atAccess && frame->module == site->module && frame->method == site->method) continue;
        frames.push_back(std::move(*frame));
    }
    return frames;
}

std::string Symbols::FindMember(const Site& site) const
{
    return site.member && site.module->import ? MemberName(site.module->import.Get(), site.member) : "";
}

std::string Symbols::Member(const Site& site) const
{
    auto known = retiredMembers.find(&site);
    return known != retiredMembers.end() ? known->second : FindMember(site);
}

std::string Symbols::FindName(const LockSite& site) const
{
    IMetaDataImport2* import = site.module->import.Get();
    if (!import) return "";
    switch (site.kind)
    {
    case LockSite::Kind::Parameter: return ParameterName(import, site.method, site.token);
    case LockSite::Kind::Field: case LockSite::Kind::Result:
        return TypeFromToken(site.token) == mdtMethodDef ? MethodName(import, site.token) : MemberName(import, site.token);
    case LockSite::Kind::Type: return TypeName(import, site.token);
    default: return "";
    }
}

std::string Symbols::Name(const LockSite& site) const
{
    auto known = retiredNames.find(&site);
    return known != retiredNames.end() ? known->second : FindName(site);
}

std::string Symbols::NameOfType(ClassID type) const
{
    if (!type) return "";
    CorElementType element;
    ClassID of;
    ULONG rank;
    if (profiler->IsArrayClass(type, &element, &of, &rank) == S_OK) return "array";
    ModuleID id;
    mdTypeDef token;
    ULONG32 arguments;
    if (FAILED(profiler->GetClassIDInfo2(type, &id, &token, nullptr, 0, &arguments, nullptr))) return "";
    auto module = modules.find(id);
    return module == modules.end() ? "" : TypeName(module->second->import.Get(), token);
}

void Symbols::Add(std::unique_ptr<ModuleInfo> module)
{
    ModuleID id = module->id;
    modules[id] = std::move(module);
}

void Symbols::Retire(ModuleID id)
{
    auto entry = modules.find(id);
    if (entry == modules.end()) return;
    ModuleInfo* module = entry->second.get();
    std::unordered_map<uintptr_t, bool> mine; // by return address
    auto isMine = [&](uintptr_t pc)
    {
        auto [known, added] = mine.try_emplace(pc);
        ReJITID rejit;
        mdToken token;
        if (added)
            if (FunctionID function = FunctionAt(pc - 1, rejit)) known->second = ModuleOf(function, token) == id;
        return known->second;
    };
    RetireStacks([&](uint32_t stack, const Site* site, std::span<const uintptr_t> frames)
    {
        bool its = site && site->module == module;
        if (!its && std::ranges::none_of(frames, isMine)) return false;
        if (its) retiredMembers.try_emplace(site, FindMember(*site));
        retiredStacks.try_emplace(stack, Frames(stack));
        return true;
    });
    for (const LockSite& site : module->lockSites) retiredNames.emplace(&site, FindName(site));
    module->offsets.clear();
    module->import.Reset();
    module->emit.Reset();
    unloaded.push_back(std::move(entry->second));
    modules.erase(entry);
}
}
