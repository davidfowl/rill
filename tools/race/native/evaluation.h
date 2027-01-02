// Goes through a method's IL as the runtime's own compiler does, to know what
// is on the stack at each instruction, and where locks came from.
#pragma once
#include "il.h"
#include "locks.h"
#include "members.h"

namespace race
{
// Where a value came from, to give locks a name. A name that is wrong is worse
// than none, so everything is forgotten where branches meet.
struct Origin
{
    LockSite::Kind kind = LockSite::Kind::Unknown;
    uint32_t token = 0;
    bool element = false;
};

struct Value
{
    Sig type; // empty if it can't be told
    Origin origin;
};

class Evaluation
{
    const Method& body;
    Members& members;
    const Metadata& metadata;
    std::vector<Sig> locals, arguments;
    bool hasThis;

    std::vector<bool> targets; // of branches, and where handlers start
    std::unordered_map<size_t, std::vector<Value>> stacks; // at those, once known
    std::vector<Value> stack;
    std::vector<Origin> localOrigins;

    Value Pop();
    void Pop(size_t count);
    Sig Local(size_t n) const { return n < locals.size() ? locals[n] : Sig(); }
    Sig Argument(size_t n) const { return n < arguments.size() ? arguments[n] : Sig(); }
    Origin OriginOf(const Instruction& code) const; // of what it leaves on the stack
    void StoreOrigin(const Instruction& code);
    void Step(const Instruction& code);

public:
    Evaluation(const Method& method, const MethodSig& sig, Members& m, const Metadata& data);

    std::span<const Sig> Locals() const { return locals; }

    // In this order, for each instruction but the last.
    void Before(size_t i);
    void After(size_t i);

    // Between the two: what is this far below the top of the stack, or null.
    const Value* Below(size_t depth) const { return depth < stack.size() ? &stack[stack.size() - 1 - depth] : nullptr; }
};
}
