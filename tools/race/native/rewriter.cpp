#include "rewriter.h"

namespace race
{
namespace
{
const Sig kUnknown{ELEMENT_TYPE_VAR}; // of a size that only the runtime knows
const Sig kByte{ELEMENT_TYPE_U1}, kShort{ELEMENT_TYPE_U2};
const void* const kSockets = reinterpret_cast<void*>(2); // a key that isn't an address

constexpr int kExtraStack = 8; // that the code we add needs at most
constexpr size_t kMaxLocals = 65534;

const Sig& OrUnknown(const Sig& type) { return type.empty() ? kUnknown : type; }

// Whether an ordinary write next to an Interlocked update of this is reported.
// Not of references: pools of objects do that on purpose, and lose one at worst.
bool IsNumber(const Sig& byRef)
{
    return byRef.size() == 2 && byRef[0] == ELEMENT_TYPE_BYREF && byRef[1] >= ELEMENT_TYPE_I1 && byRef[1] <= ELEMENT_TYPE_R8;
}
}

Rewriter::Rewriter(ModuleContext& context, mdMethodDef m, const MethodInfo& i, const MethodSig& s, Method& b, const Aspects& aspects)
    : module(context.module), settings(context.settings), totals(context.totals), members(context.members), hooks(context.hooks), method(m), info(i),
      sig(s), body(b), follow(aspects), values(b, s, context.members, context.module.metadata), firstAdded(static_cast<int>(values.Locals().size()))
{
}

std::optional<Bytes> Rewriter::Run()
{
    for (size_t i = 0; i + 1 < body.code.size(); i++)
    {
        values.Before(i);
        inUse.assign(added.size(), false);
        Visit(i);
        values.After(i);
    }
    if (follow.edge) AddEdge(*follow.edge);
    if (follow.synchronized) Synchronized();
    if (follow.initializer)
        for (size_t i = 0; i + 1 < body.code.size(); i++)
            if (body.code[i].op == CEE_RET) Call(Ahead(i), HookStaticsReady);
    if (!changed) return {};
    NoTailCalls();
    return Write();
}

std::optional<Bytes> Rewriter::Write()
{
    if (!added.empty())
    {
        size_t count = firstAdded + added.size();
        if (count > kMaxLocals)
        {
            totals.failed++;
            return {};
        }
        // The old signature is kept as it is, modifiers and pins included.
        Bytes s{IMAGE_CEE_CS_CALLCONV_LOCAL_SIG};
        AppendCompressed(s, static_cast<uint32_t>(count));
        if (body.locals)
        {
            Reader old(module.metadata.Signature(body.locals));
            old.Byte(); // says that it is one
            uint32_t were = Reader(old).Compressed();
            Reader types = old;
            types.Compressed();
            ByteSpan all = types.Rest();
            // To the end of the last one: a damaged file can have more after it.
            if (ReadTypes(old).size() != were || !old.Good() || were != static_cast<uint32_t>(firstAdded))
            {
                totals.failed++;
                return {};
            }
            ByteSpan kept = all.first(all.size() - old.Rest().size());
            s.append(kept.data(), kept.size());
        }
        for (const Sig& type : added) s += type;
        body.locals = module.metadata.AddSignature(s);
    }
    body.maxStack = static_cast<uint16_t>(std::min(body.maxStack + kExtraStack, 0xFFFF));
    return body.Write();
}

int Rewriter::NewLocal(const Sig& type)
{
    added.push_back(type);
    inUse.push_back(true);
    return firstAdded + static_cast<int>(added.size()) - 1;
}

int Rewriter::Temporary(const Sig& type)
{
    for (size_t i = 0; i < added.size(); i++)
        if (!inUse[i] && added[i] == type)
        {
            inUse[i] = true;
            return firstAdded + static_cast<int>(i);
        }
    return NewLocal(type);
}

Instruction& Rewriter::Start(size_t i)
{
    while (i > 0 && Info(body.code[i - 1].op).flow == Flow::Meta) i--;
    return body.code[i];
}

bool Rewriter::HasPrefix(size_t i, uint16_t prefix) const
{
    while (i > 0 && Info(body.code[i - 1].op).flow == Flow::Meta)
        if (body.code[--i].op == prefix) return true;
    return false;
}

const Site* Rewriter::NewSite(uint32_t offset, mdToken member, int size, bool write, bool atomic, bool reference)
{
    return &module.sites.emplace_back(Site{&module, method, offset, member, static_cast<uint16_t>(size), write, atomic, reference});
}

// A tail call has to be followed by ret and can't be in a try, so one that
// got code after it becomes an ordinary call.
void Rewriter::NoTailCalls()
{
    for (size_t i = 0; i + 2 < body.code.size(); i++)
    {
        if (body.code[i].op != CEE_TAILCALL) continue;
        size_t call = i + 1;
        while (call + 2 < body.code.size() && Info(body.code[call].op).flow == Flow::Meta) call++;
        if (!follow.synchronized && body.code[call].after.empty() && body.code[call + 1].before.empty()) continue;
        // Its place among the prefixes can't be left empty, but the first one can.
        size_t first = i;
        for (; first > 0 && Info(body.code[first - 1].op).flow == Flow::Meta; first--)
        {
            body.code[first].op = body.code[first - 1].op;
            body.code[first].operand = body.code[first - 1].operand;
        }
        body.code[first].op = CEE_NOP;
        body.code[first].operand = 0;
    }
}

// --------------------------------------------------------- one instruction --

void Rewriter::Visit(size_t i)
{
    Instruction& code = body.code[i];
    uint32_t token = code.Token();
    switch (code.op)
    {
    case CEE_LDFLD: return LoadField(i, token);
    case CEE_STFLD: return StoreField(i, token);
    case CEE_LDSFLD: return LoadStatic(i, token);
    case CEE_LDSFLDA:
        if (follow.statics && !members.GetField(token).threadStatic) Call(code.after, HookStatics);
        return;
    case CEE_STSFLD: return StoreStatic(i, token);
    case CEE_LDIND_I1: case CEE_LDIND_U1: return Load(i, kByte);
    case CEE_LDIND_I2: case CEE_LDIND_U2: return Load(i, kShort);
    case CEE_LDIND_I4: case CEE_LDIND_U4: case CEE_LDIND_R4: return Load(i, kInt32);
    case CEE_LDIND_I8: case CEE_LDIND_R8: case CEE_LDIND_I: return Load(i, kInt64);
    case CEE_LDIND_REF: return Load(i, kObject);
    case CEE_LDOBJ: return Load(i, members.GetType(token), token);
    case CEE_STIND_I1: return Store(i, kInt32, kByte);
    case CEE_STIND_I2: return Store(i, kInt32, kShort);
    case CEE_STIND_I4: return Store(i, kInt32, kInt32);
    case CEE_STIND_I8: return Store(i, kInt64, kInt64);
    case CEE_STIND_I: return Store(i, kNativeInt, kInt64);
    case CEE_STIND_R4: return Store(i, kSingle, kInt32);
    case CEE_STIND_R8: return Store(i, kDouble, kInt64);
    case CEE_STIND_REF: return Store(i, kObject, kInt64);
    case CEE_STOBJ: { Sig type = TypeOfValue(token); return Store(i, type, type, token); }
    case CEE_INITOBJ:
        if (!follow.memory) return;
        Emit(Ahead(i), CEE_DUP);
        return Access(Ahead(i), i, OrUnknown(members.GetType(token)), token, 0, true);
    case CEE_CPOBJ: return CopyObject(i, token);
    case CEE_CPBLK: return Block(i, true);
    case CEE_INITBLK: return Block(i, false);
    case CEE_LDELEM_I1: case CEE_LDELEM_U1: return LoadElement(i, kByte);
    case CEE_LDELEM_I2: case CEE_LDELEM_U2: return LoadElement(i, kShort);
    case CEE_LDELEM_I4: case CEE_LDELEM_U4: case CEE_LDELEM_R4: return LoadElement(i, kInt32);
    case CEE_LDELEM_I8: case CEE_LDELEM_R8: case CEE_LDELEM_I: return LoadElement(i, kInt64);
    case CEE_LDELEM_REF: return LoadElement(i, kObject);
    case CEE_LDELEM: return LoadElement(i, members.GetType(token), token);
    case CEE_STELEM_I1: return StoreElement(i, kInt32, kByte);
    case CEE_STELEM_I2: return StoreElement(i, kInt32, kShort);
    case CEE_STELEM_I4: return StoreElement(i, kInt32, kInt32);
    case CEE_STELEM_I8: return StoreElement(i, kInt64, kInt64);
    case CEE_STELEM_I: return StoreElement(i, kNativeInt, kInt64);
    case CEE_STELEM_R4: return StoreElement(i, kSingle, kInt32);
    case CEE_STELEM_R8: return StoreElement(i, kDouble, kInt64);
    case CEE_STELEM_REF: return StoreElement(i, kObject, kObject);
    case CEE_STELEM: { Sig type = TypeOfValue(token); return StoreElement(i, type, type, token); }
    case CEE_CALL: case CEE_CALLVIRT: return VisitCall(i, token);
#ifdef _WIN32
    // Parts of Winsock have no name to call them by. This could be one.
    case CEE_CALLI:
    {
        if (!follow.atomics || !settings.sockets) return;
        int convention = Reader(module.metadata.Signature(token)).Byte() & IMAGE_CEE_CS_CALLCONV_MASK;
        if ((convention >= IMAGE_CEE_CS_CALLCONV_C && convention <= IMAGE_CEE_CS_CALLCONV_FASTCALL) ||
            convention == IMAGE_CEE_CS_CALLCONV_UNMANAGED) SystemCall(i, kBoth);
        return;
    }
#endif
    }
}

// Of what an instruction with this type stores.
Sig Rewriter::TypeOfValue(mdToken token) const
{
    const Sig& type = members.GetType(token);
    if (type.empty() && TypeOnTop() && IsStruct(*TypeOnTop())) return *TypeOnTop();
    return type;
}

void Rewriter::Access(Bytes& to, size_t i, const Sig& type, mdToken token, mdToken member, bool write)
{
    int size = SizeOf(type);
    EmitConstant(to, NewSite(body.code[i].offset, member, size, write, false, IsReference(type)));
    totals.sites++;
    if (size) return Call<Arg::Address, Arg::Word>(to, write ? HookWrite : HookRead);
    EmitToken(to, CEE_SIZEOF, token ? token : members.TokenOf(type));
    Call<Arg::Address, Arg::Word, Arg::Int>(to, write ? HookWriteSized : HookReadSized);
}

// The address is on the stack. It's kept for the hook after the read.
void Rewriter::AcquireAfter(size_t i, bool reference)
{
    int address = Temporary(kAddress);
    EmitVariable(Ahead(i), CEE_STLOC, address);
    Bytes& after = body.code[i].after;
    EmitVariable(after, CEE_LDLOC, address);
    Call<Arg::Address>(after, reference ? HookAcquireReference : HookAcquire);
    totals.atomics++;
}

void Rewriter::ReleaseBefore(Bytes& to)
{
    Call<Arg::Address>(to, HookRelease);
    totals.atomics++;
}

// ----------------------------------------------------------------- fields --

bool Rewriter::IsIgnored(const Field& f) const
{
    // Written once by a constructor.
    if (f.readonly || f.threadStatic || f.type.empty()) return true;
    // What the compiler generates: cached delegates, which it sets without
    // a lock on purpose, and the state of async methods.
    if (f.name.size() > 2 && f.name[0] == '<' && (f.name[1] == '>' || (f.name[1] >= '0' && f.name[1] <= '9'))) return true;
    // Collections create these on demand, and either of two will do.
    return module.framework && (f.name == "_keys" || f.name == "_values" || f.name == "_syncRoot" || f.name == "_keyList" || f.name == "_valueList");
}

// Before .NET 11, what channels and ManualResetValueTaskSourceCore wait on has
// ordinary fields to say that the result is there. That's a race, strictly,
// but .NET's own and in every use of them.
bool Rewriter::IsCompletion(const Field& f) const
{
    return follow.atomics && follow.completion && (f.name == "_continuation" || f.name == "_completed");
}

void Rewriter::LoadField(size_t i, mdToken token)
{
    const Field& f = members.GetField(token);
    bool isVolatile = IsVolatile(i) || IsCompletion(f);
    if (!isVolatile && (!follow.memory || IsIgnored(f))) return;
    const Sig* from = TypeOnTop();
    if (!from || from->empty())
    {
        totals.skipped++;
        return;
    }
    if (IsStruct(*from)) return; // reading that was the memory access
    Bytes& to = Ahead(i);
    Emit(to, CEE_DUP);
    EmitToken(to, CEE_LDFLDA, token);
    if (isVolatile) AcquireAfter(i, IsReference(f.type));
    else Access(to, i, f.type, 0, token, false);
}

void Rewriter::StoreField(size_t i, mdToken token)
{
    const Field& f = members.GetField(token);
    bool isVolatile = IsVolatile(i) || IsCompletion(f);
    if (!isVolatile && (!follow.memory || IsIgnored(f))) return;
    if (f.type.empty())
    {
        totals.skipped++;
        return;
    }
    Bytes& to = Ahead(i);
    int value = Temporary(f.type);
    EmitVariable(to, CEE_STLOC, value);
    Emit(to, CEE_DUP);
    EmitToken(to, CEE_LDFLDA, token);
    if (isVolatile) ReleaseBefore(to);
    else Access(to, i, f.type, 0, token, true);
    EmitVariable(to, CEE_LDLOC, value);
}

void Rewriter::LoadStatic(size_t i, mdToken token)
{
    const Field& f = members.GetField(token);
    bool isVolatile = IsVolatile(i);
    if (isVolatile)
    {
        EmitToken(Ahead(i), CEE_LDSFLDA, token);
        AcquireAfter(i, IsReference(f.type));
    }
    if (!follow.memory || !follow.statics || f.threadStatic) return;
    if (isVolatile || IsIgnored(f)) return Call(body.code[i].after, HookStatics);
    Bytes& to = Ahead(i);
    EmitToken(to, CEE_LDSFLDA, token);
    Call(to, HookStatics);
    Access(to, i, f.type, 0, token, false);
}

void Rewriter::StoreStatic(size_t i, mdToken token)
{
    const Field& f = members.GetField(token);
    Bytes& to = Ahead(i);
    if (IsVolatile(i))
    {
        EmitToken(to, CEE_LDSFLDA, token);
        return ReleaseBefore(to);
    }
    if (!follow.memory || !follow.statics || IsIgnored(f)) return;
    EmitToken(to, CEE_LDSFLDA, token);
    Call(to, HookStatics);
    Access(to, i, f.type, 0, token, true);
}

// ------------------------------------------------- pointers and elements --

void Rewriter::Load(size_t i, const Sig& type, mdToken token)
{
    bool isVolatile = IsVolatile(i);
    if (!isVolatile && !follow.memory) return;
    Bytes& to = Ahead(i);
    Emit(to, CEE_DUP);
    if (isVolatile) AcquireAfter(i, IsReference(type));
    else Access(to, i, OrUnknown(type), token, 0, false);
}

void Rewriter::Store(size_t i, const Sig& onStack, const Sig& type, mdToken token)
{
    bool isVolatile = IsVolatile(i);
    if (!isVolatile && !follow.memory) return;
    if (type.empty())
    {
        totals.skipped++;
        return;
    }
    Bytes& to = Ahead(i);
    int value = Temporary(onStack);
    EmitVariable(to, CEE_STLOC, value);
    Emit(to, CEE_DUP);
    if (isVolatile) ReleaseBefore(to);
    else Access(to, i, type, token, 0, true);
    EmitVariable(to, CEE_LDLOC, value);
}

// `readonly.` only matters for arrays of objects, which would otherwise
// have to be of exactly this type.
void Rewriter::ElementAddress(Bytes& to, const Sig& type, mdToken token)
{
    Emit(to, CEE_READONLY);
    EmitToken(to, CEE_LDELEMA, token ? token : members.TokenOf(type));
}

void Rewriter::LoadElement(size_t i, const Sig& type, mdToken token)
{
    if (!follow.memory) return;
    Bytes& to = Ahead(i);
    int index = Temporary(kNativeInt);
    EmitVariable(to, CEE_STLOC, index);
    Emit(to, CEE_DUP);
    EmitVariable(to, CEE_LDLOC, index);
    ElementAddress(to, type, token);
    Access(to, i, OrUnknown(type), token, 0, false);
    EmitVariable(to, CEE_LDLOC, index);
}

void Rewriter::StoreElement(size_t i, const Sig& onStack, const Sig& type, mdToken token)
{
    if (!follow.memory) return;
    if (type.empty())
    {
        totals.skipped++;
        return;
    }
    Bytes& to = Ahead(i);
    int value = Temporary(onStack);
    int index = Temporary(kNativeInt);
    EmitVariable(to, CEE_STLOC, value);
    EmitVariable(to, CEE_STLOC, index);
    Emit(to, CEE_DUP);
    EmitVariable(to, CEE_LDLOC, index);
    ElementAddress(to, type, token);
    Access(to, i, type, token, 0, true);
    EmitVariable(to, CEE_LDLOC, index);
    EmitVariable(to, CEE_LDLOC, value);
}

void Rewriter::CopyObject(size_t i, mdToken token)
{
    if (!follow.memory) return;
    const Sig& type = OrUnknown(members.GetType(token));
    Bytes& to = Ahead(i);
    int from = Temporary(kAddress);
    EmitVariable(to, CEE_STLOC, from);
    Emit(to, CEE_DUP);
    Access(to, i, type, token, 0, true);
    EmitVariable(to, CEE_LDLOC, from);
    Access(to, i, type, token, 0, false);
    EmitVariable(to, CEE_LDLOC, from);
}

void Rewriter::Block(size_t i, bool copy)
{
    if (!follow.memory) return;
    Bytes& to = Ahead(i);
    int size = Temporary(kInt32), second = Temporary(copy ? kAddress : kInt32);
    EmitVariable(to, CEE_STLOC, size);
    EmitVariable(to, CEE_STLOC, second);
    Emit(to, CEE_DUP);
    if (copy) EmitVariable(to, CEE_LDLOC, second);
    EmitVariable(to, CEE_LDLOC, size);
    Emit(to, CEE_CONV_U);
    EmitConstant(to, NewSite(body.code[i].offset, 0, 0, true));
    if (copy) Call<Arg::Address, Arg::Address, Arg::Word, Arg::Word>(to, HookCopy);
    else Call<Arg::Address, Arg::Word, Arg::Word>(to, HookFill);
    EmitVariable(to, CEE_LDLOC, second);
    EmitVariable(to, CEE_LDLOC, size);
    totals.sites++;
}

// ------------------------------------------------------------------ calls --

void Rewriter::VisitCall(size_t i, mdToken token)
{
    const Callee& c = members.GetCallee(token);
    if (settings.locks && !module.framework)
    {
        if (c.locks && !(follow.suspends && c.async)) NameLock(i, c);
        if (c.suspends) Call(Ahead(i), HookSuspending);
    }
    // Everywhere, as if it were in the method that is called.
    if (c.edge) return AroundCall(i, c);
    if (!follow.atomics) return;
    if (c.io & kBoth && settings.sockets) SystemCall(i, c.io);

    const std::vector<Sig>& parameters = c.sig.parameters;
    bool signals = c.io & kSignals && !parameters.empty() && parameters[0] == kNativeInt;
    bool loads = c.atomic == Atomic::Load || c.atomic == Atomic::Exchange, stores = c.atomic == Atomic::Store || c.atomic == Atomic::Exchange;
    if (!loads && !stores && !signals) return;

    // All but the address or handle are out of the way for a while.
    Bytes& to = Ahead(i);
    std::vector<int> rest;
    for (const Sig& type : std::span(parameters).subspan(1) | std::views::reverse)
    {
        rest.push_back(Temporary(type));
        EmitVariable(to, CEE_STLOC, rest.back());
    }
    Emit(to, CEE_DUP);
    if (signals) Call<Arg::Address>(to, HookRelease);
    if (loads && stores && follow.memory && IsNumber(parameters[0]))
    {
        Emit(to, CEE_DUP);
        EmitConstant(to, NewSite(body.code[i].offset, 0, SizeOf(parameters[0].substr(1)), false, true));
        Call<Arg::Address, Arg::Word>(to, HookRead);
        totals.sites++;
    }
    if (loads && stores) Emit(to, CEE_DUP);
    if (stores) ReleaseBefore(to);
    if (loads) AcquireAfter(i, !IsNumber(parameters[0]));
    for (int local : rest | std::views::reverse) EmitVariable(to, CEE_LDLOC, local);
}

// As in Go: what is sent before is seen by who receives after.
void Rewriter::SystemCall(size_t i, int io)
{
    if (io & kSends)
    {
        EmitConstant(Ahead(i), kSockets);
        Call<Arg::Address>(Ahead(i), HookRelease);
    }
    if (io & kReceives)
    {
        EmitConstant(body.code[i].after, kSockets);
        Call<Arg::Address>(body.code[i].after, HookAcquire);
    }
}

// Tells the hooks in the method that is called where its lock came from.
void Rewriter::NameLock(size_t i, const Callee& c)
{
    size_t arguments = c.sig.parameters.size() + c.sig.HasThis();
    const Value* lock = arguments ? values.Below(arguments - 1) : nullptr; // the first
    if (!c.known || !lock) return;
    const Origin& from = lock->origin;
    Bytes& to = Ahead(i);
    EmitConstant(to, &module.lockSites.emplace_back(LockSite{&module, method, body.code[i].offset, from.kind, from.token, from.element}));
    Call<Arg::Word>(to, HookLockSite);
}
}
