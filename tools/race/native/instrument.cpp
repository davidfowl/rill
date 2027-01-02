#include "instrument.h"
#include "locks.h"

namespace race
{
std::string Narrow(const WCHAR* text)
{
    std::string to;
    for (; *text; text++)
    {
        uint32_t c = static_cast<uint16_t>(*text);
        if (c < 0x80) to += static_cast<char>(c);
        else if (c < 0x800) { to += static_cast<char>(0xC0 | c >> 6); to += static_cast<char>(0x80 | (c & 63)); }
        else { to += static_cast<char>(0xE0 | c >> 12); to += static_cast<char>(0x80 | (c >> 6 & 63)); to += static_cast<char>(0x80 | (c & 63)); }
    }
    return to;
}

std::string TypeName(IMetaDataImport2* import, mdToken type)
{
    WCHAR name[1024];
    name[0] = 0;
    ULONG length = 0;
    if (TypeFromToken(type) == mdtTypeDef)
    {
        DWORD flags = 0;
        if (FAILED(import->GetTypeDefProps(type, name, 1024, &length, &flags, nullptr))) return "";
        mdTypeDef outer;
        if (IsTdNested(flags) && SUCCEEDED(import->GetNestedClassProps(type, &outer)))
            return TypeName(import, outer) + "+" + Narrow(name);
        return Narrow(name);
    }
    if (TypeFromToken(type) == mdtTypeRef)
    {
        mdToken scope;
        if (FAILED(import->GetTypeRefProps(type, &scope, name, 1024, &length))) return "";
        if (TypeFromToken(scope) == mdtTypeRef) return TypeName(import, scope) + "+" + Narrow(name);
        return Narrow(name);
    }
    if (TypeFromToken(type) == mdtTypeSpec)
    {
        PCCOR_SIGNATURE sig;
        ULONG size;
        if (FAILED(import->GetTypeSpecFromToken(type, &sig, &size))) return "";
        const uint8_t* at = sig;
        while (*at == ELEMENT_TYPE_SZARRAY) at++;
        if (*at == ELEMENT_TYPE_GENERICINST) at += 2;
        else if (*at == ELEMENT_TYPE_VALUETYPE || *at == ELEMENT_TYPE_CLASS) at++;
        else return "";
        uint32_t coded = ReadCompressed(at);
        static const mdToken tables[] = {mdtTypeDef, mdtTypeRef, mdtTypeSpec, 0};
        return TypeName(import, TokenFromRid(coded >> 2, tables[coded & 3]));
    }
    return "";
}

std::string MethodName(IMetaDataImport2* import, mdToken method)
{
    mdTypeDef type;
    WCHAR name[1024];
    name[0] = 0;
    ULONG length;
    if (FAILED(import->GetMethodProps(method, &type, name, 1024, &length, nullptr, nullptr, nullptr, nullptr, nullptr))) return "?";
    std::string owner = TypeName(import, type);
    return owner.empty() ? Narrow(name) : owner + "." + Narrow(name);
}

std::string MemberName(IMetaDataImport2* import, mdToken member)
{
    mdToken owner = 0;
    WCHAR name[1024];
    name[0] = 0;
    ULONG length = 0;
    if (TypeFromToken(member) == mdtFieldDef)
        import->GetFieldProps(member, &owner, name, 1024, &length, nullptr, nullptr, nullptr, nullptr, nullptr, nullptr);
    else if (TypeFromToken(member) == mdtMemberRef)
        import->GetMemberRefProps(member, &owner, name, 1024, &length, nullptr, nullptr);
    else
        return "";
    return TypeName(import, owner) + "." + Narrow(name);
}

std::string ParameterName(IMetaDataImport2* import, mdToken method, uint32_t number)
{
    mdParamDef parameter;
    WCHAR name[512];
    name[0] = 0;
    ULONG length = 0;
    if (FAILED(import->GetParamForMethodIndex(method, number, &parameter)) ||
        FAILED(import->GetParamProps(parameter, nullptr, nullptr, name, 512, &length, nullptr, nullptr, nullptr, nullptr))) return "";
    return Narrow(name);
}

namespace
{
const mdToken kTables[] = {mdtTypeDef, mdtTypeRef, mdtTypeSpec, 0};

mdToken DecodeTypeToken(uint32_t coded) { return TokenFromRid(coded >> 2, kTables[coded & 3]); }
uint32_t EncodeTypeToken(mdToken token)
{
    uint32_t table = TypeFromToken(token) == mdtTypeDef ? 0 : TypeFromToken(token) == mdtTypeRef ? 1 : 2;
    return RidFromToken(token) << 2 | table;
}

bool StartsWith(const std::string& s, const char* start) { return s.rfind(start, 0) == 0; }

const Sig kObject{ELEMENT_TYPE_OBJECT}, kInt32{ELEMENT_TYPE_I4}, kNativeInt{ELEMENT_TYPE_I}, kInt64{ELEMENT_TYPE_I8},
    kSingle{ELEMENT_TYPE_R4}, kDouble{ELEMENT_TYPE_R8}, kAddress{ELEMENT_TYPE_BYREF, ELEMENT_TYPE_U1};

struct Field
{
    Sig type;
    std::string name;
    bool readonly = false, threadStatic = false;
};

enum class Atomic { No, Load, Store, Exchange };

struct Edge;
struct Callee
{
    bool known = false;
    MethodSig sig;
    mdToken owner = 0;
    Atomic atomic = Atomic::No;
    int io = 0; // what it asks of the OS: see kSends
    bool locks = false;      // takes the lock that is its first argument
    bool async = false;      // gets a semaphore that way
    bool suspends = false;   // the async method that calls it
    bool typeObject = false; // Type.GetTypeFromHandle
    const Edge* edge = nullptr; // has no code to change, so its callers are changed
};

// What a method means to the detector beyond the code in it. The framework's
// own locks are mostly built on Interlocked and need nothing here. These are
// the places where it relies on the runtime or the OS, or where following its
// internals would order threads that aren't ordered.
struct Edge
{
    const char* type;
    const char* method;
    int parameters;
    const char* entry;
    const char* exit;
    int from = 0, to = 99;  // major versions of .NET
    bool optional = false;  // not on every system
    bool callers = false;   // put it where the method is called, though it has IL
};
// r/a: release/acquire an object argument, digit = argument index
// R/A: the same for a handle or address, E: acquire through a pointer to an object
// i: acquire argument 0 if the result is true, t: acquire the result
// o: a wait for the handle in an argument is over, s: for the span of them in 0
// e: this thread ends, h: this thread took the monitor in 0 if the bool that the
// last argument points to is true, H: is about to let go of it
// j/J: got the write lock/upgradeable read lock of a ReaderWriterLockSlim if the
// result is true, q/Q: about to let go of a read lock/upgradeable read lock
// L/T: about to wait for/try the lock in argument 0, N: either, as argument 1
// is a number of milliseconds or -1 for no limit, K/k: got it, or if the
// result is true, U: let go of it, W/w: before and after Monitor.Wait
// [/]: starts and stops running the task in an argument, { as E, D: the task in
// the first argument waits for the second, d: the async method in 1 awaits 0, C: the same, unless cancelled by 3
// P: about to join thread 0, Y: about to wait for tasks, for the milliseconds
// in 1 or until cancelled by 2, V: this is one of them, G: about to have the
// promise in 0 wait for tasks, y: no longer waits
// b: like i and k, but the result is in the bool that the last argument points to
// S/M: about to wait for the semaphore/wait handle in 0, for the milliseconds in 1
// or for S until cancelled by 2, O/u: made a semaphore with the count in 1/about
// to release 1 of it, v: made a mutex, !: released it
// l/g: about to call WaitAsync/the task that is the result says if it got it, +/-:
// the task that is the result/in 1 waits in line/no longer does, >: the result is
// the task of a method that suspends, <: the task in 0 has ended,
// =: the caller gets the result of the task in 0
// (/): stop and resume following synchronization, x/X: the same for deadlocks,
// f/m: memory freed/allocated
const Edge kEdges[] = {
    {"System.Threading.Monitor", "Enter", 1, "L", "a0K"},
    {"System.Threading.Monitor", "TryEnter", 1, "T", "ik", 10},
    {"System.Threading.Monitor", "TryEnter", 2, "N", "ik", 10},
    // .NET 10 doesn't build these on the ones above.
    {"System.Threading.Monitor", "Enter", 2, "L", "a0K", 10, 10},
    {"System.Threading.Monitor", "TryEnter_Timeout_WithLockTaken", 3, "N", "b", 10, 10},
    // Before that, Exit is native, so it's followed where it's called. Code made
    // at run time can't be changed, and there the detector wouldn't see that it
    // lets go. So it isn't told of the lock there either, and h makes up for that.
    {"System.Threading.Monitor", "Enter", 2, "L", "a0K", 0, 9, false, true},
    {"System.Threading.Monitor", "TryEnter", 1, "T", "ik", 0, 9, false, true},
    {"System.Threading.Monitor", "TryEnter", 2, "N", "ik", 0, 9, false, true},
    {"System.Threading.Monitor", "TryEnter", 2, "T", "b", 0, 9, false, true}, // with a ref bool
    {"System.Threading.Monitor", "TryEnter", 3, "N", "b", 0, 9, false, true},
    {"System.Threading.Monitor", "ReliableEnter", 2, "", "h", 0, 9},
    {"System.Threading.Monitor", "ReliableEnterTimeout", 3, "", "h", 0, 9},
    {"System.Threading.Monitor", "Exit", 1, "UH", ""},
    {"System.Threading.Monitor", "Wait", 2, "Wr0", "a0w"},
    {"System.Threading.Monitor", "SynchronizedMethodEnter", 2, "L", "a0K", 11},
    {"System.Threading.Monitor", "SynchronizedMethodExit", 2, "Ur0", "", 11},
    {"System.Threading.Monitor", "ExitIfLockTaken", 2, "Ur0", "", 10, 10},
    // It orders threads with atomics, so only deadlocks need to know.
    {"System.Threading.Lock", "Enter", 0, "L", "K", 9},
    {"System.Threading.Lock", "EnterAndGetCurrentThreadId", 0, "L", "K", 9},
    {"System.Threading.Lock", "TryEnter", 0, "T", "k", 9},
    {"System.Threading.Lock", "TryEnter_Outlined", 1, "N", "k", 9},
    {"System.Threading.Lock", "Exit", 0, "U", "", 9},
    // What a wait on the lock's own condition does, as in ManualResetEventSlim
    // and so in Task.Wait. Reenter calls Enter.
    {"System.Threading.Lock", "ExitAll", 0, "U", "", 11},
    {"System.Threading.Lock", "Exit", 1, "U", "", 9},
    // A dictionary that grows takes up to 1,024 locks, always in the same order.
    // The first is taken elsewhere, and stands for all of them. Following the
    // rest would leave no room for the program's own.
    {"System.Collections.Concurrent.ConcurrentDictionary`2", "AcquirePostFirstLock", 2, "x", "X"},
    {"System.Threading.Thread", "StartCore", 0, "r0", ""},
    {"System.Threading.Thread", "StartCallback", 1, "E0{0", "", 11},
    // Who joins this thread goes on before StartCallback is over.
    {"System.Threading.Thread", "OnThreadExited", 0, "r0]0", "", 11},
    {"System.Threading.Thread", "StartCallback", 0, "a0[0", "]0r0", 0, 10},
    {"System.Threading.Thread+StartHelper", "Run", 0, "", "e"},
    {"System.Threading.Thread", "JoinInternal", 1, "P", "iy", 11},
    {"System.Threading.Thread", "Join", 1, "P", "iy", 0, 10},
    // A wait for a task can never end if it is stuck itself. An async method is
    // a task too, which a thread runs from one await to the next.
    {"System.Threading.Tasks.Task", "ExecuteWithThreadLocal", 2, "[0", "]0"},
    {"System.Threading.Tasks.Task", "FinishContinuations", 0, "<]0", ""},
    {"System.Runtime.CompilerServices.AsyncTaskMethodBuilder`1+AsyncStateMachineBox`1", "MoveNext", 1, "[0", "]0"},
    {"System.Runtime.CompilerServices.TaskAwaiter", "UnsafeOnCompletedInternal", 3, "d", ""},
    {"System.Threading.Tasks.Task", "SpinThenBlockingWait", 2, "Y", "y"},
    {"System.Threading.Tasks.Task", "WaitAllBlockingCore", 3, "Y", "y"},
    {"System.Threading.Tasks.Task", "AddCompletionAction", 2, "V", ""},
    {"System.Threading.Tasks.Task", "ContinueWithCore", 4, "C", ""},
    {"System.Threading.Tasks.Task+WhenAllPromise", ".ctor", 1, "G", "y"},
    {"System.Threading.Tasks.Task+WhenAllPromise`1", ".ctor", 1, "G", "y"},
    {"System.Threading.Tasks.UnwrapPromise`1", ".ctor", 2, "D01", ""},
    {"System.Threading.Tasks.UnwrapPromise`1", "ProcessInnerTask", 1, "D01", ""},
    {"System.Threading.ThreadPoolWorkQueue", "Enqueue", 2, "r1(", ")"},
    {"System.Threading.ThreadPoolWorkQueue", "EnqueueAtHighPriority", 1, "r1(", ")"},
    {"System.Threading.ThreadPoolWorkQueue", "Dequeue", 2, "(", ")t"},
    {"System.Threading.WaitHandle", "WaitOneCore", 3, "", "o0", 9},
    {"System.Threading.WaitHandle", "WaitOneCore", 2, "", "o0", 0, 8},
    {"System.Threading.WaitHandle", "WaitMultipleIgnoringSyncContext", 3, "", "s"},
    {"System.Threading.WaitHandle", "SignalAndWaitCore", 3, "R0", "o1"},
    {"System.Threading.ReaderWriterLockSlim", "TryEnterReadLockCore", 1, "", "i"},
    {"System.Threading.ReaderWriterLockSlim", "TryEnterWriteLockCore", 1, "", "j"},
    {"System.Threading.ReaderWriterLockSlim", "TryEnterUpgradeableReadLockCore", 1, "", "J"},
    {"System.Threading.ReaderWriterLockSlim", "ExitReadLock", 0, "q", ""},
    {"System.Threading.ReaderWriterLockSlim", "ExitWriteLock", 0, "Ur0", ""},
    {"System.Threading.ReaderWriterLockSlim", "ExitUpgradeableReadLock", 0, "UQ", ""},
    // Deadlocks between the locks that one thread at a time can have. Two threads
    // can both have a read lock, so waiting for those needs another kind of graph.
    {"System.Threading.ReaderWriterLockSlim", "EnterWriteLock", 0, "L", "K"},
    {"System.Threading.ReaderWriterLockSlim", "EnterUpgradeableReadLock", 0, "L", "K"},
    {"System.Threading.SemaphoreSlim", ".ctor", 1, "", "O"},
    {"System.Threading.SemaphoreSlim", ".ctor", 2, "", "O"},
    {"System.Threading.SemaphoreSlim", "WaitCore", 2, "S", "k", 10},
    {"System.Threading.SemaphoreSlim", "Wait", 2, "S", "k", 0, 9},
    {"System.Threading.SemaphoreSlim", "Release", 1, "u", "!"},
    {"System.Threading.SemaphoreSlim", "WaitAsyncCore", 2, "l", "g", 10},
    {"System.Threading.SemaphoreSlim", "WaitAsync", 2, "l", "g", 0, 9},
    {"System.Threading.SemaphoreSlim", "CreateAndAddAsyncWaiter", 0, "", "+"},
    {"System.Threading.SemaphoreSlim", "RemoveAsyncWaiter", 1, "-", ""},
    {"System.Runtime.CompilerServices.TaskAwaiter", "ValidateEnd", 2, "=", ""},
    {"System.Threading.Tasks.Task`1", "get_Result", 0, "", "="},
    // Before others can see that it's over. FinishContinuations is for the rest.
    {"System.Threading.Tasks.Task`1", "TrySetResult", 1, "<", ""},
    {"System.Runtime.CompilerServices.AsyncTaskMethodBuilder`1", "GetStateMachineBox", 2, "", ">"},
    // One with a name can be released by another program, so those aren't followed.
    {"System.Threading.Semaphore", ".ctor", 2, "", "O"},
    {"System.Threading.Semaphore", "ReleaseCore", 1, "u", ""},
    {"System.Threading.Mutex", ".ctor", 0, "", "v"},
    {"System.Threading.Mutex", ".ctor", 1, "", "v"},
    {"System.Threading.Mutex", ".ctor", 2, "", "v"},
    {"System.Threading.Mutex", ".ctor", 3, "", "v"},
    {"System.Threading.Mutex", ".ctor", 4, "", "v", 10},
    {"System.Threading.Mutex", "ReleaseMutex", 0, "U", ""},
    {"System.Threading.WaitHandle", "WaitOneNoCheck", 4, "M", "k", 9},
    {"System.Threading.WaitHandle", "WaitOneNoCheck", 1, "M", "k", 0, 8},
    {"System.Threading.WaitSubsystem", "SetEvent", 1, "R0", "", 11, 99, true},
    {"System.Threading.WaitSubsystem", "ReleaseSemaphore", 2, "R0", "", 11, 99, true},
    {"System.Threading.WaitSubsystem", "ReleaseMutex", 1, "R0", "", 11, 99, true},
    {"System.Runtime.InteropServices.NativeMemory", "Free", 1, "f", ""},
    {"System.Runtime.InteropServices.NativeMemory", "AlignedFree", 1, "f", ""},
    {"System.Runtime.InteropServices.NativeMemory", "Alloc", 1, "", "m"},
    {"System.Runtime.InteropServices.NativeMemory", "AllocZeroed", 2, "", "m"},
    {"System.Runtime.InteropServices.NativeMemory", "AlignedAlloc", 2, "", "m"},
    {"System.Runtime.InteropServices.NativeMemory", "Realloc", 2, "f", "m"},
    {"System.Runtime.InteropServices.NativeMemory", "AlignedRealloc", 3, "f", "m"},
    // Copying and clearing, whoever asks for it: arrays, spans, strings.
    {"System.SpanHelpers", "Memmove", 3, "c", "", 9},
    {"System.Buffer", "Memmove", 3, "c", "", 0, 8},
    {"System.Buffer", "BulkMoveWithWriteBarrier", 3, "c", ""},
    {"System.SpanHelpers", "ClearWithoutReferences", 2, "z", ""},
    {"System.SpanHelpers", "ClearWithReferences", 2, "Z", ""},
    {"System.SpanHelpers", "Fill", 3, "F", ""},
    {"System.SpanHelpers", "Fill", 3, "B", "", 9}, // of bytes, for initblk
    // The code of these is made by the runtime. Later versions use the ones above.
    {"System.Runtime.CompilerServices.Unsafe", "CopyBlock", 3, "c", "", 0, 8, false, true},
    {"System.Runtime.CompilerServices.Unsafe", "CopyBlockUnaligned", 3, "c", "", 0, 8, false, true},
    {"System.Runtime.CompilerServices.Unsafe", "InitBlock", 3, "B", "", 0, 8, false, true},
    {"System.Runtime.CompilerServices.Unsafe", "InitBlockUnaligned", 3, "B", "", 0, 8, false, true},
};

// Their atomics aren't followed. The first group is described by the edges
// above. The thread pool's counters are touched by every thread all the time,
// and would hide most races between work items.
const char* const kOpaque[] = {
    "System.Threading.Interlocked", "System.Threading.Volatile", "System.Threading.ObjectHeader",
    "System.Threading.WaitSubsystem", "System.Threading.LowLevel", "System.Threading.PortableThreadPool",
    "System.Threading.ThreadPoolWorkQueue", "System.Threading.ThreadPool", "System.Threading.ThreadInt64PersistentCounter",
    "System.Runtime.InteropServices.SafeHandle", // counts who uses it, which orders nobody
    "System.Threading.ReaderWriterLockSlim", // its own spin lock would order readers with each other
    "System.Diagnostics.Tracing.",
};

const int kFreedMemory = 1, kSockets = 2; // keys that aren't addresses

#ifdef _WIN32
const WCHAR kThreadStatic[] = L"System.ThreadStaticAttribute";
#else
const WCHAR kThreadStatic[] = u"System.ThreadStaticAttribute";
#endif

// Sends on a file or socket, receives, or signals the handle in argument 0.
const int kSends = 1, kReceives = 2, kSignals = 4;

const std::pair<const char*, int> kSystemCalls[] = {
    {"send", 1}, {"sendto", 1}, {"sendmsg", 1}, {"sendmmsg", 1}, {"write", 1}, {"writev", 1}, {"sendfile", 1},
    {"connect", 1}, {"shutdown", 1}, {"close", 1}, {"recv", 2}, {"recvfrom", 2}, {"recvmsg", 2}, {"recvmmsg", 2},
    {"read", 2}, {"readv", 2}, {"accept", 2}, {"accept4", 2}, {"epoll_wait", 2}, {"epoll_pwait", 2}, {"epoll_pwait2", 2},
    {"epoll_ctl", 1}, {"eventfd_write", 1}, {"eventfd_read", 2}, {"poll", 2}, {"ppoll", 2}, {"kevent", 3}, {"kevent64", 3}, {"io_uring_enter", 3}, {"syscall", 3},
    {"SystemNative_Send", 1}, {"SystemNative_SendMessage", 1}, {"SystemNative_Write", 1}, {"SystemNative_Connect", 1},
    {"SystemNative_Shutdown", 1}, {"SystemNative_Receive", 2}, {"SystemNative_ReceiveMessage", 2},
    {"SystemNative_Read", 2}, {"SystemNative_Accept", 2}, {"SystemNative_WaitForSocketEvents", 2},
    {"SystemNative_TryChangeSocketEventRegistration", 1},
    // Windows. What starts an overlapped operation orders the code before it
    // with the code that sees it complete, whichever way the data goes.
    {"closesocket", 1}, {"select", 2}, {"WSAPoll", 2}, {"WSAConnect", 1}, {"WSASend", 3}, {"WSASendTo", 3}, {"WSASendMsg", 3},
    {"WSARecv", 3}, {"WSARecvFrom", 3}, {"WSARecvMsg", 3}, {"AcceptEx", 3}, {"ConnectEx", 3}, {"TransmitFile", 3}, {"WSAEventSelect", 1},
    {"WSAEnumNetworkEvents", 2}, {"WSAGetOverlappedResult", 2}, {"ReadFile", 3}, {"WriteFile", 3}, {"ReadFileScatter", 3},
    {"WriteFileGather", 3}, {"DeviceIoControl", 3}, {"ConnectNamedPipe", 3}, {"GetOverlappedResult", 2}, {"GetOverlappedResultEx", 2},
    {"CreateIoCompletionPort", 1}, {"PostQueuedCompletionStatus", 1}, {"GetQueuedCompletionStatus", 2}, {"GetQueuedCompletionStatusEx", 2},
    {"CancelIoEx", 1}, {"SetEvent", kSignals}, {"ReleaseSemaphore", kSignals}, {"ReleaseMutex", kSignals},
};

extern "C" void HookAcquireThrough(void** p) { HookAcquire(*p); }

class Rewriter
{
public:
    Rewriter(ICorProfilerInfo10* profiler, ModuleInfo& module, const Settings& settings, Totals& totals)
        : profiler(profiler), module(module), import(module.import.Get()), emit(module.emit.Get()), settings(settings), totals(totals)
    {
    }

