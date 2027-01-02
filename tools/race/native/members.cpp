#include "members.h"

namespace race
{
namespace
{
constexpr auto primitives = std::to_array<std::pair<std::string_view, uint8_t>>({
    {"System.Boolean", ELEMENT_TYPE_BOOLEAN}, {"System.Char", ELEMENT_TYPE_CHAR}, {"System.SByte", ELEMENT_TYPE_I1}, {"System.Byte", ELEMENT_TYPE_U1},
    {"System.Int16", ELEMENT_TYPE_I2}, {"System.UInt16", ELEMENT_TYPE_U2}, {"System.Int32", ELEMENT_TYPE_I4}, {"System.UInt32", ELEMENT_TYPE_U4},
    {"System.Int64", ELEMENT_TYPE_I8}, {"System.UInt64", ELEMENT_TYPE_U8}, {"System.Single", ELEMENT_TYPE_R4}, {"System.Double", ELEMENT_TYPE_R8},
    {"System.IntPtr", ELEMENT_TYPE_I}, {"System.UIntPtr", ELEMENT_TYPE_U}, {"System.Object", ELEMENT_TYPE_OBJECT}, {"System.String", ELEMENT_TYPE_STRING},
});

// The type that a member is looked up on, and what its generic parameters are.
Instance OwnerOf(const Metadata& metadata, mdToken parent)
{
    if (TypeFromToken(parent) == mdtTypeSpec)
        if (auto instance = ReadInstance(metadata.TypeSpec(parent))) return std::move(*instance);
    return {parent, {}};
}

template <class Map, class F> const auto& Remember(Map& map, mdToken token, F find)
{
    auto known = map.find(token);
    return known != map.end() ? known->second : map.emplace(token, find(token)).first->second;
}
}

const Field& Members::GetField(mdToken token) { return Remember(fields, token, [&](mdToken t) { return FindField(t); }); }
const Callee& Members::GetCallee(mdToken token) { return Remember(callees, token, [&](mdToken t) { return FindCallee(t); }); }
const Sig& Members::GetType(mdToken token) { return Remember(types, token, [&](mdToken t) { return FindType(t); }); }

Field Members::FindField(mdToken token) const
{
    Field f;
    bool here = TypeFromToken(token) == mdtFieldDef;
    std::optional<MemberInfo> info = here ? metadata.Field(token) : metadata.Reference(token);
    if (!info) return f;
    f.name = info->name;
    Instance owner = OwnerOf(metadata, info->parent);
    f.type = ReadFieldSig(info->signature, {owner.arguments, {}});
    mdFieldDef definition = here ? token : TypeFromToken(owner.type) == mdtTypeDef ? metadata.FindField(owner.type, info->name, info->signature) : 0;
    if (!definition) return f;
    f.readonly = IsFdInitOnly(here ? info->attributes : metadata.Field(definition).value_or(MemberInfo()).attributes);
    f.threadStatic = metadata.HasAttribute(definition, "System.ThreadStaticAttribute");
    return f;
}

Callee Members::FindCallee(mdToken token) const
{
    Callee c;
    std::vector<Sig> methodArguments;
    if (TypeFromToken(token) == mdtMethodSpec)
    {
        auto specific = metadata.SpecificMethod(token);
        if (!specific) return c;
        Reader from(specific->arguments);
        from.Byte(); // says that it is one
        methodArguments = ReadTypes(from);
        token = specific->method;
    }
    std::string name;
    mdToken parent;
    DWORD attributes = 0;
    ByteSpan signature;
    if (TypeFromToken(token) == mdtMethodDef)
    {
        auto info = metadata.Method(token);
        if (!info) return c;
        name = std::move(info->name), parent = info->type, attributes = info->attributes, signature = info->signature;
    }
    else
    {
        auto info = metadata.Reference(token);
        if (!info) return c;
        name = std::move(info->name), parent = info->parent, signature = info->signature;
    }
    Instance owner = OwnerOf(metadata, parent);
    c.owner = owner.type;
    if (auto sig = ReadMethodSig(signature, {owner.arguments, methodArguments})) c.sig = std::move(*sig), c.known = true;

    if (IsMdPinvokeImpl(attributes))
    {
        c.io = SystemCallDoes(metadata.NativeName(token));
        return c;
    }
    if (TypeFromToken(c.owner) != mdtTypeRef && TypeFromToken(c.owner) != mdtTypeDef) return c;
    std::string type = metadata.TypeName(c.owner);
    auto isOne = [&](std::initializer_list<std::string_view> names) { return std::ranges::find(names, name) != names.end(); };
    c.locks = (type == "System.Threading.Monitor" && isOne({"Enter", "TryEnter", "Wait"})) ||
              (type == "System.Threading.Lock" && isOne({"Enter", "TryEnter", "EnterScope"})) ||
              (type == "System.Threading.ReaderWriterLockSlim" && isOne({"EnterWriteLock", "EnterUpgradeableReadLock"})) ||
              (type == "System.Threading.SemaphoreSlim" && isOne({"Wait", "WaitAsync"})) ||
              (type == "System.Threading.WaitHandle" && name == "WaitOne");
    c.async = name == "WaitAsync";
    c.suspends = isOne({"AwaitUnsafeOnCompleted", "AwaitOnCompleted"}) && type.starts_with("System.Runtime.CompilerServices.");
    c.typeObject = type == "System.Type" && name == "GetTypeFromHandle";
    if (!c.known) return c;
    for (const Edge* e : runtime.native)
        if (name == e->method && type == e->type && e->Describes(c.sig)) c.edge = e;
    if (c.sig.parameters.empty() || !IsAddress(c.sig.parameters[0])) return c;
    if (type == "System.Threading.Volatile") c.atomic = name == "Read" ? Atomic::Load : name == "Write" ? Atomic::Store : Atomic::No;
    if (type == "System.Threading.Interlocked") c.atomic = name == "Read" ? Atomic::Load : Atomic::Exchange;
    return c;
}

Sig Members::FindType(mdToken token)
{
    if (TypeFromToken(token) == mdtTypeSpec)
    {
        Reader from(metadata.TypeSpec(token));
        return ReadType(from);
    }
    std::string name = metadata.TypeName(token);
    auto primitive = std::ranges::find(primitives, std::string_view(name), &std::pair<std::string_view, uint8_t>::first);
    if (primitive != primitives.end()) return Sig{primitive->second};
    bool isStruct;
    if (TypeFromToken(token) == mdtTypeDef)
    {
        mdToken base = metadata.BaseOf(token);
        std::string of = RidFromToken(base) ? metadata.TypeName(base) : "";
        isStruct = (of == "System.ValueType" && name != "System.Enum") || of == "System.Enum";
    }
    else
    {
        Scan();
        isStruct = valueTypes.contains(token);
        if (!isStruct && !classes.contains(token)) return {};
    }
    Sig s{static_cast<uint8_t>(isStruct ? ELEMENT_TYPE_VALUETYPE : ELEMENT_TYPE_CLASS)};
    AppendCompressed(s, EncodeTypeToken(token));
    return s;
}

// A signature needs to say whether a type is a class or a value type, and
// a reference to another assembly doesn't. The module's own signatures do.
void Members::Scan()
{
    if (std::exchange(scanned, true)) return;
    auto found = [&](mdToken type, bool isStruct) { (isStruct ? valueTypes : classes).insert(type); };
    metadata.EachSignature([&](ByteSpan signature) { VisitTypes(signature, found); });
    metadata.EachTypeSpec([&](ByteSpan type)
    {
        Reader from(type);
        VisitTypes(ReadType(from), found);
    });
}

const Sig& Members::TypeOfNew(mdToken constructor)
{
    mdToken type = GetCallee(constructor).owner;
    if (TypeFromToken(constructor) == mdtMemberRef)
        if (auto info = metadata.Reference(constructor)) type = info->parent; // with its generic arguments
    return GetType(type);
}

mdToken Members::TokenOf(const Sig& type)
{
    Reader from(type);
    return from.Skip(ELEMENT_TYPE_VALUETYPE) ? DecodeTypeToken(from.Compressed()) : metadata.AddTypeSpec(type);
}
}
