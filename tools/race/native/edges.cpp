#include "edges.h"

namespace race
{
namespace
{
constexpr auto edges = std::to_array<Edge>({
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
});

// A mistake in the table is an error in the build: each letter has to mean something,
// and each digit has to be the number of an argument.
constexpr bool IsWellFormed(std::string_view code, int arguments)
{
    constexpr std::string_view alone = "iteshHejJqQLTNKkbUSMOu!l+->=<gvWwdCPYVGyxX()fmczZFB", takesOne = "raREAo[]{", takesTwo = "D";
    auto has = [](std::string_view letters, char c) { return letters.find(c) != letters.npos; };
    for (size_t i = 0; i < code.size(); i++)
    {
        int digits = has(takesOne, code[i]) ? 1 : has(takesTwo, code[i]) ? 2 : 0;
        if (!digits && !has(alone, code[i])) return false;
        for (; digits > 0; digits--)
            if (++i >= code.size() || code[i] < '0' || code[i] >= '0' + arguments) return false;
    }
    return true;
}
static_assert(std::ranges::all_of(edges, [](const Edge& e)
{ return e.from <= e.to && IsWellFormed(e.entry, e.parameters + 1) && IsWellFormed(e.exit, e.parameters + 1); }));

// Their atomics aren't followed. The first group is described by the edges
// above. The thread pool's counters are touched by every thread all the time,
// and would hide most races between work items.
constexpr auto opaque = std::to_array<std::string_view>({
    "System.Threading.Interlocked", "System.Threading.Volatile", "System.Threading.ObjectHeader",
    "System.Threading.WaitSubsystem", "System.Threading.LowLevel", "System.Threading.PortableThreadPool",
    "System.Threading.ThreadPoolWorkQueue", "System.Threading.ThreadPool", "System.Threading.ThreadInt64PersistentCounter",
    "System.Runtime.InteropServices.SafeHandle", // counts who uses it, which orders nobody
    "System.Threading.ReaderWriterLockSlim", // its own spin lock would order readers with each other
    "System.Diagnostics.Tracing.",
});

constexpr auto systemCalls = std::to_array<std::pair<std::string_view, int>>({
    {"send", kSends}, {"sendto", kSends}, {"sendmsg", kSends}, {"sendmmsg", kSends}, {"write", kSends}, {"writev", kSends}, {"sendfile", kSends},
    {"connect", kSends}, {"shutdown", kSends}, {"close", kSends}, {"recv", kReceives}, {"recvfrom", kReceives}, {"recvmsg", kReceives},
    {"recvmmsg", kReceives}, {"read", kReceives}, {"readv", kReceives}, {"accept", kReceives}, {"accept4", kReceives}, {"epoll_wait", kReceives},
    {"epoll_pwait", kReceives}, {"epoll_pwait2", kReceives}, {"epoll_ctl", kSends}, {"eventfd_write", kSends}, {"eventfd_read", kReceives},
    {"poll", kReceives}, {"ppoll", kReceives}, {"kevent", kBoth}, {"kevent64", kBoth}, {"io_uring_enter", kBoth}, {"syscall", kBoth},
    {"SystemNative_Send", kSends}, {"SystemNative_SendMessage", kSends}, {"SystemNative_Write", kSends}, {"SystemNative_Connect", kSends},
    {"SystemNative_Shutdown", kSends}, {"SystemNative_Receive", kReceives}, {"SystemNative_ReceiveMessage", kReceives},
    {"SystemNative_Read", kReceives}, {"SystemNative_Accept", kReceives}, {"SystemNative_WaitForSocketEvents", kReceives},
    {"SystemNative_TryChangeSocketEventRegistration", kSends},
    // Windows. What starts an overlapped operation orders the code before it
    // with the code that sees it complete, whichever way the data goes.
    {"closesocket", kSends}, {"select", kReceives}, {"WSAPoll", kReceives}, {"WSAConnect", kSends}, {"WSASend", kBoth}, {"WSASendTo", kBoth},
    {"WSASendMsg", kBoth}, {"WSARecv", kBoth}, {"WSARecvFrom", kBoth}, {"WSARecvMsg", kBoth}, {"AcceptEx", kBoth}, {"ConnectEx", kBoth},
    {"TransmitFile", kBoth}, {"WSAEventSelect", kSends}, {"WSAEnumNetworkEvents", kReceives}, {"WSAGetOverlappedResult", kReceives},
    {"ReadFile", kBoth}, {"WriteFile", kBoth}, {"ReadFileScatter", kBoth}, {"WriteFileGather", kBoth}, {"DeviceIoControl", kBoth},
    {"ConnectNamedPipe", kBoth}, {"GetOverlappedResult", kReceives}, {"GetOverlappedResultEx", kReceives}, {"CreateIoCompletionPort", kSends},
    {"PostQueuedCompletionStatus", kSends}, {"GetQueuedCompletionStatus", kReceives}, {"GetQueuedCompletionStatusEx", kReceives},
    {"CancelIoEx", kSends}, {"SetEvent", kSignals}, {"ReleaseSemaphore", kSignals}, {"ReleaseMutex", kSignals},
});
}

std::span<const Edge> Edges() { return edges; }

bool Edge::Describes(const MethodSig& sig) const
{
    if (sig.parameters.size() != static_cast<size_t>(parameters)) return false;
    auto is = [&](size_t n, const Sig& s) { return n < sig.parameters.size() && sig.parameters[n] == s; };
    if (type == "System.Buffer") return !sig.generic; // the other counts elements
    if (method == "Fill") return sig.generic == entry.starts_with('F');
    if (type == "System.Threading.SemaphoreSlim" && (method == "Wait" || method == "WaitAsync")) return is(0, kInt32);
    if (method == "Join") return is(0, kInt32);
    if (type == "System.Threading.WaitSubsystem") return is(0, kNativeInt);
    // Overloads with as many parameters: the ones on objects and handles.
    if (type == "System.Threading.Monitor")
    {
        if (!is(0, kObject)) return false;
        if (parameters == 1) return true;
        if (!is(1, kInt32) && sig.parameters[1][0] != ELEMENT_TYPE_BYREF) return false;
        return parameters != 2 || method != "TryEnter" || exit.starts_with('i') == is(1, kInt32);
    }
    return true;
}

bool IsOpaque(std::string_view type)
{
    return std::ranges::any_of(opaque, [&](std::string_view start) { return type.starts_with(start); });
}

int SystemCallDoes(std::string_view name)
{
    auto call = std::ranges::find(systemCalls, name, &std::pair<std::string_view, int>::first);
    return call == systemCalls.end() ? 0 : call->second;
}
}
