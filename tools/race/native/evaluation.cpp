#include "evaluation.h"

namespace race
{
Evaluation::Evaluation(const Method& method, const MethodSig& sig, Members& m, const Metadata& data)
    : body(method), members(m), metadata(data), hasThis(sig.HasThis()), targets(method.code.size())
{
    if (body.locals) locals = ReadLocalsSig(metadata.Signature(body.locals));
    localOrigins.resize(locals.size());
    if (hasThis) arguments.push_back(kObject);
    arguments.insert(arguments.end(), sig.parameters.begin(), sig.parameters.end());

    for (const Instruction& code : body.code)
    {
        if (IsBranch(code.op)) targets[code.operand] = true;
        for (int t : code.targets) targets[t] = true;
    }
    const std::vector<Value> exception{{kObject, {}}};
    for (const Clause& c : body.clauses)
    {
        targets[c.handlerStart] = true;
        if (!(c.flags & (COR_ILEXCEPTION_CLAUSE_FINALLY | COR_ILEXCEPTION_CLAUSE_FAULT))) stacks[c.handlerStart] = exception;
        if (c.flags & COR_ILEXCEPTION_CLAUSE_FILTER) targets[c.token] = true, stacks[c.token] = exception;
    }
}

void Evaluation::Before(size_t i)
{
    if (auto known = stacks.find(i); known != stacks.end()) stack = known->second;
    if (!targets[i]) return;
    for (Value& v : stack) v.origin = {};
    std::ranges::fill(localOrigins, Origin());
}

void Evaluation::After(size_t i)
{
    const Instruction& code = body.code[i];
    StoreOrigin(code);
    Step(code);
    if (IsBranch(code.op) && code.op != CEE_LEAVE) stacks.try_emplace(code.operand, stack);
    for (int t : code.targets) stacks.try_emplace(t, stack);
    Flow flow = Info(code.op).flow;
    if (flow == Flow::Branch || flow == Flow::Return || flow == Flow::Throw) stack.clear();
}

Value Evaluation::Pop()
{
    if (stack.empty()) return {};
    Value v = std::move(stack.back());
    stack.pop_back();
    return v;
}

void Evaluation::Pop(size_t count) { stack.resize(stack.size() - std::min(count, stack.size())); }

Origin Evaluation::OriginOf(const Instruction& code) const
{
    using Kind = LockSite::Kind;
    uint32_t token = code.Token();
    auto below = [&](size_t n) { return Below(n) ? Below(n)->origin : Origin(); };
    auto argument = [&](uint32_t n) { return n == 0 && hasThis ? Origin{Kind::This} : Origin{Kind::Parameter, n + !hasThis}; };
    auto local = [&](uint32_t n) { return n < localOrigins.size() && localOrigins[n].kind != Kind::Unknown ? localOrigins[n] : Origin{Kind::Local, n}; };
    switch (code.op)
    {
    case CEE_LDARG_0: case CEE_LDARG_1: case CEE_LDARG_2: case CEE_LDARG_3: return argument(code.op - CEE_LDARG_0);
    case CEE_LDARG_S: case CEE_LDARG: return argument(token);
    case CEE_LDLOC_0: case CEE_LDLOC_1: case CEE_LDLOC_2: case CEE_LDLOC_3: return local(code.op - CEE_LDLOC_0);
    case CEE_LDLOC_S: case CEE_LDLOC: return local(token);
    case CEE_LDFLD: case CEE_LDSFLD: return {Kind::Field, token};
    case CEE_LDTOKEN: return TypeFromToken(token) == mdtTypeDef || TypeFromToken(token) == mdtTypeRef ? Origin{Kind::Type, token} : Origin();
    case CEE_LDELEM_REF: case CEE_LDELEM:
    {
        Origin array = below(1);
        if (array.element || array.kind == Kind::Unknown) return {};
        array.element = true;
        return array;
    }
    case CEE_DUP: case CEE_CASTCLASS: return below(0);
    case CEE_CALL: case CEE_CALLVIRT:
    {
        const Callee& c = members.GetCallee(token);
        if (c.typeObject) return below(0);
        if (!c.known || !c.sig.parameters.empty() || TypeFromToken(token) == mdtMethodSpec) return {};
        return {Kind::Result, token};
    }
    }
    return {};
}

void Evaluation::StoreOrigin(const Instruction& code)
{
    size_t n;
    bool store = true;
    switch (code.op)
    {
    case CEE_STLOC_0: case CEE_STLOC_1: case CEE_STLOC_2: case CEE_STLOC_3: n = code.op - CEE_STLOC_0; break;
    case CEE_STLOC_S: case CEE_STLOC: n = code.operand; break;
    case CEE_LDLOCA_S: case CEE_LDLOCA: n = code.operand, store = false; break; // could be written anywhere
    default: return;
    }
    if (n < localOrigins.size()) localOrigins[n] = store && !stack.empty() ? stack.back().origin : Origin();
}

void Evaluation::Step(const Instruction& code)
{
    uint32_t token = code.Token();
    auto push = [&, origin = OriginOf(code)](const Sig& type) { stack.push_back({type, origin}); };
    switch (code.op)
    {
    case CEE_LDLOC_0: case CEE_LDLOC_1: case CEE_LDLOC_2: case CEE_LDLOC_3: return push(Local(code.op - CEE_LDLOC_0));
    case CEE_LDLOC_S: case CEE_LDLOC: return push(Local(token));
    case CEE_LDARG_0: case CEE_LDARG_1: case CEE_LDARG_2: case CEE_LDARG_3: return push(Argument(code.op - CEE_LDARG_0));
    case CEE_LDARG_S: case CEE_LDARG: return push(Argument(token));
    case CEE_LDARGA: case CEE_LDARGA_S: case CEE_LDLOCA: case CEE_LDLOCA_S: case CEE_LDSFLDA: return push(kAddress);
    case CEE_LDFLDA: case CEE_UNBOX: Pop(1); return push(kAddress);
    case CEE_LDELEMA: Pop(2); return push(kAddress);
    case CEE_DUP: return push(stack.empty() ? Sig() : stack.back().type);
    case CEE_LDFLD: Pop(1); return push(members.GetField(token).type);
    case CEE_LDSFLD: return push(members.GetField(token).type);
    case CEE_LDOBJ: case CEE_UNBOX_ANY: Pop(1); return push(members.GetType(token));
    case CEE_LDELEM: Pop(2); return push(members.GetType(token));
    case CEE_ADD: case CEE_SUB: case CEE_MUL: case CEE_DIV: case CEE_DIV_UN: case CEE_REM: case CEE_REM_UN: case CEE_AND: case CEE_OR:
    case CEE_XOR: case CEE_ADD_OVF: case CEE_ADD_OVF_UN: case CEE_SUB_OVF: case CEE_SUB_OVF_UN: case CEE_MUL_OVF: case CEE_MUL_OVF_UN:
    {
        Sig b = Pop().type, a = Pop().type;
        return push(IsAddress(b) ? b : a);
    }
    case CEE_SHL: case CEE_SHR: case CEE_SHR_UN: Pop(1); return;
    case CEE_NEG: case CEE_NOT: case CEE_CKFINITE: return;
    case CEE_CALL: case CEE_CALLVIRT:
    {
        const Callee& c = members.GetCallee(token);
        Pop(c.sig.parameters.size() + c.sig.HasThis());
        if (c.sig.Returns()) push(c.sig.result);
        return;
    }
    case CEE_NEWOBJ: Pop(members.GetCallee(token).sig.parameters.size()); return push(members.TypeOfNew(token));
    case CEE_CALLI:
    {
        Pop(1);
        auto sig = ReadMethodSig(metadata.Signature(token));
        if (!sig) return;
        Pop(sig->parameters.size() + sig->HasThis());
        if (sig->Returns()) push(sig->result);
        return;
    }
    case CEE_RET: case CEE_LEAVE: case CEE_ENDFINALLY: case CEE_ENDFILTER: case CEE_JMP: case CEE_THROW: case CEE_RETHROW: stack.clear(); return;
    case CEE_LDTOKEN: case CEE_ARGLIST: return push({});
    case CEE_MKREFANY: case CEE_REFANYTYPE: Pop(1); return push({});
    }
    Pop(Info(code.op).pops);
    switch (Info(code.op).push)
    {
    case Push::Nothing: return;
    case Push::Unknown: return push({});
    case Push::Int: return push(kNativeInt);
    case Push::Object: return push(kObject);
    case Push::Int64: return push(kInt64);
    case Push::Single: return push(kSingle);
    case Push::Double: return push(kDouble);
    }
}
}
