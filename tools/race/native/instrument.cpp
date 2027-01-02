#include "instrument.h"
#include "rewriter.h"

namespace race
{
namespace
{
constexpr std::string_view kCore = "System.Private.CoreLib";
constexpr int kOldest = 8, kNewest = 11;    // versions of .NET that are tested
constexpr DWORD kRuntimeAsync = 0x2000;     // miAsync, which isn't in the headers

bool IsCollection(std::string_view type)
{
    if (type.find("Comparer") != type.npos || type.starts_with("System.Collections.Concurrent.") ||
        type.starts_with("System.Collections.Immutable.") || type.starts_with("System.Collections.Frozen.")) return false;
    return type.starts_with("System.Collections.") || type == "System.Text.StringBuilder";
}

bool Matches(const std::vector<std::string>& patterns, std::string_view name)
{
    return std::ranges::any_of(patterns, [&](std::string_view p)
    { return !p.empty() && (p.ends_with('*') ? name.starts_with(p.substr(0, p.size() - 1)) : name == p); });
}

// Most of the framework has nothing for the detector, and this is a much quicker
// way to know than to take a method apart.
bool HasAtomics(ByteSpan body, Members& members)
{
    std::optional<CodeSpan> il = CodeOf(body);
    if (!il) return true;
    for (Reader from(il->code); !from.AtEnd();)
    {
        uint16_t op = ReadOp(from);
        if (op == kOpCount || op == CEE_VOLATILE || op == CEE_CALLI) return true;
        Operand kind = Info(op).operand;
        if (op == CEE_CALL || op == CEE_CALLVIRT)
        {
            const Callee& c = members.GetCallee(from.Read<uint32_t>());
            if (c.edge || c.io || c.atomic != Atomic::No) return true;
        }
        else if (kind == Operand::Switch) from.Take(size_t(from.Read<uint32_t>()) * 4);
        else from.Take(OperandSize(kind));
        if (!from.Good()) return true;
    }
    return false;
}

class ModuleRewriter
{
    ModuleContext context;
    ModuleInfo& module = context.module;
    const Runtime& runtime = context.runtime;
    Totals& totals = context.totals;

    const Edge* EdgeOf(std::string_view type, const MethodInfo& info, const MethodSig& sig) const
    {
        if (!module.framework) return nullptr;
        for (const Edge& e : Edges())
            if (info.name == e.method && type == e.type && e.Applies(runtime.version) && !e.callers && e.Describes(sig)) return &e;
        return nullptr;
    }

    Aspects AspectsOf(const std::string& type, const MethodInfo& info, const MethodSig& sig) const
    {
        Aspects a;
        a.memory = !module.framework || IsCollection(type);
        // It allows any number of readers next to one writer.
        if (type == "System.Collections.Hashtable" && (info.name == "get_Item" || info.name == "Contains" || info.name == "ContainsKey" || info.name == "KeyEquals"))
            a.memory = false;
        a.statics = !module.framework;
        a.atomics = !module.framework || !IsOpaque(type);
        a.edge = EdgeOf(type, info, sig);
        a.synchronized = runtime.version < 10 && IsMiSynchronized(info.implementation);
        a.completion = runtime.version < 11 && (type == "System.Threading.Tasks.Sources.ManualResetValueTaskSourceCore`1" ||
                                                type.starts_with("System.Threading.Channels.AsyncOperation"));
        a.suspends = info.implementation & kRuntimeAsync;
        a.initializer = !module.framework && info.name == ".cctor";
        return a;
    }

    ByteSpan BodyOf(mdMethodDef method) const
    {
        LPCBYTE il = nullptr;
        ULONG size = 0;
        return SUCCEEDED(context.profiler->GetILFunctionBody(module.id, method, &il, &size)) && il ? ByteSpan(il, size) : ByteSpan();
    }

    bool Replace(mdMethodDef method, const Bytes& body) const
    {
        ComPtr<IMethodMalloc> allocator;
        if (FAILED(context.profiler->GetILFunctionBodyAllocator(module.id, allocator.Receive<IMethodMalloc>()))) return false;
        void* memory = allocator->Alloc(static_cast<ULONG>(body.size()));
        if (!memory) return false;
        memcpy(memory, body.data(), body.size());
        return SUCCEEDED(context.profiler->SetILFunctionBody(module.id, method, static_cast<LPCBYTE>(memory)));
    }