    void Run()
    {
        if (module.name == "System.Private.CoreLib") LookAtRuntime();
        DefineSignatures();
        HCORENUM types = nullptr;
        mdTypeDef type;
        ULONG count;
        Type(mdTypeDefNil + 1); // the type that holds global methods
        while (import->EnumTypeDefs(&types, &type, 1, &count) == S_OK && count) Type(type);
        import->CloseEnum(types);
    }

private:
    inline static int version = 11;                            // of .NET, 11 for example
    inline static std::unordered_set<const Edge*> nativeEdges; // whose methods have no IL

    ICorProfilerInfo10* profiler;
    ModuleInfo& module;
    IMetaDataImport2* import;
    IMetaDataEmit* emit;
    const Settings& settings;
    Totals& totals;

    // Of the method being rewritten.
    mdMethodDef method;
    Method body;
    bool memory, statics, atomics;
    bool runtimeAsync; // suspends without a call that we could see
    std::vector<Sig> localTypes, argumentTypes;
    std::vector<Sig> addedLocals;
    std::vector<bool> addedInUse;
    bool changed;
    bool initializer; // a static constructor
    bool hasThis;

    std::unordered_map<uint32_t, Field> fields;
    std::unordered_map<uint32_t, Callee> callees;
    std::unordered_map<uint32_t, Sig> typeSigs;
    std::unordered_set<uint32_t> valueTypes, classTypes;
    bool typesScanned = false;

