#include "rewriter.h"

namespace race
{
namespace
{
extern "C" void HookAcquireThrough(void** p) { HookAcquire(*p); }

const void* const kFreedMemory = reinterpret_cast<void*>(1); // a key that isn't an address
}

void Rewriter::AddEdge(const Edge& edge)
{
    Bytes entry;
    EdgeCode(entry, edge.entry, sig);
    body.entry = entry + body.entry;
    for (size_t i = 0; i + 1 < body.code.size(); i++)
        if (body.code[i].op == CEE_RET) EdgeCode(Ahead(i), edge.exit, sig);
}

void Rewriter::AroundCall(size_t i, const Callee& c)
{
    std::vector<int> arguments;
    if (c.sig.HasThis()) arguments.push_back(Temporary(kObject));
    for (const Sig& type : c.sig.parameters) arguments.push_back(Temporary(type));
    Bytes& to = Ahead(i);
    for (int a : arguments | std::views::reverse) EmitVariable(to, CEE_STLOC, a);
    EdgeCode(to, c.edge->entry, c.sig, &arguments);
    for (int a : arguments) EmitVariable(to, CEE_LDLOC, a);
    EdgeCode(body.code[i].after, c.edge->exit, c.sig, &arguments);
}

// Before .NET 10, the runtime takes the lock of a synchronized method where
// no IL shows it. So this wraps the method in a try and finally of its own.
// For a static method the lock is the type's. Only the order is followed
// then, and not the order with a lock on typeof.
void Rewriter::Synchronized()
{
    auto code = [&](Bytes& to, bool enter)
    {
        if (!IsMdStatic(info.attributes)) return EdgeCode(to, enter ? "La0K" : "Ur0", sig);
        EmitConstant(to, &module.typeLocks[info.type]);
        Call<Arg::Address>(to, enter ? HookAcquire : HookRelease);
    };
    int end = static_cast<int>(body.code.size()) - 1;
    std::optional<int> result;
    if (sig.Returns()) result = NewLocal(sig.result);
    for (Instruction& i : std::span(body.code).first(end))
    {
        if (i.op != CEE_RET) continue;
        if (result) EmitVariable(i.before, CEE_STLOC, *result);
        i.op = CEE_LEAVE;
        i.operand = end + 1;
    }
    Bytes enter;
    code(enter, true);
    body.entry = enter + body.entry;
    Instruction last = body.code.back(), finally = last, leave = last;
    finally.op = CEE_ENDFINALLY;
    code(finally.before, false);
    leave.op = CEE_RET;
    if (result) EmitVariable(leave.before, CEE_LDLOC, *result);
    body.code.back() = std::move(finally);
    body.code.push_back(std::move(leave));
    body.code.push_back(std::move(last));
    body.clauses.push_back({COR_ILEXCEPTION_CLAUSE_FINALLY, 0, end, end, end + 1, 0});
    changed = true;
}

// For a Task<bool> on the stack: adds whether it is over and its result is true.
void Rewriter::Succeeded(Bytes& to)
{
    Metadata& metadata = module.metadata;
    const Sig overSig{IMAGE_CEE_CS_CALLCONV_HASTHIS, 0, ELEMENT_TYPE_BOOLEAN}, resultSig{IMAGE_CEE_CS_CALLCONV_HASTHIS, 0, ELEMENT_TYPE_VAR, 0};
    mdTypeDef type = metadata.FindType("System.Threading.Tasks.Task"), generic = metadata.FindType("System.Threading.Tasks.Task`1");
    mdMethodDef over = type ? metadata.FindMethod(type, "get_IsCompletedSuccessfully", overSig) : 0;
    Sig ofBool{ELEMENT_TYPE_GENERICINST, ELEMENT_TYPE_CLASS};
    AppendCompressed(ofBool, EncodeTypeToken(generic));
    ofBool += {1, ELEMENT_TYPE_BOOLEAN};
    mdMemberRef result = generic ? metadata.AddReference(metadata.AddTypeSpec(ofBool), "get_Result", resultSig) : 0;
    if (!over || !result) return Emit(to, CEE_LDC_I4_0);

    Bytes yes, no;
    Emit(yes, CEE_DUP);
    EmitToken(yes, CEE_CALL, result);
    Emit(no, CEE_LDC_I4_0);
    auto skip = [](Bytes& code, uint16_t branch, const Bytes& over) { Emit(code, branch), code.push_back(static_cast<uint8_t>(over.size())); };
    skip(yes, CEE_BR_S, no);
    Emit(to, CEE_DUP);
    EmitToken(to, CEE_CALL, over);
    skip(to, CEE_BRFALSE_S, yes);
    to += yes + no;
}

// See Edge for what the letters are.
void Rewriter::EdgeCode(Bytes& to, std::string_view what, const MethodSig& of, const std::vector<int>* locals)
{
    using enum Arg;
    // Of the method that the edge is about, by number, or by the digit that is next.
    auto argument = [&](size_t n)
    {
        if (locals) EmitVariable(to, CEE_LDLOC, (*locals)[n]);
        else EmitVariable(to, CEE_LDARG, static_cast<int>(n));
    };
    auto next = [&, at = size_t(0)]() mutable { return at < what.size() ? what[at++] : '\0'; };
    auto numbered = [&] { argument(next() - '0'); };
    auto lastIsTrue = [&] { argument(of.parameters.size() - 1), Emit(to, CEE_LDIND_U1); }; // a ref bool
    auto cancellation = [&](int n) { EmitVariable(to, CEE_LDARGA, n), Emit(to, CEE_LDIND_REF); }; // which is only a reference to its source
    auto result = [&] { Emit(to, CEE_DUP); };
    auto ofObject = [&](void (*hook)(void*)) { argument(0), Call<Object>(to, hook); };
    auto ofObjectIf = [&](void (*hook)(int32_t, void*)) { result(), argument(0), Call<Int, Object>(to, hook); };

    while (char letter = next())
        switch (letter)
        {
        // Order.
        case 'r': numbered(), Call<Object>(to, HookRelease); break;
        case 'a': numbered(), Call<Object>(to, HookAcquire); break;
        case 'R': numbered(), Call<Address>(to, HookRelease); break;
        case 'A': numbered(), Call<Address>(to, HookAcquire); break;
        case 'E': numbered(), Call<Address>(to, HookAcquireThrough); break;
        case 'i': ofObjectIf(HookAcquireIf); break;
        case 't': result(), Call<Object>(to, HookAcquire); break;
        case 'o': result(), numbered(), Call<Int, Word>(to, HookWaited); break;
        case 's': result(), EmitVariable(to, CEE_LDARGA, 0), argument(1), Call<Int, Word, Int>(to, HookWaitedMany); break;
        case 'e': Call(to, HookThreadEnds); break;
        case 'h': lastIsTrue(), argument(0), Call<Int, Object>(to, HookMonitorTaken); break;
        case 'H': ofObject(HookMonitorFree); break;
        case 'j': ofObjectIf(HookWriterTaken); break;
        case 'J': ofObjectIf(HookUpgraderTaken); break;
        case 'q': ofObject(HookReaderLeaves); break;
        case 'Q': ofObject(HookUpgraderLeaves); break;
        case 'f': EmitConstant(to, kFreedMemory), Call<Address>(to, HookRelease); break;
        case 'm': EmitConstant(to, kFreedMemory), Call<Address>(to, HookAcquire); break;
        case 'c':
            argument(0), argument(1), argument(2), Emit(to, CEE_CONV_U);
            EmitConstant(to, NewSite(0, 0, 0, true));
            Call<Address, Address, Word, Word>(to, HookCopy);
            break;
        case 'z': case 'Z': case 'F': case 'B':
            argument(0), argument(letter == 'B' ? 2 : 1);
            if (letter == 'B') Emit(to, CEE_CONV_U);
            if (letter == 'Z') Emit(to, CEE_LDC_I4_8), Emit(to, CEE_MUL);
            if (letter == 'F') EmitToken(to, CEE_SIZEOF, members.TokenOf(Sig{ELEMENT_TYPE_MVAR, 0})), Emit(to, CEE_CONV_U), Emit(to, CEE_MUL);
            EmitConstant(to, NewSite(0, 0, 0, true));
            Call<Address, Word, Word>(to, HookFill);
            break;
        case '(': Call(to, HookIgnoreEnter); break;
        case ')': Call(to, HookIgnoreLeave); break;

        // Locks.
        case 'L': ofObject(HookLockAsk); break;
        case 'T': ofObject(HookLockTry); break;
        case 'N': argument(0), argument(1), Call<Object, Int>(to, HookLockTryFor); break;
        case 'K': ofObject(HookLockTaken); break;
        case 'k': ofObjectIf(HookLockTakenIf); break;
        case 'b':
            lastIsTrue(), argument(0), Call<Int, Object>(to, HookAcquireIf);
            lastIsTrue(), argument(0), Call<Int, Object>(to, HookLockTakenIf);
            break;
        case 'U': ofObject(HookLockFree); break;
        case 'W': ofObject(HookLockWait); break;
        case 'w': ofObject(HookLockWaited); break;
        case 'x': Call(to, HookLocksIgnore); break;
        case 'X': Call(to, HookLocksFollow); break;

        // Semaphores and mutexes.
        case 'O': argument(0), argument(1), Call<Object, Int>(to, HookSemaphoreMade); break;
        case 'v': ofObject(HookMutexMade); break;
        case 'S': argument(0), argument(1), Emit(to, CEE_CONV_I4), cancellation(2), Call<Object, Int, Object>(to, HookSemaphoreAsk); break;
        case 'M': argument(0), argument(1), Emit(to, CEE_LDNULL), Call<Object, Int, Object>(to, HookSemaphoreAsk); break;
        case 'u': argument(0), argument(1), Call<Object, Int>(to, HookSemaphoreFree); break;
        case '!': Call(to, HookSemaphoreFreed); break;
        case 'l': ofObject(HookSemaphoreAskAsync); break;
        case 'g':
            result(), Call<Object>(to, HookSemaphoreResult);
            Succeeded(to), argument(0), Call<Int, Object>(to, HookSemaphoreTakenAsync);
            break;
        case '+': result(), argument(0), Call<Object, Object>(to, HookSemaphoreQueued); break;
        case '-': argument(0), argument(1), Call<Object, Object>(to, HookSemaphoreUnqueued); break;

        // Tasks and threads.
        case '[': numbered(), Call<Object>(to, HookRun); break;
        case ']': numbered(), Call<Object>(to, HookRunDone); break;
        case '{': numbered(), Call<Address>(to, HookRunThrough); break;
        case 'D': numbered(), numbered(), Call<Object, Object>(to, HookDepends); break;
        case 'd': argument(1), argument(0), Call<Object, Object>(to, HookAwaits); break;
        case 'C': argument(1), argument(0), cancellation(3), Call<Object, Object, Object>(to, HookContinues); break;
        case 'P': argument(0), argument(1), Call<Object, Int>(to, HookThreadWait); break;
        case 'Y': argument(1), cancellation(2), Call<Int, Object>(to, HookTaskWait); break;
        case 'V': ofObject(HookTaskAwaited); break;
        case 'G': ofObject(HookGather); break;
        case 'y': Call(to, HookTaskWaited); break;
        case '>': result(), Call<Object>(to, HookSuspended); break;
        case '<': ofObject(HookTaskEnded); break;
        case '=': ofObject(HookTaskRead); break;
        }
}
}