    void OneMethod(mdMethodDef method, const std::string& type)
    {
        std::optional<MethodInfo> info = module.metadata.Method(method);
        if (!info || !IsMiIL(info->implementation) || IsMdAbstract(info->attributes) || IsMdPinvokeImpl(info->attributes) ||
            IsMiInternalCall(info->implementation)) return;
        ByteSpan il = BodyOf(method);
        std::optional<MethodSig> sig = ReadMethodSig(info->signature);
        if (il.empty() || !sig) return;
        Aspects follow = AspectsOf(type, *info, *sig);
        if (!follow.memory && !follow.edge && !follow.completion && !follow.synchronized && !HasAtomics(il, context.members)) return;

        std::optional<Method> body = Method::Read(il);
        if (!body)
        {
            totals.failed++;
            return;
        }
        std::optional<Bytes> rewritten = Rewriter(context, method, *info, *sig, *body, follow).Run();
        bool refused = module.metadata.Refused();
        if (!rewritten && !refused) return;
        if (refused || !Replace(method, *rewritten))
        {
            totals.failed++;
            return;
        }
        totals.methods++;
        if (!follow.memory) return;
        OffsetMap& map = module.offsets[method];
        map.reserve(body->code.size());
        for (const Instruction& i : body->code) map.emplace_back(i.newOffset, i.offset);
    }

    void Type(mdTypeDef type)
    {
        std::string name = module.metadata.TypeName(type);
        module.metadata.EachMethod(type, [&](mdMethodDef method) { OneMethod(method, name); });
    }

public:
    explicit ModuleRewriter(ModuleContext&& c) : context(std::move(c)) {}

    void Run()
    {
        // In a damaged module this can fail, or not be where the runtime looks for it
        // later. Then nothing that we'd add to it would work.
        module.metadata.AddSignature({IMAGE_CEE_CS_CALLCONV_DEFAULT, 0, ELEMENT_TYPE_VOID});
        if (module.metadata.Refused())
        {
            totals.damaged = true;
            return;
        }
        Type(TokenFromRid(1, mdtTypeDef)); // the type that holds global methods
        module.metadata.EachType([&](mdTypeDef type) { Type(type); });
    }
};
}

// Finds out which methods with an edge are native in this version, and whether
// any is missing: then orders that the program relies on go unseen.
void Instrumenter::LookAtRuntime(const Metadata& core, Totals& totals)
{
    USHORT major = 0;
    COR_PRF_RUNTIME_TYPE kind;
    if (SUCCEEDED(profiler->GetRuntimeInformation(nullptr, &kind, &major, nullptr, nullptr, nullptr, 0, nullptr, nullptr))) runtime.version = major;
    if (runtime.version < kOldest || runtime.version > kNewest) totals.untested = runtime.version;
    for (const Edge& e : Edges())
    {
        if (!e.Applies(runtime.version)) continue;
        mdTypeDef type = core.FindType(e.type);
        bool any = false;
        if (type)
            core.EachMethod(type, e.method, [&](mdMethodDef method)
            {
                std::optional<MethodInfo> info = core.Method(method);
                std::optional<MethodSig> sig = info ? ReadMethodSig(info->signature) : std::nullopt;
                if (!sig || !e.Describes(*sig)) return;
                any = true;
                if (!info->address || e.callers) runtime.native.insert(&e);
            });
        // Collections are in an assembly of their own before .NET 11.
        if (any || e.optional || (!type && e.type.starts_with("System.Collections."))) continue;
        totals.unknown.push_back(type ? std::string(e.type) + "." + std::string(e.method) : std::string(e.type));
    }
}

bool Instrumenter::IsFramework(const ModuleInfo& module, const std::string& folder) const
{
    std::string_view name = module.name;
    if (name == kCore) return true;
    if (Matches(settings.include, name)) return false;
    return (folder == runtime.folder && folder.find("/shared/") != folder.npos) || folder.find("/shared/Microsoft.") != folder.npos ||
           name.starts_with("System.") || name.starts_with("Microsoft.") || Matches(settings.exclude, name);
}

std::unique_ptr<ModuleInfo> Instrumenter::Module(ModuleID id, Totals& totals)
{
    DWORD flags = 0;
    AssemblyID assembly = 0;
    auto module = std::make_unique<ModuleInfo>();
    module->id = id;
    module->path = ReadName([&](auto* name, ULONG size, ULONG* length)
    { return SUCCEEDED(profiler->GetModuleInfo2(id, nullptr, size, length, name, &assembly, &flags)); });
    if (!assembly || flags & (COR_PRF_MODULE_DYNAMIC | COR_PRF_MODULE_RESOURCE)) return nullptr;
    module->name = ReadName([&](auto* name, ULONG size, ULONG* length)
    { return SUCCEEDED(profiler->GetAssemblyInfo(assembly, size, length, name, nullptr, nullptr)); });
    if (!module->metadata.Open(profiler, id))
    {
        totals.failed++;
        return nullptr;
    }

    std::string folder = module->path.substr(0, module->path.find_last_of("/\\") + 1);
    std::ranges::replace(folder, '\\', '/'); // Windows
    bool isCore = module->name == kCore;
    if (isCore) runtime.folder = folder;
    module->framework = IsFramework(*module, folder);
    if (isCore) LookAtRuntime(module->metadata, totals);
    ModuleRewriter({profiler, *module, settings, runtime, totals}).Run();
    return module;
}
}
