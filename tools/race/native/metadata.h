// What a module says about its types and members, read through the runtime.
#pragma once
#include "com.h"
#include "signatures.h"

namespace race
{
using WideView = std::basic_string_view<WCHAR>;
std::string Utf8(WideView text);                         // halves of a character become U+FFFD
std::basic_string<WCHAR> Wide(std::string_view text);    // of what Utf8 made

// For the runtime's functions that write a name to a buffer: calls one again with
// enough room if it needs to. get(buffer, size, length) returns whether it worked.
template <class F> std::string ReadName(F get)
{
    std::array<WCHAR, 256> usual{};
    ULONG length = 0;
    if (!get(usual.data(), static_cast<ULONG>(usual.size()), &length)) return {};
    if (length <= usual.size()) return Utf8(WideView(usual.data(), std::ranges::find(usual, 0) - usual.begin()));
    std::vector<WCHAR> longer(length);
    if (!get(longer.data(), length, &length)) return {};
    return Utf8(WideView(longer.data(), std::ranges::find(longer, 0) - longer.begin()));
}

struct MethodInfo
{
    mdTypeDef type = 0;
    std::string name;
    DWORD attributes = 0, implementation = 0;
    ULONG address = 0; // of its IL in the file, or 0
    ByteSpan signature;
};

struct MemberInfo // a field, or a reference to a member of any kind
{
    mdToken parent = 0;
    std::string name;
    DWORD attributes = 0;
    ByteSpan signature;
};

class Metadata
{
    ComPtr<IMetaDataImport2> import;
    ComPtr<IMetaDataEmit> emit;
    bool refused = false;

    std::string TypeName(mdToken type, int depth) const;

    template <class Next, class F> void Enumerate(Next next, F found) const
    {
        HCORENUM position = nullptr;
        std::array<mdToken, 32> tokens;
        ULONG count = 0;
        while (next(&position, tokens.data(), static_cast<ULONG>(tokens.size()), &count) == S_OK && count)
            for (mdToken token : std::span(tokens).first(std::min<size_t>(count, tokens.size()))) found(token);
        import->CloseEnum(position);
    }

public:
    bool Open(ICorProfilerInfo10* profiler, ModuleID module);
    void Close();
    explicit operator bool() const { return static_cast<bool>(import); }

    // Names are empty if there is none. Those of types and members have their namespace and type.
    std::string TypeName(mdToken type) const { return TypeName(type, 0); }
    std::string MethodName(mdToken method) const;
    std::string MemberName(mdToken member) const;
    std::string ParameterName(mdToken method, uint32_t number) const; // from 1

    std::optional<MethodInfo> Method(mdMethodDef method) const;
    std::optional<MemberInfo> Field(mdFieldDef field) const;
    std::optional<MemberInfo> Reference(mdMemberRef member) const;
    ByteSpan TypeSpec(mdTypeSpec type) const;
    ByteSpan Signature(mdSignature signature) const;
    struct Specific // a generic method with its arguments
    {
        mdToken method = 0;
        ByteSpan arguments;
    };
    std::optional<Specific> SpecificMethod(mdMethodSpec method) const;
    mdToken BaseOf(mdTypeDef type) const;
    std::string NativeName(mdMethodDef method) const; // that DllImport gives it
    bool HasAttribute(mdToken of, std::string_view name) const;

    // 0 if it isn't there. Nested types are named with a +.
    mdTypeDef FindType(std::string_view name) const;
    mdFieldDef FindField(mdTypeDef type, std::string_view name, ByteSpan signature) const;
    mdMethodDef FindMethod(mdTypeDef type, std::string_view name, ByteSpan signature) const;

    template <class F> void EachType(F found) const
    {
        Enumerate([&](auto... a) { return import->EnumTypeDefs(a...); }, found);
    }
    template <class F> void EachMethod(mdTypeDef type, F found) const
    {
        Enumerate([&](auto position, auto... a) { return import->EnumMethods(position, type, a...); }, found);
    }
    template <class F> void EachMethod(mdTypeDef type, std::string_view name, F found) const
    {
        auto wide = Wide(name);
        Enumerate([&](auto position, auto... a) { return import->EnumMethodsWithName(position, type, wide.c_str(), a...); }, found);
    }
    void EachSignature(const std::function<void(ByteSpan)>& found) const; // of fields, methods, locals and calls
    template <class F> void EachTypeSpec(F found) const
    {
        Enumerate([&](auto... a) { return import->EnumTypeSpecs(a...); }, [&](mdToken token) { found(TypeSpec(token)); });
    }

    // These add to the module, or give 0 if the runtime refuses, as it does in some
    // files that are damaged. Then code that uses it must not be either.
    mdSignature AddSignature(const Bytes& signature);
    mdTypeSpec AddTypeSpec(const Sig& type);
    mdMemberRef AddReference(mdToken type, std::string_view name, ByteSpan signature);
    bool Refused() { return std::exchange(refused, false); } // since the last time this was called
};
}
