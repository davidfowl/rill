// Reading and writing method bodies and signatures.
#pragma once
#include "standard.h"

#include "cor.h"
#include "corprof.h"

namespace race
{
// The standard library only promises strings of characters.
struct ByteTraits
{
    using char_type = uint8_t;
    using int_type = int;
    using off_type = std::streamoff;
    using pos_type = std::streampos;
    using state_type = std::mbstate_t;
    using comparison_category = std::strong_ordering;
    static constexpr void assign(uint8_t& to, const uint8_t& from) { to = from; }
    static uint8_t* assign(uint8_t* to, size_t n, uint8_t b) { return n ? static_cast<uint8_t*>(memset(to, b, n)) : to; }
    static constexpr bool eq(uint8_t a, uint8_t b) { return a == b; }
    static constexpr bool lt(uint8_t a, uint8_t b) { return a < b; }
    static int compare(const uint8_t* a, const uint8_t* b, size_t n) { return n ? memcmp(a, b, n) : 0; }
    static size_t length(const uint8_t* s) { return strlen(reinterpret_cast<const char*>(s)); }
    static const uint8_t* find(const uint8_t* s, size_t n, const uint8_t& b) { return n ? static_cast<const uint8_t*>(memchr(s, b, n)) : nullptr; }
    static uint8_t* move(uint8_t* to, const uint8_t* from, size_t n) { return n ? static_cast<uint8_t*>(memmove(to, from, n)) : to; }
    static uint8_t* copy(uint8_t* to, const uint8_t* from, size_t n) { return n ? static_cast<uint8_t*>(memcpy(to, from, n)) : to; }
    static constexpr int to_int_type(uint8_t b) { return b; }
    static constexpr uint8_t to_char_type(int i) { return static_cast<uint8_t>(i); }
    static constexpr bool eq_int_type(int a, int b) { return a == b; }
    static constexpr int eof() { return -1; }
    static constexpr int not_eof(int i) { return i == -1 ? 0 : i; }
};
using Bytes = std::basic_string<uint8_t, ByteTraits>;

enum Op : uint16_t // two byte opcodes are 0x100 + the second byte
{
#define OPDEF(c, s, pop, push, args, type, l, s1, s2, flow) c,
#include "opcode.def"
#undef OPDEF
    kOpCount
};

struct Instruction
{
    uint16_t op;
    uint32_t offset;          // in the original body
    uint64_t operand = 0;     // for a branch, the index of its target
    std::vector<int> targets; // of a switch
    Bytes before, after;      // code to add around it
    uint32_t newOffset = 0;
};

struct Clause
{
    uint32_t flags;
    int tryStart, tryEnd, handlerStart, handlerEnd; // instruction indexes
    uint32_t token;                                 // or the index of the filter
};

struct Method
{
    uint16_t maxStack = 8;
    bool initLocals = false;
    mdToken locals = 0;
    std::vector<Instruction> code; // ends with one that stands for the end
    std::vector<Clause> clauses;
    Bytes entry; // code to run once, even if a loop goes back to the first instruction

    // False if it makes no sense, which some tools that hide code do on purpose.
    bool Read(const uint8_t* body, size_t length);
    // The new body, header included, with every branch in its long form.
    Bytes Write();

private:
    int IndexOf(uint32_t offset) const;
};

enum class Flow : uint8_t { Next, Branch, CondBranch, Call, Return, Throw, Meta, Break, Phi };
enum class Operand : uint8_t { None, I1, I2, I4, I8, Branch1, Branch4, Switch };

struct OpInfo
{
    const char* pop;
    const char* push;
    Operand operand;
    Flow flow;
};
const OpInfo& Info(uint16_t op);
// The code after a method's header. Null if it isn't all there.
const uint8_t* CodeOf(const uint8_t* body, size_t length, uint32_t& size);
int OperandSize(Operand o); // in bytes, without the targets of a switch

void Append16(Bytes& to, uint16_t value);
void Append32(Bytes& to, uint32_t value);
void Append64(Bytes& to, uint64_t value);
void AppendOp(Bytes& to, uint16_t op);
void AppendCompressed(Bytes& to, uint32_t value);

// ------------------------------------------------------------- signatures --

using Sig = Bytes; // the signature of one type

uint32_t ReadCompressed(const uint8_t*& at);
void SkipType(const uint8_t*& at);
// Copies a type without its modifiers, with generic parameters filled in.
void CopyType(const uint8_t*& at, Bytes& to, const std::vector<Sig>* type, const std::vector<Sig>* method);

struct MethodSig
{
    uint8_t convention;
    uint32_t generic = 0;
    Sig result;
    std::vector<Sig> parameters; // without `this`
    bool HasThis() const { return convention & 0x20; }
};
bool ReadMethodSig(const uint8_t* at, size_t size, MethodSig& to, const std::vector<Sig>* type, const std::vector<Sig>* method);

bool IsStruct(const Sig& s);    // a value type that isn't a primitive, or a generic parameter
bool IsReference(const Sig& s); // an object
bool IsAddress(const Sig& s);   // a byref or a pointer
int SizeOf(const Sig& s);       // 0 when only the runtime knows
}
