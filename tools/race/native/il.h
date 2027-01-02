// Reading and writing the bodies of methods.
#pragma once
#include "bytes.h"

#include "cor.h"

namespace race
{
enum Op : uint16_t // two byte opcodes are 0x100 + the second byte
{
#define OPDEF(c, s, pop, push, args, type, l, s1, s2, flow) c,
#include "opcode.def"
#undef OPDEF
    kOpCount
};

struct Instruction
{
    uint16_t op = 0;
    uint32_t offset = 0;      // in the original body
    uint64_t operand = 0;     // for a branch, the index of its target
    std::vector<int> targets; // of a switch
    Bytes before, after;      // code to add around it
    uint32_t newOffset = 0;

    uint32_t Token() const { return static_cast<uint32_t>(operand); }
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

    // Nothing if it makes no sense, which some tools that hide code do on purpose.
    static std::optional<Method> Read(ByteSpan body);
    // The new body, header included, with every branch in its long form.
    Bytes Write();

private:
    bool ReadCode(Reader from);
    bool FindTargets();
    bool ReadClauses(Reader from);
    int IndexOf(uint32_t offset) const; // -1 if no instruction is there
};

enum class Flow : uint8_t { Next, Branch, CondBranch, Call, Return, Throw, Meta, Break, Phi };
enum class Operand : uint8_t { None, I1, I2, I4, I8, Branch1, Branch4, Switch };
enum class Push : uint8_t { Nothing, Unknown, Int, Object, Int64, Single, Double };

struct OpInfo
{
    uint8_t pops; // that are always the same
    Push push;
    Operand operand;
    Flow flow;
};
const OpInfo& Info(uint16_t op);
int OperandSize(Operand o); // in bytes, without the targets of a switch
bool IsBranch(uint16_t op); // one with a single target

uint16_t ReadOp(Reader& from); // kOpCount if it isn't one
void AppendOp(Bytes& to, uint16_t op);

// The code after a method's header. Nothing if it isn't all there.
struct CodeSpan
{
    ByteSpan code;
    size_t end; // in the body
    bool fat;   // with a header of 12 bytes or more
};
std::optional<CodeSpan> CodeOf(ByteSpan body);
}