    mdSignature sigAddressSite, sigAddressSiteSize, sigAddress, sigObject, sigSite, sigObjectTime, sigSemaphore, sigIfObject, sigTwoObjects, sigThreeObjects, sigIfAddress, sigWaitedMany, sigNothing, sigCopy, sigFill;

    mdSignature Signature(std::initializer_list<uint8_t> parameters)
    {
        Bytes s{IMAGE_CEE_CS_CALLCONV_DEFAULT};
        uint32_t count = 0;
        for (uint8_t p : parameters) count += p != ELEMENT_TYPE_BYREF;
        AppendCompressed(s, count);
        s.push_back(ELEMENT_TYPE_VOID);
        for (uint8_t p : parameters) s.push_back(p);
        mdSignature token = 0;
        emit->GetTokenFromSig(s.data(), s.size(), &token);
        return token;
    }

    void DefineSignatures()
    {
        // Byrefs, so that nothing the hook is given can move while it runs.
        const uint8_t ref = ELEMENT_TYPE_BYREF, u1 = ELEMENT_TYPE_U1, i = ELEMENT_TYPE_I;
        sigAddressSite = Signature({ref, u1, i});
        sigAddressSiteSize = Signature({ref, u1, i, ELEMENT_TYPE_U4});
        sigAddress = Signature({ref, u1});
        sigObject = Signature({ELEMENT_TYPE_OBJECT});
        sigSite = Signature({i});
        sigObjectTime = Signature({ELEMENT_TYPE_OBJECT, ELEMENT_TYPE_I4});
        sigTwoObjects = Signature({ELEMENT_TYPE_OBJECT, ELEMENT_TYPE_OBJECT});
        sigThreeObjects = Signature({ELEMENT_TYPE_OBJECT, ELEMENT_TYPE_OBJECT, ELEMENT_TYPE_OBJECT});
        sigSemaphore = Signature({ELEMENT_TYPE_OBJECT, ELEMENT_TYPE_I4, ELEMENT_TYPE_OBJECT});
        sigIfObject = Signature({ELEMENT_TYPE_I4, ELEMENT_TYPE_OBJECT});
        sigIfAddress = Signature({ELEMENT_TYPE_I4, ELEMENT_TYPE_I});
        sigWaitedMany = Signature({ELEMENT_TYPE_I4, ELEMENT_TYPE_I, ELEMENT_TYPE_I4});
        sigNothing = Signature({});
        sigCopy = Signature({ref, u1, ref, u1, i, i});
        sigFill = Signature({ref, u1, i, i});
    }

    // --------------------------------------------------------- the runtime --

    // Finds out which methods in kEdges are native in this version, and whether
    // any is missing: then orders that the program relies on go unseen.
    void LookAtRuntime()
    {
        USHORT major = 0;
        COR_PRF_RUNTIME_TYPE kind;
        if (SUCCEEDED(profiler->GetRuntimeInformation(nullptr, &kind, &major, nullptr, nullptr, nullptr, 0, nullptr, nullptr))) version = major;
        if (version < 8 || version > 11) totals.untested = version;
        for (const Edge& e : kEdges)
        {
            if (!Applies(e)) continue;
            WCHAR type[256] = {};
            const char* inner = strchr(e.type, '+');
            for (size_t i = 0; e.type + i != inner && e.type[i]; i++) type[i] = e.type[i];
            mdTypeDef owner;
            HRESULT hr = import->FindTypeDefByName(type, mdTokenNil, &owner);
            if (inner && SUCCEEDED(hr))
            {
                WCHAR name[256] = {};
                for (size_t i = 0; inner[i + 1]; i++) name[i] = inner[i + 1];
                hr = import->FindTypeDefByName(name, owner, &owner);
            }
            if (FAILED(hr))
            {
                // Collections are in an assembly of their own before .NET 11.
                if (!e.optional && !StartsWith(e.type, "System.Collections.")) totals.unknown.push_back(e.type);
                continue;
            }
            WCHAR name[256] = {};
            for (size_t i = 0; e.method[i]; i++) name[i] = e.method[i];
            HCORENUM methods = nullptr;
            mdMethodDef found;
            ULONG count, rva;
            bool any = false;
            while (import->EnumMethodsWithName(&methods, owner, name, &found, 1, &count) == S_OK && count)
            {
                DWORD attributes, implementation;
                PCCOR_SIGNATURE blob;
                ULONG size;
                MethodSig sig;
                if (FAILED(import->GetMethodProps(found, nullptr, nullptr, 0, nullptr, &attributes, &blob, &size, &rva, &implementation)) ||
                    !ReadMethodSig(blob, size, sig, nullptr, nullptr) || !IsEdge(e, sig)) continue;
                any = true;
                if (!rva || e.callers) nativeEdges.insert(&e);
            }
            import->CloseEnum(methods);
            if (!any && !e.optional) totals.unknown.push_back(std::string(e.type) + "." + e.method);
        }
    }

    static bool Applies(const Edge& e) { return version >= e.from && version <= e.to; }

    // ------------------------------------------------------------- types --

    static bool IsCollection(const std::string& type)
    {
        if (type.find("Comparer") != std::string::npos) return false;
        if (StartsWith(type, "System.Collections.Concurrent.") || StartsWith(type, "System.Collections.Immutable.") ||
            StartsWith(type, "System.Collections.Frozen.")) return false;
        return StartsWith(type, "System.Collections.") || type == "System.Text.StringBuilder";
    }

    void Type(mdTypeDef type)
    {
        std::string name = TypeName(import, type);
        bool opaque = false;
        if (module.framework)
            for (const char* o : kOpaque) opaque |= StartsWith(name, o);
        HCORENUM methods = nullptr;
        ULONG count;
        while (import->EnumMethods(&methods, type, &method, 1, &count) == S_OK && count)
        {
            memory = !module.framework || IsCollection(name);
            statics = !module.framework;
            atomics = !opaque;
            OneMethod(type, name);
        }
        import->CloseEnum(methods);
    }

    void OneMethod(mdTypeDef type, const std::string& typeName)
    {
        WCHAR wide[512];
        wide[0] = 0;
        ULONG length, rva;
        DWORD attributes, implementation;
        PCCOR_SIGNATURE blob;
        ULONG blobSize;
        if (FAILED(import->GetMethodProps(method, nullptr, wide, 512, &length, &attributes, &blob, &blobSize, &rva, &implementation))) return;
        if (!IsMiIL(implementation) || IsMdAbstract(attributes) || IsMdPinvokeImpl(attributes) || IsMiInternalCall(implementation)) return;

        LPCBYTE il;
        ULONG ilSize;
        if (FAILED(profiler->GetILFunctionBody(module.id, method, &il, &ilSize)) || !il) return;
        MethodSig sig;
        if (!ReadMethodSig(blob, blobSize, sig, nullptr, nullptr)) return;
        std::string name = Narrow(wide);

        const Edge* edge = nullptr;
        if (module.framework)
            for (const Edge& e : kEdges)
                if (name == e.method && typeName == e.type && Applies(e) && !e.callers && IsEdge(e, sig)) edge = &e;
        completion = version < 11 && (typeName == "System.Threading.Tasks.Sources.ManualResetValueTaskSourceCore`1" ||
                                      StartsWith(typeName.c_str(), "System.Threading.Channels.AsyncOperation"));
        bool synchronized = version < 10 && IsMiSynchronized(implementation);
        if (!memory && !atomics && !edge && nativeEdges.empty()) return;

        if (!memory && !edge && !completion && !synchronized && !AnyAtomics(il, ilSize)) return;

        body = Method();
        if (!body.Read(il, ilSize))
        {
            totals.failed++;
            return;
        }
        changed = false;
        runtimeAsync = implementation & 0x2000; // miAsync
        initializer = !module.framework && name == ".cctor";
        addedLocals.clear();
        addedInUse.clear();
        ReadLocals();
        argumentTypes.clear();
        hasThis = sig.HasThis();
        if (sig.HasThis()) argumentTypes.push_back(kObject);
        for (Sig& p : sig.parameters) argumentTypes.push_back(p);
        // It allows any number of readers next to one writer.
        if (typeName == "System.Collections.Hashtable" && (name == "get_Item" || name == "Contains" || name == "ContainsKey" || name == "KeyEquals")) memory = false;

        Simulate();
        if (edge) AddEdge(*edge, sig);
        if (synchronized) Synchronized(type, sig, IsMdStatic(attributes));
        if (initializer)
            for (size_t i = 0; i + 1 < body.code.size(); i++)
                if (body.code[i].op == CEE_RET) Call(Start(i).before, sigNothing, reinterpret_cast<void*>(&HookStaticsReady));
        if (changed) NoTailCalls(synchronized), Save();
    }

    // Most of the framework has nothing for the detector, and this is a much quicker
    // way to know than to take a method apart.
    bool AnyAtomics(const uint8_t* body, size_t length)
    {
        uint32_t size;
        const uint8_t* at = CodeOf(body, length, size);
        if (!at) return true;
        for (const uint8_t* end = at + size; at < end;)
        {
            uint16_t op = *at++;
            if (op == 0xFE && at < end) op = 0x100 + *at++;
            if (op >= kOpCount || op == CEE_VOLATILE || op == CEE_CALLI) return true;
            uint32_t operand = 0;
            Operand kind = Info(op).operand;
            if (end - at < (kind == Operand::Switch ? 4 : OperandSize(kind))) return true;
            if (kind == Operand::I4 || kind == Operand::Switch) memcpy(&operand, at, 4);
            if (op == CEE_CALL || op == CEE_CALLVIRT)
            {
                const Callee& c = GetCallee(operand);
                if (c.edge || c.io || c.atomic != Atomic::No) return true;
            }
            size_t skip = kind == Operand::Switch ? 4 + 4 * size_t(operand) : OperandSize(kind);
            if (skip > static_cast<size_t>(end - at)) return true;
            at += skip;
        }
        return false;
    }

