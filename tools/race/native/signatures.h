// The signatures of metadata: what types, methods and fields look like.
#pragma once
#include "bytes.h"

#include "cor.h"

namespace race
{
using Sig = Bytes; // the signature of one type, without modifiers
inline const Sig kObject{ELEMENT_TYPE_OBJECT}, kInt32{ELEMENT_TYPE_I4}, kNativeInt{ELEMENT_TYPE_I}, kInt64{ELEMENT_TYPE_I8},
    kSingle{ELEMENT_TYPE_R4}, kDouble{ELEMENT_TYPE_R8}, kAddress{ELEMENT_TYPE_BYREF, ELEMENT_TYPE_U1};

// What generic parameters stand for. Those without a type stay as they are.
struct Generics
{
    std::span<const Sig> type, method;
};

Sig ReadType(Reader& from, const Generics& generics = {});
std::vector<Sig> ReadTypes(Reader& from); // how many, and then each

struct MethodSig
{
    uint8_t convention = 0;
    uint32_t generic = 0;
    Sig result;
    std::vector<Sig> parameters; // without `this`
    bool HasThis() const { return convention & IMAGE_CEE_CS_CALLCONV_HASTHIS; }
    bool Returns() const { return !result.empty() && result[0] != ELEMENT_TYPE_VOID; }
};
std::optional<MethodSig> ReadMethodSig(ByteSpan from, const Generics& generics = {});

// The type of a field. Empty if it can't be read.
Sig ReadFieldSig(ByteSpan from, const Generics& generics = {});
std::vector<Sig> ReadLocalsSig(ByteSpan from);

// The types that a generic one is made of: its definition, and its arguments.
struct Instance
{
    mdToken type;
    std::vector<Sig> arguments;
};
std::optional<Instance> ReadInstance(ByteSpan from);

// Calls `found` for each class and value type that is named in the signature of a
// method, field, local or property.
void VisitTypes(ByteSpan signature, const std::function<void(mdToken type, bool isStruct)>& found);
void VisitTypes(const Sig& type, const std::function<void(mdToken type, bool isStruct)>& found);

// Signatures have their own way to write a TypeDef, TypeRef or TypeSpec.
mdToken DecodeTypeToken(uint32_t coded);
uint32_t EncodeTypeToken(mdToken token);

bool IsStruct(const Sig& s);    // a value type that isn't a primitive, or a generic parameter
bool IsReference(const Sig& s); // an object
bool IsAddress(const Sig& s);   // a byref or a pointer
int SizeOf(const Sig& s);       // 0 when only the runtime knows
}
