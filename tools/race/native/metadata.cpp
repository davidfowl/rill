#include "metadata.h"

namespace race
{
namespace
{
constexpr int kMaxNesting = 64; // of types. A damaged file can have a type inside itself

ByteSpan Blob(PCCOR_SIGNATURE data, ULONG size) { return data ? ByteSpan(data, size) : ByteSpan(); }
}

std::string Utf8(WideView text)
{
    std::string to;
    auto tail = [&](uint32_t c, int shift) { to += static_cast<char>(0x80 | (c >> shift & 63)); };
    for (size_t i = 0; i < text.size(); i++)
    {
        auto isHalf = [&](size_t at, uint32_t kind) { return at < text.size() && (static_cast<uint16_t>(text[at]) & 0xFC00) == kind; };
        uint32_t c = static_cast<uint16_t>(text[i]);
        if (isHalf(i, 0xD800) && isHalf(i + 1, 0xDC00)) c = 0x10000 + ((c & 0x3FF) << 10 | (static_cast<uint16_t>(text[++i]) & 0x3FF));
        else if ((c & 0xF800) == 0xD800) c = 0xFFFD;
        if (c < 0x80) to += static_cast<char>(c);
        else if (c < 0x800) to += static_cast<char>(0xC0 | c >> 6), tail(c, 0);
        else if (c < 0x10000) to += static_cast<char>(0xE0 | c >> 12), tail(c, 6), tail(c, 0);
        else to += static_cast<char>(0xF0 | c >> 18), tail(c, 12), tail(c, 6), tail(c, 0);
    }
    return to;
}

std::basic_string<WCHAR> Wide(std::string_view text)
{
    std::basic_string<WCHAR> to;
    for (size_t i = 0; i < text.size();)
    {
        uint32_t c = static_cast<uint8_t>(text[i++]);
        int more = c < 0xC0 ? 0 : c < 0xE0 ? 1 : c < 0xF0 ? 2 : 3;
        if (more) c &= 0x3F >> more;
        for (; more > 0 && i < text.size(); more--) c = c << 6 | (static_cast<uint8_t>(text[i++]) & 63);
        if (c >= 0x10000) to += static_cast<WCHAR>(0xD800 | (c - 0x10000) >> 10), c = 0xDC00 | (c & 0x3FF);
        to += static_cast<WCHAR>(c);
    }
    return to;
}

bool Metadata::Open(ICorProfilerInfo10* profiler, ModuleID module)
{
    return SUCCEEDED(profiler->GetModuleMetaData(module, ofRead | ofWrite, IID_IMetaDataImport2, import.Receive<IUnknown>())) && import &&
           SUCCEEDED(emit.QueryFrom(import.Get(), IID_IMetaDataEmit));
}

void Metadata::Close()
{
    emit.Reset();
    import.Reset();
}

std::string Metadata::TypeName(mdToken type, int depth) const
{
    if (depth > kMaxNesting) return "";
    std::string name;
    mdToken outer = 0;
    switch (TypeFromToken(type))
    {
    case mdtTypeDef:
    {
        DWORD flags = 0;
        name = ReadName([&](auto... to) { return SUCCEEDED(import->GetTypeDefProps(type, to..., &flags, nullptr)); });
        if (!IsTdNested(flags) || FAILED(import->GetNestedClassProps(type, &outer))) return name;
        break;
    }
    case mdtTypeRef:
        name = ReadName([&](auto... to) { return SUCCEEDED(import->GetTypeRefProps(type, &outer, to...)); });
        if (TypeFromToken(outer) != mdtTypeRef) return name;
        break;
    case mdtTypeSpec:
    {
        Reader from(TypeSpec(type));
        while (from.Skip(ELEMENT_TYPE_SZARRAY)) { }
        from.Skip(ELEMENT_TYPE_GENERICINST);
        if (!from.Skip(ELEMENT_TYPE_VALUETYPE) && !from.Skip(ELEMENT_TYPE_CLASS)) return "";
        return TypeName(DecodeTypeToken(from.Compressed()), depth + 1);
    }
    default: return "";
    }
    return TypeName(outer, depth + 1) + "+" + name;
}

std::string Metadata::MethodName(mdToken method) const
{
    std::optional<MethodInfo> info = Method(method);
    if (!info) return "?";
    std::string owner = TypeName(info->type);
    return owner.empty() ? info->name : owner + "." + info->name;
}

std::string Metadata::MemberName(mdToken member) const
{
    std::optional<MemberInfo> info = TypeFromToken(member) == mdtFieldDef ? Field(member) : TypeFromToken(member) == mdtMemberRef ? Reference(member) : std::nullopt;
    return info ? TypeName(info->parent) + "." + info->name : "";
}

std::string Metadata::ParameterName(mdToken method, uint32_t number) const
{
    mdParamDef parameter;
    if (FAILED(import->GetParamForMethodIndex(method, number, &parameter))) return "";
    return ReadName([&](auto... to) { return SUCCEEDED(import->GetParamProps(parameter, nullptr, nullptr, to..., nullptr, nullptr, nullptr, nullptr)); });
}

std::optional<MethodInfo> Metadata::Method(mdMethodDef method) const
{
    MethodInfo m;
    PCCOR_SIGNATURE data = nullptr;
    ULONG size = 0;
    bool there = false;
    m.name = ReadName([&](auto... to)
    { return there = SUCCEEDED(import->GetMethodProps(method, &m.type, to..., &m.attributes, &data, &size, &m.address, &m.implementation)); });
    m.signature = Blob(data, size);
    return there ? std::optional(std::move(m)) : std::nullopt;
}

std::optional<MemberInfo> Metadata::Field(mdFieldDef field) const
{
    MemberInfo f;
    PCCOR_SIGNATURE data = nullptr;
    ULONG size = 0;
    bool there = false;
    f.name = ReadName([&](auto... to)
    { return there = SUCCEEDED(import->GetFieldProps(field, &f.parent, to..., &f.attributes, &data, &size, nullptr, nullptr, nullptr)); });
    f.signature = Blob(data, size);
    return there ? std::optional(std::move(f)) : std::nullopt;
}

std::optional<MemberInfo> Metadata::Reference(mdMemberRef member) const
{
    MemberInfo m;
    PCCOR_SIGNATURE data = nullptr;
    ULONG size = 0;
    bool there = false;
    m.name = ReadName([&](auto... to) { return there = SUCCEEDED(import->GetMemberRefProps(member, &m.parent, to..., &data, &size)); });
    m.signature = Blob(data, size);
    return there ? std::optional(std::move(m)) : std::nullopt;
}

ByteSpan Metadata::TypeSpec(mdTypeSpec type) const
{
    PCCOR_SIGNATURE data = nullptr;
    ULONG size = 0;
    return SUCCEEDED(import->GetTypeSpecFromToken(type, &data, &size)) ? Blob(data, size) : ByteSpan();
}

ByteSpan Metadata::Signature(mdSignature signature) const
{
    PCCOR_SIGNATURE data = nullptr;
    ULONG size = 0;
    return SUCCEEDED(import->GetSigFromToken(signature, &data, &size)) ? Blob(data, size) : ByteSpan();
}

std::optional<Metadata::Specific> Metadata::SpecificMethod(mdMethodSpec method) const
{
    Specific to;
    PCCOR_SIGNATURE data = nullptr;
    ULONG size = 0;
    if (FAILED(import->GetMethodSpecProps(method, &to.method, &data, &size))) return {};
    to.arguments = Blob(data, size);
    return to;
}

mdToken Metadata::BaseOf(mdTypeDef type) const
{
    mdToken base = 0;
    import->GetTypeDefProps(type, nullptr, 0, nullptr, nullptr, &base);
    return base;
}

std::string Metadata::NativeName(mdMethodDef method) const
{
    return ReadName([&](auto... to) { return SUCCEEDED(import->GetPinvokeMap(method, nullptr, to..., nullptr)); });
}

bool Metadata::HasAttribute(mdToken of, std::string_view name) const
{
    const void* data;
    ULONG size;
    return import->GetCustomAttributeByName(of, Wide(name).c_str(), &data, &size) == S_OK;
}

mdTypeDef Metadata::FindType(std::string_view name) const
{
    mdTypeDef found = mdTokenNil;
    for (size_t at = 0; at <= name.size();)
    {
        size_t end = std::min(name.find('+', at), name.size());
        if (FAILED(import->FindTypeDefByName(Wide(name.substr(at, end - at)).c_str(), found, &found))) return 0;
        at = end + 1;
    }
    return found;
}

mdFieldDef Metadata::FindField(mdTypeDef type, std::string_view name, ByteSpan signature) const
{
    mdFieldDef found = 0;
    return SUCCEEDED(import->FindField(type, Wide(name).c_str(), signature.data(), static_cast<ULONG>(signature.size()), &found)) ? found : 0;
}

mdMethodDef Metadata::FindMethod(mdTypeDef type, std::string_view name, ByteSpan signature) const
{
    mdMethodDef found = 0;
    return SUCCEEDED(import->FindMethod(type, Wide(name).c_str(), signature.data(), static_cast<ULONG>(signature.size()), &found)) ? found : 0;
}

void Metadata::EachSignature(const std::function<void(ByteSpan)>& found) const
{
    Enumerate([&](auto... a) { return import->EnumSignatures(a...); }, [&](mdToken token) { found(Signature(token)); });
    EachType([&](mdTypeDef type)
    {
        PCCOR_SIGNATURE data = nullptr;
        ULONG size = 0;
        EachMethod(type, [&](mdToken method)
        {
            if (SUCCEEDED(import->GetMethodProps(method, nullptr, nullptr, 0, nullptr, nullptr, &data, &size, nullptr, nullptr))) found(Blob(data, size));
        });
        Enumerate([&](auto position, auto... a) { return import->EnumFields(position, type, a...); }, [&](mdToken field)
        {
            if (SUCCEEDED(import->GetFieldProps(field, nullptr, nullptr, 0, nullptr, nullptr, &data, &size, nullptr, nullptr, nullptr))) found(Blob(data, size));
        });
    });
    PCCOR_SIGNATURE data = nullptr;
    ULONG size = 0;
    mdToken parent;
    for (mdToken t = mdtMemberRef | 1; SUCCEEDED(import->GetMemberRefProps(t, &parent, nullptr, 0, nullptr, &data, &size)); t++) found(Blob(data, size));
}

// With damage before it, what was added can be somewhere else than the runtime
// looks for it, though it said that all is well. So these look.
mdSignature Metadata::AddSignature(const Bytes& signature)
{
    mdSignature token = 0;
    refused |= FAILED(emit->GetTokenFromSig(signature.data(), static_cast<ULONG>(signature.size()), &token)) || !std::ranges::equal(Signature(token), signature);
    return token;
}

mdTypeSpec Metadata::AddTypeSpec(const Sig& type)
{
    mdTypeSpec token = 0;
    refused |= FAILED(emit->GetTokenFromTypeSpec(type.data(), static_cast<ULONG>(type.size()), &token)) || !std::ranges::equal(TypeSpec(token), type);
    return token;
}

mdMemberRef Metadata::AddReference(mdToken type, std::string_view name, ByteSpan signature)
{
    mdMemberRef token = 0;
    refused |= FAILED(emit->DefineMemberRef(type, Wide(name).c_str(), signature.data(), static_cast<ULONG>(signature.size()), &token)) || !token;
    return token;
}
}