    // A tail call has to be followed by ret and can't be in a try, so one that
    // got code after it becomes an ordinary call.
    void NoTailCalls(bool all)
    {
        for (size_t i = 0; i + 2 < body.code.size(); i++)
        {
            if (body.code[i].op != CEE_TAILCALL) continue;
            size_t call = i + 1;
            while (call + 2 < body.code.size() && Info(body.code[call].op).flow == Flow::Meta) call++;
            if (!all && body.code[call].after.empty() && body.code[call + 1].before.empty()) continue;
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

    static bool IsEdge(const Edge& e, const MethodSig& sig)
    {
        if (sig.parameters.size() != static_cast<size_t>(e.parameters)) return false;
        if (!strcmp(e.type, "System.Buffer")) return !sig.generic; // the other counts elements
        if (!strcmp(e.method, "Fill")) return sig.generic == (e.entry[0] == 'F');
        if (!strcmp(e.type, "System.Threading.SemaphoreSlim") && (!strcmp(e.method, "Wait") || !strcmp(e.method, "WaitAsync"))) return sig.parameters[0] == kInt32;
        if (!strcmp(e.method, "Join")) return sig.parameters[0] == kInt32;
        // Overloads with as many parameters: the ones on objects and handles.
        if (!strcmp(e.type, "System.Threading.Monitor"))
            return sig.parameters[0] == kObject && (sig.parameters.size() == 1 || sig.parameters[1] == kInt32 || sig.parameters[1][0] == ELEMENT_TYPE_BYREF) &&
                   (sig.parameters.size() != 2 || strcmp(e.method, "TryEnter") || (e.exit[0] == 'i') == (sig.parameters[1] == kInt32));
        if (!strcmp(e.type, "System.Threading.WaitSubsystem")) return sig.parameters[0] == kNativeInt;
        return true;
    }

    // ------------------------------------------------------ emitting code --

    void Call(Bytes& to, mdSignature signature, void* function)
    {
        Constant(to, function);
        AppendOp(to, CEE_CALLI);
        Append32(to, signature);
        changed = true;
    }

    static void Constant(Bytes& to, const void* value)
    {
        AppendOp(to, CEE_LDC_I8);
        Append64(to, reinterpret_cast<uintptr_t>(value));
        AppendOp(to, CEE_CONV_I);
    }

    static void WithToken(Bytes& to, uint16_t op, mdToken token)
    {
        AppendOp(to, op);
        Append32(to, token);
    }

    static void Local(Bytes& to, uint16_t op, int index)
    {
        AppendOp(to, op);
        Append16(to, index);
    }

    // Of the method that an edge is about. At a call they are in locals.
    void Argument(Bytes& to, int index)
    {
        if (calling) return Local(to, CEE_LDLOC, (*calling)[index]);
        AppendOp(to, CEE_LDARG);
        Append16(to, index);
    }
    const std::vector<int>* calling = nullptr;
    bool completion = false; // in a type that IsCompletion is about

    // A local for this instruction only.
    int Temporary(const Sig& type)
    {
        for (size_t i = 0; i < addedLocals.size(); i++)
            if (!addedInUse[i] && addedLocals[i] == type)
            {
                addedInUse[i] = true;
                return localTypes.size() + i;
            }
        addedLocals.push_back(type);
        addedInUse.push_back(true);
        return localTypes.size() + addedLocals.size() - 1;
    }

    // Code goes ahead of an instruction's prefixes.
    Instruction& Start(size_t i)
    {
        while (i > 0 && Info(body.code[i - 1].op).flow == Flow::Meta) i--;
        return body.code[i];
    }

    bool HasPrefix(size_t i, uint16_t prefix)
    {
        while (i > 0 && Info(body.code[i - 1].op).flow == Flow::Meta)
            if (body.code[--i].op == prefix) return true;
        return false;
    }

    // Calls a memory hook for the address on the stack, which it consumes.
    void Access(Bytes& to, size_t i, const Sig& type, mdToken typeToken, mdToken member, bool write)
    {
        int size = SizeOf(type);
        Site* site = &module.sites.emplace_back(Site{&module, method, body.code[i].offset, member, static_cast<uint16_t>(size), write, false, IsReference(type)});
        totals.sites++;
        Constant(to, site);
        if (size)
        {
            Call(to, sigAddressSite, write ? reinterpret_cast<void*>(&HookWrite) : reinterpret_cast<void*>(&HookRead));
            return;
        }
        if (!typeToken) typeToken = TokenOf(type);
        WithToken(to, CEE_SIZEOF, typeToken);
        Call(to, sigAddressSiteSize, write ? reinterpret_cast<void*>(&HookWriteSized) : reinterpret_cast<void*>(&HookReadSized));
    }

    mdToken TokenOf(const Sig& type)
    {
        if (type[0] == ELEMENT_TYPE_VALUETYPE)
        {
            const uint8_t* at = type.data() + 1;
            return DecodeTypeToken(ReadCompressed(at));
        }
        mdTypeSpec token = 0;
        emit->GetTokenFromTypeSpec(type.data(), type.size(), &token);
        return token;
    }

    // ----------------------------------------------------------- metadata --

    void ReadLocals()
    {
        localTypes.clear();
        if (!body.locals) return;
        PCCOR_SIGNATURE sig;
        ULONG size;
        if (FAILED(import->GetSigFromToken(body.locals, &sig, &size))) return;
        const uint8_t* at = sig + 1;
        for (uint32_t n = ReadCompressed(at); n > 0; n--)
        {
            Sig s;
            CopyType(at, s, nullptr, nullptr);
            if (s[0] == ELEMENT_TYPE_PINNED) s.erase(0, 1);
            localTypes.push_back(s);
        }
    }

    void Save()
    {
        if (!addedLocals.empty())
        {
            // The old signature is kept as it is, modifiers and pins included.
            Bytes s{IMAGE_CEE_CS_CALLCONV_LOCAL_SIG};
            AppendCompressed(s, localTypes.size() + addedLocals.size());
            if (body.locals)
            {
                PCCOR_SIGNATURE old;
                ULONG size;
                import->GetSigFromToken(body.locals, &old, &size);
                const uint8_t* at = old + 1;
                ReadCompressed(at);
                s.append(at, old + size - at);
            }
            for (Sig& l : addedLocals) s += l;
            emit->GetTokenFromSig(s.data(), s.size(), &body.locals);
        }
        body.maxStack = std::min(body.maxStack + 8, 0xFFFF);
        Bytes to = body.Write();

        IMethodMalloc* allocator;
        if (FAILED(profiler->GetILFunctionBodyAllocator(module.id, &allocator))) return;
        void* memory = allocator->Alloc(to.size());
        allocator->Release();
        if (!memory) return;
        memcpy(memory, to.data(), to.size());
        if (FAILED(profiler->SetILFunctionBody(module.id, method, static_cast<LPCBYTE>(memory))))
        {
            totals.failed++;
            return;
        }
        totals.methods++;
        if (this->memory)
        {
            OffsetMap& map = module.offsets[method];
            for (Instruction& i : body.code) map.emplace_back(i.newOffset, i.offset);
        }
    }

    // Generic arguments and definition of the type a member is looked up on.
    mdToken Owner(mdToken parent, std::vector<Sig>& arguments)
    {
        if (TypeFromToken(parent) != mdtTypeSpec) return parent;
        PCCOR_SIGNATURE sig;
        ULONG size;
        if (FAILED(import->GetTypeSpecFromToken(parent, &sig, &size)) || sig[0] != ELEMENT_TYPE_GENERICINST) return parent;
        const uint8_t* at = sig + 2;
        mdToken type = DecodeTypeToken(ReadCompressed(at));
        for (uint32_t n = ReadCompressed(at); n > 0; n--)
        {
            Sig s;
            CopyType(at, s, nullptr, nullptr);
            arguments.push_back(s);
        }
        return type;
    }

    const Field& GetField(mdToken token)
    {
        auto found = fields.find(token);
        if (found != fields.end()) return found->second;
        Field& f = fields[token];
        mdToken parent = 0;
        WCHAR name[512];
        name[0] = 0;
        ULONG length, size = 0;
        PCCOR_SIGNATURE sig = nullptr;
        std::vector<Sig> arguments;
        mdFieldDef definition = mdFieldDefNil;
        DWORD attributes = 0;
        if (TypeFromToken(token) == mdtFieldDef)
        {
            definition = token;
            import->GetFieldProps(token, &parent, name, 512, &length, &attributes, &sig, &size, nullptr, nullptr, nullptr);
        }
        else
        {
            import->GetMemberRefProps(token, &parent, name, 512, &length, &sig, &size);
            mdToken type = Owner(parent, arguments);
            if (TypeFromToken(type) == mdtTypeDef && sig && SUCCEEDED(import->FindField(type, name, sig, size, &definition)))
                import->GetFieldProps(definition, nullptr, nullptr, 0, nullptr, &attributes, nullptr, nullptr, nullptr, nullptr, nullptr);
            else definition = mdFieldDefNil;
        }
        f.name = Narrow(name);
        f.readonly = IsFdInitOnly(attributes);
        if (!sig) return f;
        const uint8_t* at = sig + 1;
        CopyType(at, f.type, arguments.empty() ? nullptr : &arguments, nullptr);
        if (definition != mdFieldDefNil)
        {
            const void* data;
            ULONG bytes;
            f.threadStatic = import->GetCustomAttributeByName(definition, kThreadStatic, &data, &bytes) == S_OK;
        }
        return f;
    }

    const Callee& GetCallee(mdToken token)
    {
        auto found = callees.find(token);
        if (found != callees.end()) return found->second;
        Callee& c = callees[token];
        std::vector<Sig> typeArguments, methodArguments;
        PCCOR_SIGNATURE sig = nullptr;
        ULONG size = 0, length;
        mdToken target = token;
        if (TypeFromToken(token) == mdtMethodSpec)
        {
            if (FAILED(import->GetMethodSpecProps(token, &target, &sig, &size))) return c;
            const uint8_t* at = sig + 1;
            for (uint32_t n = ReadCompressed(at); n > 0; n--)
            {
                Sig s;
                CopyType(at, s, nullptr, nullptr);
                methodArguments.push_back(s);
            }
        }
        WCHAR wide[512];
        wide[0] = 0;
        mdToken parent = 0;
        DWORD attributes = 0;
        if (TypeFromToken(target) == mdtMethodDef)
        {
            if (FAILED(import->GetMethodProps(target, &parent, wide, 512, &length, &attributes, &sig, &size, nullptr, nullptr))) return c;
        }
        else if (FAILED(import->GetMemberRefProps(target, &parent, wide, 512, &length, &sig, &size))) return c;
        c.owner = Owner(parent, typeArguments);
        c.known = ReadMethodSig(sig, size, c.sig, typeArguments.empty() ? nullptr : &typeArguments, methodArguments.empty() ? nullptr : &methodArguments);

        if (IsMdPinvokeImpl(attributes))
        {
            WCHAR entry[256] = {};
            if (SUCCEEDED(import->GetPinvokeMap(target, nullptr, entry, 256, &length, nullptr)))
                for (auto& call : kSystemCalls)
                    if (Narrow(entry) == call.first) c.io = call.second;
            return c;
        }
        if (TypeFromToken(c.owner) != mdtTypeRef && TypeFromToken(c.owner) != mdtTypeDef) return c;
        std::string type = TypeName(import, c.owner), name = Narrow(wide);
        c.locks = (type == "System.Threading.Monitor" && (name == "Enter" || name == "TryEnter" || name == "Wait")) ||
                  (type == "System.Threading.Lock" && (name == "Enter" || name == "TryEnter" || name == "EnterScope")) ||
                  (type == "System.Threading.ReaderWriterLockSlim" && (name == "EnterWriteLock" || name == "EnterUpgradeableReadLock")) ||
                  (type == "System.Threading.SemaphoreSlim" && (name == "Wait" || name == "WaitAsync")) || (type == "System.Threading.WaitHandle" && name == "WaitOne");
        c.async = name == "WaitAsync";
        c.suspends = (name == "AwaitUnsafeOnCompleted" || name == "AwaitOnCompleted") && StartsWith(type.c_str(), "System.Runtime.CompilerServices.");
        for (const Edge* e : nativeEdges)
            if (name == e->method && type == e->type && c.known && IsEdge(*e, c.sig)) c.edge = e;
        c.typeObject = type == "System.Type" && name == "GetTypeFromHandle";
        if (c.sig.parameters.empty() || !IsAddress(c.sig.parameters[0])) return c;
        if (type == "System.Threading.Volatile") c.atomic = name == "Read" ? Atomic::Load : name == "Write" ? Atomic::Store : Atomic::No;
        if (type == "System.Threading.Interlocked") c.atomic = name == "Read" ? Atomic::Load : Atomic::Exchange;
        return c;
    }

    // A signature needs to say whether a type is a class or a value type, and
    // a reference to another assembly doesn't. The module's own signatures do.
    void ScanTypes()
    {
        if (typesScanned) return;
        typesScanned = true;
        HCORENUM e = nullptr;
        ULONG n, size;
        PCCOR_SIGNATURE sig;
        mdToken token;
        while (import->EnumSignatures(&e, &token, 1, &n) == S_OK && n)
            if (SUCCEEDED(import->GetSigFromToken(token, &sig, &size))) ScanMember(sig);
        import->CloseEnum(e), e = nullptr;
        while (import->EnumTypeSpecs(&e, &token, 1, &n) == S_OK && n)
            if (SUCCEEDED(import->GetTypeSpecFromToken(token, &sig, &size))) ScanType(sig);
        import->CloseEnum(e), e = nullptr;
        mdTypeDef type;
        HCORENUM types = nullptr;
        while (import->EnumTypeDefs(&types, &type, 1, &n) == S_OK && n)
        {
            while (import->EnumMethods(&e, type, &token, 1, &n) == S_OK && n)
                if (SUCCEEDED(import->GetMethodProps(token, nullptr, nullptr, 0, nullptr, nullptr, &sig, &size, nullptr, nullptr))) ScanMember(sig);
            import->CloseEnum(e), e = nullptr;
            while (import->EnumFields(&e, type, &token, 1, &n) == S_OK && n)
                if (SUCCEEDED(import->GetFieldProps(token, nullptr, nullptr, 0, nullptr, nullptr, &sig, &size, nullptr, nullptr, nullptr))) ScanMember(sig);
            import->CloseEnum(e), e = nullptr;
        }
        import->CloseEnum(types);
        for (mdToken t = mdtMemberRef | 1; SUCCEEDED(import->GetMemberRefProps(t, &token, nullptr, 0, nullptr, &sig, &size)); t++) ScanMember(sig);
    }

    void ScanMember(const uint8_t* at)
    {
        uint8_t kind = *at++;
        if ((kind & 0xF) == IMAGE_CEE_CS_CALLCONV_FIELD) { ScanType(at); return; }
        if ((kind & 0xF) == IMAGE_CEE_CS_CALLCONV_LOCAL_SIG)
        {
            for (uint32_t n = ReadCompressed(at); n > 0; n--) ScanType(at);
            return;
        }
        if (kind & 0x10) ReadCompressed(at);
        for (int n = ReadCompressed(at); n >= 0; n--)
        {
            if (*at == ELEMENT_TYPE_SENTINEL) at++;
            ScanType(at);
        }
    }

    void ScanType(const uint8_t*& at)
    {
        Sig s;
        CopyType(at, s, nullptr, nullptr);
        ScanCopy(s.data());
    }
    void ScanType(const uint8_t* const& at) { const uint8_t* p = at; ScanType(p); }

    void ScanCopy(const uint8_t* at)
    {
        while (*at == ELEMENT_TYPE_PTR || *at == ELEMENT_TYPE_BYREF || *at == ELEMENT_TYPE_SZARRAY || *at == ELEMENT_TYPE_PINNED || *at == ELEMENT_TYPE_ARRAY) at++;
        bool generic = *at == ELEMENT_TYPE_GENERICINST;
        if (generic) at++;
        if (*at != ELEMENT_TYPE_VALUETYPE && *at != ELEMENT_TYPE_CLASS) return;
        auto& set = *at == ELEMENT_TYPE_VALUETYPE ? valueTypes : classTypes;
        at++;
        set.insert(DecodeTypeToken(ReadCompressed(at)));
        if (!generic) return;
        for (uint32_t n = ReadCompressed(at); n > 0; n--)
        {
            const uint8_t* next = at;
            SkipType(next);
            ScanCopy(at);
            at = next;
        }
    }

    // Empty when it can't be told.
    const Sig& TypeSig(mdToken token)
    {
        auto found = typeSigs.find(token);
        if (found != typeSigs.end()) return found->second;
        Sig& s = typeSigs[token];
        if (TypeFromToken(token) == mdtTypeSpec)
        {
            PCCOR_SIGNATURE sig;
            ULONG size;
            if (FAILED(import->GetTypeSpecFromToken(token, &sig, &size))) return s;
            const uint8_t* at = sig;
            CopyType(at, s, nullptr, nullptr);
            return s;
        }
        static const std::map<std::string, uint8_t> primitives = {
            {"Boolean", ELEMENT_TYPE_BOOLEAN}, {"Char", ELEMENT_TYPE_CHAR}, {"SByte", ELEMENT_TYPE_I1}, {"Byte", ELEMENT_TYPE_U1},
            {"Int16", ELEMENT_TYPE_I2}, {"UInt16", ELEMENT_TYPE_U2}, {"Int32", ELEMENT_TYPE_I4}, {"UInt32", ELEMENT_TYPE_U4},
            {"Int64", ELEMENT_TYPE_I8}, {"UInt64", ELEMENT_TYPE_U8}, {"Single", ELEMENT_TYPE_R4}, {"Double", ELEMENT_TYPE_R8},
            {"IntPtr", ELEMENT_TYPE_I}, {"UIntPtr", ELEMENT_TYPE_U}, {"Object", ELEMENT_TYPE_OBJECT}, {"String", ELEMENT_TYPE_STRING}};
        std::string name = TypeName(import, token);
        if (StartsWith(name, "System."))
        {
            auto p = primitives.find(name.substr(7));
            if (p != primitives.end()) return s = Sig{p->second};
        }
        int kind = 0;
        if (TypeFromToken(token) == mdtTypeDef)
        {
            mdToken base = 0;
            import->GetTypeDefProps(token, nullptr, 0, nullptr, nullptr, &base);
            std::string of = RidFromToken(base) ? TypeName(import, base) : "";
            kind = (of == "System.ValueType" && name != "System.Enum") || of == "System.Enum" ? ELEMENT_TYPE_VALUETYPE : ELEMENT_TYPE_CLASS;
        }
        else
        {
            ScanTypes();
            if (valueTypes.count(token)) kind = ELEMENT_TYPE_VALUETYPE;
            else if (classTypes.count(token)) kind = ELEMENT_TYPE_CLASS;
        }
        if (!kind) return s;
        s.push_back(kind);
        AppendCompressed(s, EncodeTypeToken(token));
        return s;
    }

    // -------------------------------------------------- the stack's types --

    using Stack = std::vector<Sig>; // an empty signature is an unknown type

    static Sig Pop(Stack& stack)
    {
        if (stack.empty()) return Sig();
        Sig s = std::move(stack.back());
        stack.pop_back();
        return s;
    }

    // Where a value on the stack came from, to give locks a name. A name that
    // is wrong is worse than none, so everything is forgotten where branches
    // meet.
    struct Origin
    {
        LockSite::Kind kind = LockSite::Kind::Unknown;
        uint32_t token = 0;
        bool element = false;
    };
    std::vector<Origin> origins; // as long as the stack
    std::vector<Origin> localOrigins;

    std::vector<bool> BranchTargets()
    {
        std::vector<bool> targets(body.code.size());
        for (const Instruction& code : body.code)
        {
            Operand kind = Info(code.op).operand;
            if (kind == Operand::Branch1 || kind == Operand::Branch4) targets[code.operand] = true;
            for (int t : code.targets) targets[t] = true;
        }
        for (Clause& c : body.clauses)
        {
            targets[c.handlerStart] = true;
            if (c.flags & 1) targets[c.token] = true;
        }
        return targets;
    }

    // What the instruction leaves on top of the stack, if anything.
    Origin OriginOf(const Instruction& code)
    {
        uint32_t token = static_cast<uint32_t>(code.operand);
        Origin top = origins.empty() ? Origin() : origins.back();
        auto below = [&](size_t n) { return origins.size() > n ? origins[origins.size() - 1 - n] : Origin(); };
        auto argument = [&](uint32_t n) { return n == 0 && hasThis ? Origin{LockSite::Kind::This} : Origin{LockSite::Kind::Parameter, n + !hasThis}; };
        auto local = [&](uint32_t n)
        {
            return n < localOrigins.size() && localOrigins[n].kind != LockSite::Kind::Unknown ? localOrigins[n] : Origin{LockSite::Kind::Local, n};
        };
        auto element = [](Origin o)
        {
            if (o.element) return Origin();
            o.element = o.kind != LockSite::Kind::Unknown;
            return o;
        };
        switch (code.op)
        {
        case CEE_LDARG_0: case CEE_LDARG_1: case CEE_LDARG_2: case CEE_LDARG_3: return argument(code.op - CEE_LDARG_0);
        case CEE_LDARG_S: case CEE_LDARG: return argument(token);
        case CEE_LDLOC_0: case CEE_LDLOC_1: case CEE_LDLOC_2: case CEE_LDLOC_3: return local(code.op - CEE_LDLOC_0);
        case CEE_LDLOC_S: case CEE_LDLOC: return local(token);
        case CEE_LDFLD: case CEE_LDSFLD: return {LockSite::Kind::Field, token};
        case CEE_LDTOKEN: return TypeFromToken(token) == mdtTypeDef || TypeFromToken(token) == mdtTypeRef ? Origin{LockSite::Kind::Type, token} : Origin();
        case CEE_LDELEM_REF: case CEE_LDELEM: return element(below(1));
        case CEE_DUP: case CEE_CASTCLASS: return top;
        case CEE_CALL: case CEE_CALLVIRT:
        {
            const Callee& c = GetCallee(token);
            if (c.typeObject) return top;
            if (!c.known || c.sig.parameters.size() > 0 || TypeFromToken(token) == mdtMethodSpec) return {};
            return {LockSite::Kind::Result, token};
        }
        }
        return {};
    }

    void StoreOrigin(const Instruction& code)
    {
        size_t n;
        switch (code.op)
        {
        case CEE_STLOC_0: case CEE_STLOC_1: case CEE_STLOC_2: case CEE_STLOC_3: n = code.op - CEE_STLOC_0; break;
        case CEE_STLOC_S: case CEE_STLOC: case CEE_LDLOCA_S: case CEE_LDLOCA: n = code.operand; break;
        default: return;
        }
        if (n >= localOrigins.size()) return;
        bool store = code.op != CEE_LDLOCA_S && code.op != CEE_LDLOCA;
        localOrigins[n] = store && !origins.empty() ? origins.back() : Origin();
    }

    void Simulate()
    {
        size_t count = body.code.size() - 1;
        std::vector<bool> targets = BranchTargets();
        origins.clear();
        localOrigins.assign(localTypes.size(), Origin());
        std::map<size_t, Stack> at;
        for (Clause& c : body.clauses)
        {
            if (!(c.flags & 6)) at[c.handlerStart] = {kObject};
            if (c.flags & 1) at[c.token] = {kObject};
        }
        Stack stack;
        for (size_t i = 0; i < count; i++)
        {
            auto known = at.find(i);
            if (known != at.end()) stack = known->second;
            Instruction& code = body.code[i];
            if (targets[i]) origins.clear(), localOrigins.assign(localTypes.size(), Origin());
            origins.resize(stack.size());
            Visit(i, stack);
            StoreOrigin(code);
            Origin made = OriginOf(code);
            Step(i, stack);
            origins.resize(stack.size());
            // Except for dup, which leaves the one below as it was, an
            // instruction adds at most one value.
            if (!stack.empty() && strcmp(Info(code.op).push, "Push0")) origins.back() = made;
            Operand kind = Info(code.op).operand;
            if (kind == Operand::Branch4 && code.op != CEE_LEAVE) at.emplace(code.operand, stack);
            for (int t : code.targets) at.emplace(t, stack);
            Flow flow = Info(code.op).flow;
            if (flow == Flow::Branch || flow == Flow::Return || flow == Flow::Throw) stack.clear();
        }
    }

    void Step(size_t i, Stack& stack)
    {
        const Instruction& code = body.code[i];
        uint32_t token = static_cast<uint32_t>(code.operand);
        auto local = [&](size_t n) { return n < localTypes.size() ? localTypes[n] : Sig(); };
        auto argument = [&](size_t n) { return n < argumentTypes.size() ? argumentTypes[n] : Sig(); };
        switch (code.op)
        {
        case CEE_LDLOC_0: case CEE_LDLOC_1: case CEE_LDLOC_2: case CEE_LDLOC_3: stack.push_back(local(code.op - CEE_LDLOC_0)); return;
        case CEE_LDLOC_S: case CEE_LDLOC: stack.push_back(local(token)); return;
        case CEE_LDARG_0: case CEE_LDARG_1: case CEE_LDARG_2: case CEE_LDARG_3: stack.push_back(argument(code.op - CEE_LDARG_0)); return;
        case CEE_LDARG_S: case CEE_LDARG: stack.push_back(argument(token)); return;
        case CEE_LDARGA: case CEE_LDARGA_S: case CEE_LDLOCA: case CEE_LDLOCA_S: case CEE_LDSFLDA: stack.push_back(kAddress); return;
        case CEE_LDFLDA: Pop(stack); stack.push_back(kAddress); return;
        case CEE_LDELEMA: Pop(stack), Pop(stack); stack.push_back(kAddress); return;
        case CEE_UNBOX: Pop(stack); stack.push_back(kAddress); return;
        case CEE_DUP: stack.push_back(stack.empty() ? Sig() : stack.back()); return;
        case CEE_LDFLD: Pop(stack); stack.push_back(GetField(token).type); return;
        case CEE_LDSFLD: stack.push_back(GetField(token).type); return;
        case CEE_LDOBJ: case CEE_UNBOX_ANY: Pop(stack); stack.push_back(TypeSig(token)); return;
        case CEE_LDELEM: Pop(stack), Pop(stack); stack.push_back(TypeSig(token)); return;
        case CEE_ADD: case CEE_SUB: case CEE_MUL: case CEE_DIV: case CEE_DIV_UN: case CEE_REM: case CEE_REM_UN: case CEE_AND: case CEE_OR:
        case CEE_XOR: case CEE_ADD_OVF: case CEE_ADD_OVF_UN: case CEE_SUB_OVF: case CEE_SUB_OVF_UN: case CEE_MUL_OVF: case CEE_MUL_OVF_UN:
        {
            Sig b = Pop(stack), a = Pop(stack);
            stack.push_back(IsAddress(b) ? b : a);
            return;
        }
        case CEE_SHL: case CEE_SHR: case CEE_SHR_UN: Pop(stack); return;
        case CEE_NEG: case CEE_NOT: case CEE_CKFINITE: return;
        case CEE_CALL: case CEE_CALLVIRT: case CEE_NEWOBJ:
        {
            const Callee& c = GetCallee(token);
            for (size_t n = c.sig.parameters.size() + (code.op != CEE_NEWOBJ && c.sig.HasThis()); n > 0; n--) Pop(stack);
            if (code.op == CEE_NEWOBJ) stack.push_back(Created(token, c));
            else if (c.known && c.sig.result[0] != ELEMENT_TYPE_VOID) stack.push_back(c.sig.result);
            return;
        }
        case CEE_CALLI:
        {
            PCCOR_SIGNATURE blob;
            ULONG size;
            MethodSig sig;
            Pop(stack);
            if (FAILED(import->GetSigFromToken(token, &blob, &size)) || !ReadMethodSig(blob, size, sig, nullptr, nullptr)) return;
            for (size_t n = sig.parameters.size() + sig.HasThis(); n > 0; n--) Pop(stack);
            if (sig.result[0] != ELEMENT_TYPE_VOID) stack.push_back(sig.result);
            return;
        }
        case CEE_RET: case CEE_LEAVE: case CEE_ENDFINALLY: case CEE_ENDFILTER: case CEE_JMP: case CEE_THROW: case CEE_RETHROW: stack.clear(); return;
        case CEE_LDTOKEN: case CEE_ARGLIST: case CEE_MKREFANY: case CEE_REFANYTYPE:
            if (code.op == CEE_MKREFANY || code.op == CEE_REFANYTYPE) Pop(stack);
            stack.push_back(Sig());
            return;
        }
        const OpInfo& info = Info(code.op);
        for (const char* p = info.pop; (p = strstr(p, "Pop")); p += 3)
            if (p[3] != '0') Pop(stack);
        if (!strcmp(info.push, "PushI")) stack.push_back(kNativeInt);
        else if (!strcmp(info.push, "PushRef")) stack.push_back(kObject);
        else if (!strcmp(info.push, "PushI8")) stack.push_back(kInt64);
        else if (!strcmp(info.push, "PushR4")) stack.push_back(kSingle);
        else if (!strcmp(info.push, "PushR8")) stack.push_back(kDouble);
        else if (strcmp(info.push, "Push0")) stack.push_back(Sig());
    }

    Sig Created(mdToken token, const Callee& c)
    {
        mdToken parent = c.owner, target = token;
        if (TypeFromToken(target) == mdtMemberRef)
            import->GetMemberRefProps(target, &parent, nullptr, 0, nullptr, nullptr, nullptr);
        return TypeSig(parent);
    }

    // --------------------------------------------------- one instruction --

    void Visit(size_t i, const Stack& stack)
    {
        std::fill(addedInUse.begin(), addedInUse.end(), false);
        Instruction& code = body.code[i];
        uint32_t token = static_cast<uint32_t>(code.operand);
        switch (code.op)
        {
        case CEE_LDFLD: LoadField(i, token, stack); return;
        case CEE_STFLD: StoreField(i, token); return;
        case CEE_LDSFLD: LoadStatic(i, token); return;
        case CEE_LDSFLDA:
            if (statics && !GetField(token).threadStatic) Call(code.after, sigNothing, reinterpret_cast<void*>(&HookStatics));
            return;
        case CEE_STSFLD: StoreStatic(i, token); return;
        case CEE_LDIND_I1: case CEE_LDIND_U1: Load(i, Sig{ELEMENT_TYPE_U1}); return;
        case CEE_LDIND_I2: case CEE_LDIND_U2: Load(i, Sig{ELEMENT_TYPE_U2}); return;
        case CEE_LDIND_I4: case CEE_LDIND_U4: case CEE_LDIND_R4: Load(i, kInt32); return;
        case CEE_LDIND_I8: case CEE_LDIND_R8: case CEE_LDIND_I: Load(i, kInt64); return;
        case CEE_LDIND_REF: Load(i, kObject); return;
        case CEE_LDOBJ: Load(i, TypeSig(token), token); return;
        case CEE_STIND_I1: Store(i, kInt32, 1); return;
        case CEE_STIND_I2: Store(i, kInt32, 2); return;
        case CEE_STIND_I4: Store(i, kInt32, 4); return;
        case CEE_STIND_I8: Store(i, kInt64, 8); return;
        case CEE_STIND_I: Store(i, kNativeInt, 8); return;
        case CEE_STIND_R4: Store(i, kSingle, 4); return;
        case CEE_STIND_R8: Store(i, kDouble, 8); return;
        case CEE_STIND_REF: Store(i, kObject, 8); return;
        case CEE_STOBJ: Store(i, ValueType(token, stack), 0, token); return;
        case CEE_INITOBJ:
            if (memory)
            {
                Bytes& to = Start(i).before;
                AppendOp(to, CEE_DUP);
                const Sig& type = TypeSig(token);
                Access(to, i, type.empty() ? Sig{ELEMENT_TYPE_VAR} : type, token, 0, true);
            }
            return;
        case CEE_CPOBJ:
            if (memory)
            {
                Bytes& to = Start(i).before;
                int from = Temporary(kAddress);
                const Sig type = TypeSig(token).empty() ? Sig{ELEMENT_TYPE_VAR} : TypeSig(token);
                Local(to, CEE_STLOC, from);
                AppendOp(to, CEE_DUP);
                Access(to, i, type, token, 0, true);
                Local(to, CEE_LDLOC, from);
                Access(to, i, type, token, 0, false);
                Local(to, CEE_LDLOC, from);
            }
            return;
        case CEE_CPBLK: case CEE_INITBLK:
            if (memory)
            {
                Bytes& to = Start(i).before;
                bool copy = code.op == CEE_CPBLK;
                int size = Temporary(kInt32), second = Temporary(copy ? kAddress : kInt32);
                Local(to, CEE_STLOC, size);
                Local(to, CEE_STLOC, second);
                AppendOp(to, CEE_DUP);
                if (copy) Local(to, CEE_LDLOC, second);
                Local(to, CEE_LDLOC, size);
                AppendOp(to, CEE_CONV_U);
                Constant(to, &module.sites.emplace_back(Site{&module, method, code.offset, 0, 0, true}));
                Call(to, copy ? sigCopy : sigFill, copy ? reinterpret_cast<void*>(&HookCopy) : reinterpret_cast<void*>(&HookFill));
                Local(to, CEE_LDLOC, second);
                Local(to, CEE_LDLOC, size);
                totals.sites++;
            }
            return;
        case CEE_LDELEM_I1: case CEE_LDELEM_U1: LoadElement(i, Sig{ELEMENT_TYPE_U1}); return;
        case CEE_LDELEM_I2: case CEE_LDELEM_U2: LoadElement(i, Sig{ELEMENT_TYPE_U2}); return;
        case CEE_LDELEM_I4: case CEE_LDELEM_U4: case CEE_LDELEM_R4: LoadElement(i, kInt32); return;
        case CEE_LDELEM_I8: case CEE_LDELEM_R8: case CEE_LDELEM_I: LoadElement(i, kInt64); return;
        case CEE_LDELEM_REF: LoadElement(i, kObject); return;
        case CEE_LDELEM: LoadElement(i, TypeSig(token), token); return;
        case CEE_STELEM_I1: StoreElement(i, kInt32, Sig{ELEMENT_TYPE_U1}); return;
        case CEE_STELEM_I2: StoreElement(i, kInt32, Sig{ELEMENT_TYPE_U2}); return;
        case CEE_STELEM_I4: StoreElement(i, kInt32, kInt32); return;
        case CEE_STELEM_I8: StoreElement(i, kInt64, kInt64); return;
        case CEE_STELEM_I: StoreElement(i, kNativeInt, kInt64); return;
        case CEE_STELEM_R4: StoreElement(i, kSingle, kInt32); return;
        case CEE_STELEM_R8: StoreElement(i, kDouble, kInt64); return;
        case CEE_STELEM_REF: StoreElement(i, kObject, kObject); return;
        case CEE_STELEM: { Sig type = ValueType(token, stack); StoreElement(i, type, type, token); return; }
        case CEE_CALL: case CEE_CALLVIRT: CallSite(i, token); return;
#ifdef _WIN32
        // Parts of Winsock have no name to call them by. This could be one.
        case CEE_CALLI:
        {
            PCCOR_SIGNATURE sig;
            ULONG size;
            if (!atomics || !settings.sockets || FAILED(import->GetSigFromToken(token, &sig, &size))) return;
            int convention = sig[0] & IMAGE_CEE_CS_CALLCONV_MASK;
            if ((convention >= IMAGE_CEE_CS_CALLCONV_C && convention <= IMAGE_CEE_CS_CALLCONV_FASTCALL) ||
                convention == IMAGE_CEE_CS_CALLCONV_UNMANAGED) SystemCall(i, kSends | kReceives);
            return;
        }
#endif
        }
    }

    Sig ValueType(mdToken token, const Stack& stack)
    {
        const Sig& type = TypeSig(token);
        if (type.empty() && !stack.empty() && IsStruct(stack.back())) return stack.back();
        return type;
    }

    bool IsVolatile(size_t i) { return atomics && HasPrefix(i, CEE_VOLATILE); }

    // The address is on the stack. It's kept for the hook after the read.
    void AcquireAfter(size_t i, bool reference)
    {
        int address = Temporary(kAddress);
        Local(Start(i).before, CEE_STLOC, address);
        Local(body.code[i].after, CEE_LDLOC, address);
        Call(body.code[i].after, sigAddress, reference ? reinterpret_cast<void*>(&HookAcquireReference) : reinterpret_cast<void*>(&HookAcquire));
        totals.atomics++;
    }

    void ReleaseBefore(Bytes& to)
    {
        Call(to, sigAddress, reinterpret_cast<void*>(&HookRelease));
        totals.atomics++;
    }

    bool Ignored(const Field& f)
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
    bool IsCompletion(const Field& f)
    {
        return atomics && completion && (f.name == "_continuation" || f.name == "_completed");
    }

    void LoadField(size_t i, mdToken token, const Stack& stack)
    {
        const Field& f = GetField(token);
        bool isVolatile = IsVolatile(i) || IsCompletion(f);
        if (!isVolatile && (!memory || Ignored(f))) return;
        // From a struct on the stack: reading that was the memory access.
        if (stack.empty() || stack.back().empty())
        {
            totals.skipped++;
            return;
        }
        if (IsStruct(stack.back())) return;
        if (isVolatile)
        {
            Bytes& to = Start(i).before;
            AppendOp(to, CEE_DUP);
            WithToken(to, CEE_LDFLDA, token);
            AcquireAfter(i, IsReference(f.type));
            return;
        }
        Bytes& to = Start(i).before;
        AppendOp(to, CEE_DUP);
        WithToken(to, CEE_LDFLDA, token);
        Access(to, i, f.type, 0, token, false);
    }

    void StoreField(size_t i, mdToken token)
    {
        const Field& f = GetField(token);
        bool isVolatile = IsVolatile(i) || IsCompletion(f);
        if (!isVolatile && (!memory || Ignored(f))) return;
        Bytes& to = Start(i).before;
        int value = Temporary(f.type);
        Local(to, CEE_STLOC, value);
        AppendOp(to, CEE_DUP);
        WithToken(to, CEE_LDFLDA, token);
        if (isVolatile) ReleaseBefore(to);
        else Access(to, i, f.type, 0, token, true);
        Local(to, CEE_LDLOC, value);
    }

    void LoadStatic(size_t i, mdToken token)
    {
        const Field& f = GetField(token);
        if (IsVolatile(i))
        {
            WithToken(Start(i).before, CEE_LDSFLDA, token);
            AcquireAfter(i, IsReference(f.type));
        }
        if (!memory || !statics || f.threadStatic) return;
        if (IsVolatile(i) || Ignored(f))
        {
            Call(body.code[i].after, sigNothing, reinterpret_cast<void*>(&HookStatics));
            return;
        }
        Bytes& to = Start(i).before;
        WithToken(to, CEE_LDSFLDA, token);
        Call(to, sigNothing, reinterpret_cast<void*>(&HookStatics));
        Access(to, i, f.type, 0, token, false);
    }

    void StoreStatic(size_t i, mdToken token)
    {
        const Field& f = GetField(token);
        Bytes& to = Start(i).before;
        if (IsVolatile(i))
        {
            WithToken(to, CEE_LDSFLDA, token);
            ReleaseBefore(to);
            return;
        }
        if (!memory || !statics || Ignored(f)) return;
        WithToken(to, CEE_LDSFLDA, token);
        Call(to, sigNothing, reinterpret_cast<void*>(&HookStatics));
        Access(to, i, f.type, 0, token, true);
    }

    void Load(size_t i, const Sig& type, mdToken token = 0)
    {
        bool isVolatile = IsVolatile(i);
        if (!isVolatile && !memory) return;
        Bytes& to = Start(i).before;
        AppendOp(to, CEE_DUP);
        if (isVolatile) AcquireAfter(i, IsReference(type));
        else Access(to, i, type.empty() ? Sig{ELEMENT_TYPE_VAR} : type, token, 0, false);
    }

    void Store(size_t i, const Sig& type, int size, mdToken token = 0)
    {
        bool isVolatile = IsVolatile(i);
        if (!isVolatile && !memory) return;
        if (type.empty())
        {
            totals.skipped++;
            return;
        }
        Bytes& to = Start(i).before;
        int value = Temporary(type);
        Local(to, CEE_STLOC, value);
        AppendOp(to, CEE_DUP);
        static const uint8_t bySize[] = {0, ELEMENT_TYPE_U1, ELEMENT_TYPE_U2, 0, ELEMENT_TYPE_U4, 0, 0, 0, ELEMENT_TYPE_U8};
        if (isVolatile) ReleaseBefore(to);
        else Access(to, i, size ? Sig{bySize[size]} : type, token, 0, true);
        Local(to, CEE_LDLOC, value);
    }

    // `readonly.` only matters for arrays of objects, which would otherwise
    // have to be of exactly this type.
    void ElementAddress(Bytes& to, const Sig& type, mdToken token)
    {
        AppendOp(to, CEE_READONLY);
        WithToken(to, CEE_LDELEMA, token ? token : TokenOf(type));
    }

    void LoadElement(size_t i, const Sig& type, mdToken token = 0)
    {
        if (!memory) return;
        Bytes& to = Start(i).before;
        int index = Temporary(kNativeInt);
        Local(to, CEE_STLOC, index);
        AppendOp(to, CEE_DUP);
        Local(to, CEE_LDLOC, index);
        ElementAddress(to, type, token);
        Access(to, i, type.empty() ? Sig{ELEMENT_TYPE_VAR} : type, token, 0, false);
        Local(to, CEE_LDLOC, index);
    }

    void StoreElement(size_t i, const Sig& onStack, const Sig& type, mdToken token = 0)
    {
        if (!memory) return;
        if (type.empty())
        {
            totals.skipped++;
            return;
        }
        Bytes& to = Start(i).before;
        int value = Temporary(onStack);
        int index = Temporary(kNativeInt);
        Local(to, CEE_STLOC, value);
        Local(to, CEE_STLOC, index);
        AppendOp(to, CEE_DUP);
        Local(to, CEE_LDLOC, index);
        ElementAddress(to, type, token);
        Access(to, i, type, token, 0, true);
        Local(to, CEE_LDLOC, index);
        Local(to, CEE_LDLOC, value);
    }

    // As in Go: what is sent before is seen by who receives after.
    void SystemCall(size_t i, int io)
    {
        Bytes& to = Start(i).before;
        Bytes& after = body.code[i].after;
        if (io & kSends)
        {
            Constant(to, reinterpret_cast<void*>(kSockets));
            Call(to, sigAddress, reinterpret_cast<void*>(&HookRelease));
        }
        if (io & kReceives)
        {
            Constant(after, reinterpret_cast<void*>(kSockets));
            Call(after, sigAddress, reinterpret_cast<void*>(&HookAcquire));
        }
    }

    void CallSite(size_t i, mdToken token)
    {
        if (!atomics && nativeEdges.empty()) return;
        const Callee& c = GetCallee(token);
        if (c.locks && !module.framework && settings.locks && !(runtimeAsync && c.async)) NameLock(i, c);
        if (c.suspends && !module.framework && settings.locks) Call(Start(i).before, sigNothing, reinterpret_cast<void*>(&HookSuspending));
        // Everywhere, as if it were in the method that is called.
        if (c.edge) return AroundCall(i, c);
        if (!atomics) return;
        Bytes& to = Start(i).before;
        if (c.io & (kSends | kReceives) && settings.sockets) SystemCall(i, c.io);
        bool signals = c.io & kSignals && c.known && !c.sig.parameters.empty() && c.sig.parameters[0] == kNativeInt;
        if (c.atomic == Atomic::No && !signals) return;
        std::vector<int> values;
        for (size_t n = c.sig.parameters.size() - 1; n > 0; n--)
        {
            values.push_back(Temporary(c.sig.parameters[n]));
            Local(to, CEE_STLOC, values.back());
        }
        AppendOp(to, CEE_DUP);
        if (signals) Call(to, sigAddress, reinterpret_cast<void*>(&HookRelease));
        if (c.atomic == Atomic::Exchange && memory && c.known && IsNumber(c.sig.parameters[0]))
        {
            AppendOp(to, CEE_DUP);
            Site* site = &module.sites.emplace_back(Site{&module, method, body.code[i].offset, 0, static_cast<uint16_t>(SizeOf(c.sig.parameters[0].substr(1))), false, true});
            totals.sites++;
            Constant(to, site);
            Call(to, sigAddressSite, reinterpret_cast<void*>(&HookRead));
        }
        if (c.atomic == Atomic::Exchange) AppendOp(to, CEE_DUP);
        if (c.atomic == Atomic::Store || c.atomic == Atomic::Exchange) ReleaseBefore(to);
        if (c.atomic == Atomic::Load || c.atomic == Atomic::Exchange) AcquireAfter(i, c.known && !IsNumber(c.sig.parameters[0]));
        for (size_t n = values.size(); n > 0; n--) Local(to, CEE_LDLOC, values[n - 1]);
    }

    // Whether an ordinary write next to an Interlocked update of this is reported.
    // Not of references: pools of objects do that on purpose, and lose one at worst.
    static bool IsNumber(const Sig& byRef)
    {
        return byRef.size() == 2 && byRef[0] == ELEMENT_TYPE_BYREF && byRef[1] >= ELEMENT_TYPE_I1 && byRef[1] <= ELEMENT_TYPE_R8;
    }

    // For a method that has no code to put the edge in.
    void AroundCall(size_t i, const Callee& c)
    {
        std::vector<Sig> types;
        if (c.sig.HasThis()) types.push_back(kObject);
        for (const Sig& p : c.sig.parameters) types.push_back(p);
        std::vector<int> arguments;
        for (const Sig& t : types) arguments.push_back(Temporary(t));
        Bytes& to = Start(i).before;
        for (size_t n = arguments.size(); n > 0; n--) Local(to, CEE_STLOC, arguments[n - 1]);
        calling = &arguments;
        EdgeCode(to, c.edge->entry, c.sig);
        for (int a : arguments) Local(to, CEE_LDLOC, a);
        EdgeCode(body.code[i].after, c.edge->exit, c.sig);
        calling = nullptr;
    }

    // Before .NET 10, the runtime takes the lock of a synchronized method where
    // no IL shows it. So this wraps the method in a try and finally of its own.
    // For a static method the lock is the type's. Only the order is followed
    // then, and not the order with a lock on typeof.
    void Synchronized(mdTypeDef type, const MethodSig& sig, bool isStatic)
    {
        auto code = [&](Bytes& to, bool enter)
        {
            if (!isStatic) return EdgeCode(to, enter ? "La0K" : "Ur0", sig);
            Constant(to, &module.typeLocks[type]);
            Call(to, sigAddress, enter ? reinterpret_cast<void*>(&HookAcquire) : reinterpret_cast<void*>(&HookRelease));
        };
        int end = static_cast<int>(body.code.size()) - 1;
        bool returns = sig.result[0] != ELEMENT_TYPE_VOID;
        int result = 0;
        if (returns)
        {
            addedLocals.push_back(sig.result);
            addedInUse.push_back(true);
            result = localTypes.size() + addedLocals.size() - 1;
        }
        for (int i = 0; i < end; i++)
            if (body.code[i].op == CEE_RET)
            {
                if (returns) Local(body.code[i].before, CEE_STLOC, result);
                body.code[i].op = CEE_LEAVE;
                body.code[i].operand = end + 1;
            }
        Bytes enter;
        code(enter, true);
        body.entry = enter + body.entry;
        Instruction last = body.code.back(), finally = last, leave = last;
        finally.op = CEE_ENDFINALLY;
        code(finally.before, false);
        leave.op = CEE_RET;
        if (returns) Local(leave.before, CEE_LDLOC, result);
        body.code.back() = finally;
        body.code.push_back(leave);
        body.code.push_back(last);
        body.clauses.push_back({2, 0, end, end, end + 1, 0});
        changed = true;
    }

    // Tells the hooks in the method that is called where its lock came from.
    void NameLock(size_t i, const Callee& c)
    {
        size_t depth = c.sig.parameters.size() - !c.sig.HasThis(); // of the lock on the stack
        if (!c.known || depth >= origins.size()) return;
        const Origin& from = origins[origins.size() - 1 - depth];
        const LockSite* site = &module.lockSites.emplace_back(LockSite{&module, method, body.code[i].offset, from.kind, from.token, from.element});
        Bytes& to = Start(i).before;
        Constant(to, site);
        Call(to, sigSite, reinterpret_cast<void*>(&HookLockSite));
    }

    // -------------------------------------------------------------- edges --

    void AddEdge(const Edge& edge, const MethodSig& sig)
    {
        Bytes entry;
        EdgeCode(entry, edge.entry, sig);
        body.entry = entry + body.entry;
        for (size_t i = 0; i + 1 < body.code.size(); i++)
            if (body.code[i].op == CEE_RET) EdgeCode(Start(i).before, edge.exit, sig);
    }

    // For a Task<bool> on the stack: adds whether it is over and its result is true.
    void Succeeded(Bytes& to)
    {
        static const WCHAR task[] = {'S', 'y', 's', 't', 'e', 'm', '.', 'T', 'h', 'r', 'e', 'a', 'd', 'i', 'n', 'g', '.', 'T', 'a', 's', 'k', 's', '.', 'T', 'a', 's', 'k', 0};
        static const WCHAR generic[] = {'S', 'y', 's', 't', 'e', 'm', '.', 'T', 'h', 'r', 'e', 'a', 'd', 'i', 'n', 'g', '.', 'T', 'a', 's', 'k', 's', '.', 'T', 'a', 's', 'k', '`', '1', 0};
        static const WCHAR over[] = {'g', 'e', 't', '_', 'I', 's', 'C', 'o', 'm', 'p', 'l', 'e', 't', 'e', 'd', 'S', 'u', 'c', 'c', 'e', 's', 's', 'f', 'u', 'l', 'l', 'y', 0};
        static const WCHAR result[] = {'g', 'e', 't', '_', 'R', 'e', 's', 'u', 'l', 't', 0};
        const COR_SIGNATURE overSig[] = {IMAGE_CEE_CS_CALLCONV_HASTHIS, 0, ELEMENT_TYPE_BOOLEAN}, resultSig[] = {IMAGE_CEE_CS_CALLCONV_HASTHIS, 0, ELEMENT_TYPE_VAR, 0};
        mdTypeDef type = 0, genericType = 0;
        mdMethodDef isOver = 0;
        mdMemberRef getResult = 0;
        mdTypeSpec ofBool = 0;
        import->FindTypeDefByName(task, mdTokenNil, &type);
        import->FindTypeDefByName(generic, mdTokenNil, &genericType);
        import->FindMethod(type, over, overSig, sizeof(overSig), &isOver);
        Bytes spec;
        spec.push_back(ELEMENT_TYPE_GENERICINST), spec.push_back(ELEMENT_TYPE_CLASS);
        AppendCompressed(spec, EncodeTypeToken(genericType));
        spec.push_back(1), spec.push_back(ELEMENT_TYPE_BOOLEAN);
        emit->GetTokenFromTypeSpec(spec.data(), spec.size(), &ofBool);
        emit->DefineMemberRef(ofBool, result, resultSig, sizeof(resultSig), &getResult);
        if (!isOver || !getResult) return AppendOp(to, CEE_LDC_I4_0);
        AppendOp(to, CEE_DUP);
        WithToken(to, CEE_CALL, isOver);
        AppendOp(to, CEE_BRFALSE_S), to.push_back(8);
        AppendOp(to, CEE_DUP);
        WithToken(to, CEE_CALL, getResult);
        AppendOp(to, CEE_BR_S), to.push_back(1);
        AppendOp(to, CEE_LDC_I4_0);
    }

    // A CancellationToken is only a reference to its source.
    static void Cancellation(Bytes& to, int argument)
    {
        AppendOp(to, CEE_LDARGA);
        Append16(to, argument);
        AppendOp(to, CEE_LDIND_REF);
    }

    void EdgeCode(Bytes& to, const char* what, const MethodSig& sig)
    {
        auto call = [&](mdSignature s, auto* f) { Call(to, s, reinterpret_cast<void*>(f)); };
        for (; *what; what++)
            switch (*what)
            {
            case 'r': Argument(to, *++what - '0'); call(sigObject, &HookRelease); break;
            case 'a': Argument(to, *++what - '0'); call(sigObject, &HookAcquire); break;
            case 'R': Argument(to, *++what - '0'); call(sigAddress, &HookRelease); break;
            case 'A': Argument(to, *++what - '0'); call(sigAddress, &HookAcquire); break;
            case 'E': Argument(to, *++what - '0'); call(sigAddress, &HookAcquireThrough); break;
            case 'i': AppendOp(to, CEE_DUP); Argument(to, 0); call(sigIfObject, &HookAcquireIf); break;
            case 't': AppendOp(to, CEE_DUP); call(sigObject, &HookAcquire); break;
            case 's':
                AppendOp(to, CEE_DUP);
                AppendOp(to, CEE_LDARGA);
                Append16(to, 0);
                Argument(to, 1);
                call(sigWaitedMany, &HookWaitedMany);
                break;
            case 'o': AppendOp(to, CEE_DUP); Argument(to, *++what - '0'); call(sigIfAddress, &HookWaited); break;
            case 'h': Argument(to, sig.parameters.size() - 1); AppendOp(to, CEE_LDIND_U1); Argument(to, 0); call(sigIfObject, &HookMonitorTaken); break;
            case 'H': Argument(to, 0); call(sigObject, &HookMonitorFree); break;
            case 'e': call(sigNothing, &HookThreadEnds); break;
            case 'j': AppendOp(to, CEE_DUP); Argument(to, 0); call(sigIfObject, &HookWriterTaken); break;
            case 'J': AppendOp(to, CEE_DUP); Argument(to, 0); call(sigIfObject, &HookUpgraderTaken); break;
            case 'q': Argument(to, 0); call(sigObject, &HookReaderLeaves); break;
            case 'Q': Argument(to, 0); call(sigObject, &HookUpgraderLeaves); break;
            case 'L': Argument(to, 0); call(sigObject, &HookLockAsk); break;
            case 'T': Argument(to, 0); call(sigObject, &HookLockTry); break;
            case 'N': Argument(to, 0); Argument(to, 1); call(sigObjectTime, &HookLockTryFor); break;
            case 'K': Argument(to, 0); call(sigObject, &HookLockTaken); break;
            case 'k': AppendOp(to, CEE_DUP); Argument(to, 0); call(sigIfObject, &HookLockTakenIf); break;
            case 'b':
                for (bool lock : {false, true})
                {
                    Argument(to, sig.parameters.size() - 1);
                    AppendOp(to, CEE_LDIND_U1);
                    Argument(to, 0);
                    if (lock) call(sigIfObject, &HookLockTakenIf);
                    else call(sigIfObject, &HookAcquireIf);
                }
                break;
            case 'U': Argument(to, 0); call(sigObject, &HookLockFree); break;
            case 'S':
                Argument(to, 0), Argument(to, 1);
                AppendOp(to, CEE_CONV_I4);
                Cancellation(to, 2);
                call(sigSemaphore, &HookSemaphoreAsk);
                break;
            case 'M': Argument(to, 0), Argument(to, 1), AppendOp(to, CEE_LDNULL); call(sigSemaphore, &HookSemaphoreAsk); break;
            case 'O': Argument(to, 0), Argument(to, 1); call(sigObjectTime, &HookSemaphoreMade); break;
            case 'u': Argument(to, 0), Argument(to, 1); call(sigObjectTime, &HookSemaphoreFree); break;
            case '!': call(sigNothing, &HookSemaphoreFreed); break;
            case 'l': Argument(to, 0); call(sigObject, &HookSemaphoreAskAsync); break;
            case '+': AppendOp(to, CEE_DUP), Argument(to, 0); call(sigTwoObjects, &HookSemaphoreQueued); break;
            case '-': Argument(to, 0), Argument(to, 1); call(sigTwoObjects, &HookSemaphoreUnqueued); break;
            case '>': AppendOp(to, CEE_DUP); call(sigObject, &HookSuspended); break;
            case '=': Argument(to, 0); call(sigObject, &HookTaskRead); break;
            case '<': Argument(to, 0); call(sigObject, &HookTaskEnded); break;
            case 'g': AppendOp(to, CEE_DUP); call(sigObject, &HookSemaphoreResult); Succeeded(to); Argument(to, 0); call(sigIfObject, &HookSemaphoreTakenAsync); break;
            case 'v': Argument(to, 0); call(sigObject, &HookMutexMade); break;
            case 'W': Argument(to, 0); call(sigObject, &HookLockWait); break;
            case 'w': Argument(to, 0); call(sigObject, &HookLockWaited); break;
            case '[': Argument(to, *++what - '0'); call(sigObject, &HookRun); break;
            case ']': Argument(to, *++what - '0'); call(sigObject, &HookRunDone); break;
            case '{': Argument(to, *++what - '0'); call(sigAddress, &HookRunThrough); break;
            case 'D': Argument(to, *++what - '0'); Argument(to, *++what - '0'); call(sigTwoObjects, &HookDepends); break;
            case 'd': Argument(to, 1), Argument(to, 0); call(sigTwoObjects, &HookAwaits); break;
            case 'C': Argument(to, 1); Argument(to, 0); Cancellation(to, 3); call(sigThreeObjects, &HookContinues); break;
            case 'P': Argument(to, 0); Argument(to, 1); call(sigObjectTime, &HookThreadWait); break;
            case 'Y': Argument(to, 1); Cancellation(to, 2); call(sigIfObject, &HookTaskWait); break;
            case 'V': Argument(to, 0); call(sigObject, &HookTaskAwaited); break;
            case 'G': Argument(to, 0); call(sigObject, &HookGather); break;
            case 'y': call(sigNothing, &HookTaskWaited); break;
            case 'x': call(sigNothing, &HookLocksIgnore); break;
            case 'X': call(sigNothing, &HookLocksFollow); break;
            case '(': call(sigNothing, &HookIgnoreEnter); break;
            case ')': call(sigNothing, &HookIgnoreLeave); break;
            case 'f': Constant(to, reinterpret_cast<void*>(kFreedMemory)); call(sigAddress, &HookRelease); break;
            case 'm': Constant(to, reinterpret_cast<void*>(kFreedMemory)); call(sigAddress, &HookAcquire); break;
            case 'c':
                Argument(to, 0), Argument(to, 1), Argument(to, 2);
                AppendOp(to, CEE_CONV_U);
                Constant(to, &module.sites.emplace_back(Site{&module, method, 0, 0, 0, true}));
                call(sigCopy, &HookCopy);
                break;
            case 'z': case 'Z': case 'F': case 'B':
                Argument(to, 0), Argument(to, *what == 'B' ? 2 : 1);
                if (*what == 'B') AppendOp(to, CEE_CONV_U);
                if (*what == 'Z') AppendOp(to, CEE_LDC_I4_8), AppendOp(to, CEE_MUL);
                if (*what == 'F')
                {
                    WithToken(to, CEE_SIZEOF, TokenOf(Sig{ELEMENT_TYPE_MVAR, 0}));
                    AppendOp(to, CEE_CONV_U), AppendOp(to, CEE_MUL);
                }
                Constant(to, &module.sites.emplace_back(Site{&module, method, 0, 0, 0, true}));
                call(sigFill, &HookFill);
                break;
            }
    }
};

bool Matches(const std::vector<std::string>& patterns, const std::string& name)
{
    for (const std::string& p : patterns)
        if (!p.empty() && (p.back() == '*' ? name.compare(0, p.size() - 1, p, 0, p.size() - 1) == 0 : name == p)) return true;
    return false;
}
}

std::unique_ptr<ModuleInfo> InstrumentModule(ICorProfilerInfo10* profiler, ModuleID id, const Settings& settings, Totals& totals)
{
    static std::string frameworkDirectory;
    WCHAR wide[4096];
    wide[0] = 0;
    ULONG length;
    DWORD flags = 0;
    AssemblyID assembly;
    if (FAILED(profiler->GetModuleInfo2(id, nullptr, 4096, &length, wide, &assembly, &flags))) return nullptr;
    if (flags & (COR_PRF_MODULE_DYNAMIC | COR_PRF_MODULE_RESOURCE)) return nullptr;

    auto module = std::make_unique<ModuleInfo>();
    module->id = id;
    module->path = Narrow(wide);
    WCHAR name[1024];
    name[0] = 0;
    if (SUCCEEDED(profiler->GetAssemblyInfo(assembly, 1024, &length, name, nullptr, nullptr))) module->name = Narrow(name);
    if (FAILED(profiler->GetModuleMetaData(id, ofRead | ofWrite, IID_IMetaDataImport2, module->import.Receive<IUnknown>())) ||
        FAILED(module->emit.QueryFrom(module->import.Get(), IID_IMetaDataEmit)))
    {
        totals.failed++;
        return nullptr;
    }

    std::string directory = module->path.substr(0, module->path.find_last_of("/\\") + 1);
    std::replace(directory.begin(), directory.end(), '\\', '/'); // Windows
    if (module->name == "System.Private.CoreLib") frameworkDirectory = directory;
    module->framework = module->name == "System.Private.CoreLib" || (directory == frameworkDirectory && directory.find("/shared/") != std::string::npos) ||
                        directory.find("/shared/Microsoft.") != std::string::npos || StartsWith(module->name, "System.") ||
                        StartsWith(module->name, "Microsoft.") || Matches(settings.exclude, module->name);
    if (module->name != "System.Private.CoreLib" && Matches(settings.include, module->name)) module->framework = false;

    totals.modules++;
    Rewriter(profiler, *module, settings, totals).Run();
    return module;
}
}
