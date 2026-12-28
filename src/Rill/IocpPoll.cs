using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Rill;

// One IOCP per home worker. A stolen turn may issue I/O, but the socket
// remains associated with its original port for its entire lifetime.
internal sealed class IocpPoll : CompletionPoller
{
    const int Pending = 997, NotFound = 1168, WaitTimeout = 258;
    const uint StatusCancelled = 0xc0000120; // NTSTATUS in OVERLAPPED.Internal
    const nuint WakeKey = 0, SocketKey = 1, FailedKey = 2;
    const int OverlappedBytes = CompletionPool.OverlappedBytes;

    [StructLayout(LayoutKind.Sequential)]
    struct Buffer { public uint Length; public nint Address; }

    [StructLayout(LayoutKind.Sequential)]
    struct Entry { public nuint Key; public nint Overlapped; public nuint Reserved; public uint Bytes; }

    [DllImport("kernel32", SetLastError = true)]
    static extern nint CreateIoCompletionPort(nint file, nint existing, nuint key, uint concurrency);
    [DllImport("kernel32", SetLastError = true)]
    static extern int GetQueuedCompletionStatusEx(nint port, ref Entry entries, uint capacity, out uint count,
        uint timeout, int alertable);
    [DllImport("kernel32", SetLastError = true)]
    static extern int PostQueuedCompletionStatus(nint port, uint bytes, nuint key, nint overlapped);
    [DllImport("kernel32", SetLastError = true)]
    static extern int CancelIoEx(nint file, nint overlapped);
    [DllImport("kernel32")]
    static extern int CloseHandle(nint handle);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int WSARecv(nint socket, in Buffer buffer, uint count, nint received, ref uint flags,
        nint overlapped, nint callback);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int WSASend(nint socket, in Buffer buffer, uint count, nint sent, uint flags,
        nint overlapped, nint callback);

    // Only the port owner dequeues. Reuse the entry array across waits.
    readonly Entry[] entries = new Entry[Options.MaxEventsPerPoll];
    nint port;
    int wakePosted;
    internal long Batches { get; private set; }
    internal long Completed { get; private set; }

    internal IocpPoll(CompletionPool pool, bool postOnly = false) : base(pool, postOnly)
    {
        if (!OperatingSystem.IsWindows() || !Environment.Is64BitProcess)
            throw new PlatformNotSupportedException();
        port = CreateIoCompletionPort(-1, 0, 0, 1);
        if (port == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    protected override void Submit(nint fd, bool first, ulong token, CompletionKind kind, nint address, int length)
    {
        if (first && CreateIoCompletionPort(fd, port, SocketKey, 1) != port)
            throw new Win32Exception(Marshal.GetLastPInvokeError());

        // Winsock captures WSABUF during submission. Only its payload and
        // OVERLAPPED must remain pinned until the port returns the packet.
        var buffer = new Buffer { Length = (uint)length, Address = length == 0 ? 0 : address };
        nint operation = address - CompletionPool.DataOffset;
        uint flags = 0;
        int rc = kind switch
        {
            CompletionKind.Receive or CompletionKind.PollRead => WSARecv(fd, in buffer, 1, 0, ref flags, operation, 0),
            CompletionKind.Send => WSASend(fd, in buffer, 1, 0, 0, operation, 0),
            _ => throw new NotSupportedException("Unexpected IOCP operation")
        };
        // Skip-on-success is disabled. Both immediate success and pending
        // owe exactly one kernel packet. Only immediate failure owes none.
        if (rc != 0 && Marshal.GetLastPInvokeError() != Pending &&
            PostQueuedCompletionStatus(port, 0, FailedKey, operation) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    protected override void Cancel(nint fd, ulong token, nint address)
    {
        // The original packet retires the slot, even when cancellation
        // wins or the operation already completed before this request.
        if (CancelIoEx(fd, address - CompletionPool.DataOffset) == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            if (error != NotFound) throw new Win32Exception(error);
        }
    }

    internal override void Wake()
    {
        if (Interlocked.Exchange(ref wakePosted, 1) != 0) return;
        if (PostQueuedCompletionStatus(port, 0, WakeKey, 0) != 0) return;
        Volatile.Write(ref wakePosted, 0);
        throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    protected override int Receive(Span<long> output, int timeoutUs)
    {
        uint capacity = (uint)Math.Min(output.Length, entries.Length);
        if (GetQueuedCompletionStatusEx(port, ref entries[0], capacity, out uint count, (uint)Ms(timeoutUs), 0) == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            if (error == WaitTimeout) return 0;
            throw new Win32Exception(error);
        }

        int n = 0;
        for (int i = 0; i < count; i++)
        {
            ref readonly var e = ref entries[i];
            if (e.Key == WakeKey)
            {
                Volatile.Write(ref wakePosted, 0);
                continue;
            }
            // A successful dequeue can contain individually failed I/Os.
            // Read status at offset zero in OVERLAPPED. The similarly named
            // field in OVERLAPPED_ENTRY is reserved. The token follows it
            // in the same pinned cell.
            if (e.Overlapped == 0 || e.Key is not (SocketKey or FailedKey))
                throw new IOException("Unexpected IOCP packet");
            ulong token = unchecked((ulong)Marshal.ReadInt64(e.Overlapped, OverlappedBytes));
            int result = e.Key == FailedKey ? -1 : unchecked((uint)Marshal.ReadInt32(e.Overlapped)) switch
            {
                0 => checked((int)e.Bytes),
                StatusCancelled => Retry,
                _ => -1
            };
            output[n++] = Complete(token, result);
        }
        if (n != 0) Batches++;
        Completed += n;
        return n;
    }

    public override void Dispose()
    {
        nint handle = Interlocked.Exchange(ref port, 0);
        if (handle != 0) CloseHandle(handle);
    }
}
