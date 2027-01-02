#include "signatures.h"

namespace race
{
namespace
{
constexpr int kMaxDepth = 64; // of types inside types. Compilers stay far below this

void CopyType(Reader& from, Bytes& to, const Generics& generics, int depth);

void Fail(Reader& from) { from.Take(SIZE_MAX); } // as if it weren't all there

bool IsPrimitive(uint8_t e) // all that has no more to it
{
    return (e >= ELEMENT_TYPE_VOID && e <= ELEMENT_TYPE_STRING) || e == ELEMENT_TYPE_TYPEDBYREF || e == ELEMENT_TYPE_I || e == ELEMENT_TYPE_U || e == ELEMENT_TYPE_OBJECT;
}

uint32_t CopyNumber(Reader& from, Bytes& to)
{
    uint32_t n = from.Compressed();
    AppendCompressed(to, n);
    return n;
}

void CopyMethod(Reader& from, Bytes& to, const Generics& generics, int depth)
{
    uint8_t convention = from.Byte();
    to.push_back(convention);
    if (convention & IMAGE_CEE_CS_CALLCONV_GENERIC) CopyNumber(from, to);
    uint32_t count = CopyNumber(from, to);
    for (uint64_t i = 0; i <= count && from.Good(); i++) // what it returns too
    {
        if (from.Skip(ELEMENT_TYPE_SENTINEL)) to.push_back(ELEMENT_TYPE_SENTINEL);
        CopyType(from, to, generics, depth);
    }
}

void CopyType(Reader& from, Bytes& to, const Generics& generics, int depth)
{
    if (depth > kMaxDepth) Fail(from);
    while (from.Skip(ELEMENT_TYPE_CMOD_REQD) || from.Skip(ELEMENT_TYPE_CMOD_OPT)) from.Compressed();
    uint8_t e = from.Byte();
    if (!from.Good()) return;
    if (e == ELEMENT_TYPE_VAR || e == ELEMENT_TYPE_MVAR)
    {
        uint32_t n = from.Compressed();
        std::span<const Sig> with = e == ELEMENT_TYPE_VAR ? generics.type : generics.method;
        if (n < with.size()) to += with[n];
        else to.push_back(e), AppendCompressed(to, n);
        return;
    }
    to.push_back(e);
    switch (e)
    {
    case ELEMENT_TYPE_PTR: case ELEMENT_TYPE_BYREF: case ELEMENT_TYPE_SZARRAY: case ELEMENT_TYPE_PINNED:
        CopyType(from, to, generics, depth + 1);
        break;
    case ELEMENT_TYPE_VALUETYPE: case ELEMENT_TYPE_CLASS: CopyNumber(from, to); break;
    case ELEMENT_TYPE_ARRAY:
        CopyType(from, to, generics, depth + 1);
        CopyNumber(from, to);                // rank
        for (int list = 0; list < 2; list++) // sizes, lower bounds
            for (uint32_t n = CopyNumber(from, to); n > 0 && from.Good(); n--) CopyNumber(from, to);
        break;
    case ELEMENT_TYPE_GENERICINST:
        to.push_back(from.Byte());
        CopyNumber(from, to);
        for (uint32_t n = CopyNumber(from, to); n > 0 && from.Good(); n--) CopyType(from, to, generics, depth + 1);
        break;
    case ELEMENT_TYPE_FNPTR: CopyMethod(from, to, generics, depth + 1); break;
    default:
        if (!IsPrimitive(e)) Fail(from);
    }
}

// Of a type that was read before, so it's good.
void VisitCopied(Reader& from, const std::function<void(mdToken, bool)>& found)
{
    while (from.Skip(ELEMENT_TYPE_PTR) || from.Skip(ELEMENT_TYPE_BYREF) || from.Skip(ELEMENT_TYPE_SZARRAY) || from.Skip(ELEMENT_TYPE_PINNED) || from.Skip(ELEMENT_TYPE_ARRAY)) { }
    bool generic = from.Skip(ELEMENT_TYPE_GENERICINST);
    uint8_t e = from.Byte();
    if (e != ELEMENT_TYPE_VALUETYPE && e != ELEMENT_TYPE_CLASS) return;
    found(DecodeTypeToken(from.Compressed()), e == ELEMENT_TYPE_VALUETYPE);
    if (!generic) return;
    for (uint32_t n = from.Compressed(); n > 0 && from.Good(); n--) VisitTypes(ReadType(from), found);
}
}

uint32_t Reader::Compressed()
{
    uint32_t b = Byte();
    if (!(b & 0x80)) return b;
    if (!(b & 0x40)) return (b & 0x3F) << 8 | Byte();
    uint32_t v = (b & 0x1F) << 8 | Byte();
    v = v << 8 | Byte();
    return v << 8 | Byte();
}

void AppendCompressed(Bytes& to, uint32_t v)
{
    auto byte = [&](uint32_t b) { to.push_back(static_cast<uint8_t>(b)); };
    if (v < 0x80) byte(v);
    else if (v < 0x4000) byte(0x80 | v >> 8), byte(v);
    else byte(0xC0 | v >> 24), byte(v >> 16), byte(v >> 8), byte(v);
}

Sig ReadType(Reader& from, const Generics& generics)
{
    Sig to;
    CopyType(from, to, generics, 0);
    if (!from.Good()) to.clear();
    return to;
}

std::vector<Sig> ReadTypes(Reader& from)
{
    std::vector<Sig> types;
    for (uint32_t n = from.Compressed(); n > 0 && from.Good(); n--) types.push_back(ReadType(from));
    return types;
}

std::optional<MethodSig> ReadMethodSig(ByteSpan bytes, const Generics& generics)
{
    Reader from(bytes);
    MethodSig to;
    to.convention = from.Byte();
    if (to.convention & IMAGE_CEE_CS_CALLCONV_GENERIC) to.generic = from.Compressed();
    uint32_t count = from.Compressed();
    to.result = ReadType(from, generics);
    for (uint32_t i = 0; i < count && from.Good(); i++)
    {
        from.Skip(ELEMENT_TYPE_SENTINEL);
        to.parameters.push_back(ReadType(from, generics));
    }
    return from.Good() ? std::optional(std::move(to)) : std::nullopt;
}

Sig ReadFieldSig(ByteSpan bytes, const Generics& generics)
{
    Reader from(bytes);
    from.Byte(); // says that it is one
    return ReadType(from, generics);
}

std::vector<Sig> ReadLocalsSig(ByteSpan bytes)
{
    Reader from(bytes);
    from.Byte();
    std::vector<Sig> types = ReadTypes(from);
    for (Sig& s : types)
        if (!s.empty() && s[0] == ELEMENT_TYPE_PINNED) s.erase(0, 1);
    return types;
}

std::optional<Instance> ReadInstance(ByteSpan bytes)
{
    Reader from(bytes);
    if (!from.Skip(ELEMENT_TYPE_GENERICINST)) return {};
    from.Byte(); // class or value type
    Instance to{DecodeTypeToken(from.Compressed()), {}};
    to.arguments = ReadTypes(from);
    return from.Good() ? std::optional(std::move(to)) : std::nullopt;
}

void VisitTypes(const Sig& type, const std::function<void(mdToken, bool)>& found)
{
    Reader from(type);
    VisitCopied(from, found);
}

void VisitTypes(ByteSpan signature, const std::function<void(mdToken, bool)>& found)
{
    Reader from(signature);
    uint8_t convention = from.Byte(), kind = convention & IMAGE_CEE_CS_CALLCONV_MASK;
    uint64_t count;
    if (kind == IMAGE_CEE_CS_CALLCONV_FIELD) count = 1;
    else if (kind == IMAGE_CEE_CS_CALLCONV_LOCAL_SIG) count = from.Compressed();
    else
    {
        if (convention & IMAGE_CEE_CS_CALLCONV_GENERIC) from.Compressed();
        count = uint64_t(from.Compressed()) + 1; // and what it returns
    }
    for (; count > 0 && from.Good(); count--)
    {
        from.Skip(ELEMENT_TYPE_SENTINEL);
        VisitTypes(ReadType(from), found);
    }
}

mdToken DecodeTypeToken(uint32_t coded)
{
    static constexpr std::array<mdToken, 4> tables{mdtTypeDef, mdtTypeRef, mdtTypeSpec, 0};
    return TokenFromRid(coded >> 2, tables[coded & 3]);
}

uint32_t EncodeTypeToken(mdToken token)
{
    uint32_t table = TypeFromToken(token) == mdtTypeDef ? 0 : TypeFromToken(token) == mdtTypeRef ? 1 : 2;
    return RidFromToken(token) << 2 | table;
}

namespace
{
// Its first byte, and the next for a generic type: whether that is a class.
uint8_t KindOf(const Sig& s)
{
    if (s.empty()) return ELEMENT_TYPE_END;
    return s[0] == ELEMENT_TYPE_GENERICINST && s.size() > 1 ? s[1] : s[0];
}
}

bool IsStruct(const Sig& s)
{
    uint8_t kind = KindOf(s);
    return kind == ELEMENT_TYPE_VALUETYPE || kind == ELEMENT_TYPE_VAR || kind == ELEMENT_TYPE_MVAR || kind == ELEMENT_TYPE_TYPEDBYREF;
}

bool IsReference(const Sig& s)
{
    uint8_t kind = KindOf(s);
    return kind == ELEMENT_TYPE_CLASS || kind == ELEMENT_TYPE_OBJECT || kind == ELEMENT_TYPE_STRING || kind == ELEMENT_TYPE_SZARRAY || kind == ELEMENT_TYPE_ARRAY;
}

bool IsAddress(const Sig& s)
{
    uint8_t kind = KindOf(s);
    return kind == ELEMENT_TYPE_BYREF || kind == ELEMENT_TYPE_PTR;
}

int SizeOf(const Sig& s)
{
    switch (KindOf(s))
    {
    case ELEMENT_TYPE_BOOLEAN: case ELEMENT_TYPE_I1: case ELEMENT_TYPE_U1: return 1;
    case ELEMENT_TYPE_CHAR: case ELEMENT_TYPE_I2: case ELEMENT_TYPE_U2: return 2;
    case ELEMENT_TYPE_I4: case ELEMENT_TYPE_U4: case ELEMENT_TYPE_R4: return 4;
    case ELEMENT_TYPE_I8: case ELEMENT_TYPE_U8: case ELEMENT_TYPE_R8: case ELEMENT_TYPE_I: case ELEMENT_TYPE_U:
    case ELEMENT_TYPE_PTR: case ELEMENT_TYPE_BYREF: case ELEMENT_TYPE_FNPTR: return 8;
    default: return IsReference(s) ? 8 : 0;
    }
}
}
