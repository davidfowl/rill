using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Rill;

// RIO sockets reject FIONBIO. Use registered sockets for both ends of
// AcceptEx. Only the acceptor thread uses this port.
internal sealed class RioAccept : IDisposable
{
    const uint AddressBytes = 16 + 16; // IPv4 sockaddr plus AcceptEx padding.
    const int Pending = 997, Timeout = 258, Aborted = 995, NotFound = 1168;
    const int StopCheckMs = 50;
    [DllImport("mswsock", SetLastError = true)]
    static extern int AcceptEx(nint listener, nint socket, nint buffer, uint initial, uint local, uint remote,
        out uint received, nint overlapped);
    [DllImport("kernel32", SetLastError = true)]
    static extern nint CreateIoCompletionPort(nint fd, nint existing, nint key, uint concurrency);
    [DllImport("kernel32", SetLastError = true)]
    static extern int GetQueuedCompletionStatus(nint port, out uint bytes, out nint key, out nint overlapped, uint timeout);
    [DllImport("kernel32", SetLastError = true)]
    static extern int CancelIoEx(nint fd, nint overlapped);
    [DllImport("kernel32")]
    static extern int CloseHandle(nint handle);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int setsockopt(nint s, int level, int key, in nint value, int len);

    readonly nint listener, port;
    readonly Func<bool> stopping;
    // Pinned for the listener's lifetime, so keep it out of the young generations.
    readonly byte[] storage = GC.AllocateArray<byte>(CompletionPool.OverlappedBytes + 2 * (int)AddressBytes, pinned: true);
    GCHandle pin;
    bool pending;

    readonly int keepAliveSeconds;
    internal RioAccept(nint listener, Func<bool> stopping, int keepAliveSeconds = 0)
    {
        this.keepAliveSeconds = keepAliveSeconds;
        this.listener = listener;
        this.stopping = stopping;
        port = CreateIoCompletionPort(listener, 0, 1, 1);
        if (port == 0) throw new Win32Exception(Native.Error);
        pin = GCHandle.Alloc(storage, GCHandleType.Pinned);
    }

    internal nint Next()
    {
        nint fd = RioQueue.Socket();
        bool admitted = false;
        try
        {
            Array.Clear(storage);
            nint operation = pin.AddrOfPinnedObject();
            int result = AcceptEx(listener, fd, operation + CompletionPool.OverlappedBytes, 0,
                AddressBytes, AddressBytes, out _, operation);
            if (result == 0 && Native.Error != Pending)
            {
                int code = Native.Error;
                if (Native.RetryAccept(code)) return -1;
                throw new Win32Exception(code);
            }
            pending = true;
            bool cancelled = false;
            while (pending)
            {
                int ok = GetQueuedCompletionStatus(port, out _, out var key, out var ptr, StopCheckMs);
                int error = ok == 0 ? Native.Error : 0;
                if (ptr == 0 && error == Timeout)
                {
                    if (stopping() && !cancelled)
                    {
                        if (CancelIoEx(listener, operation) == 0 && Native.Error != NotFound)
                            throw new Win32Exception(Native.Error);
                        cancelled = true;
                    }
                    continue;
                }
                if (ptr != operation || key != 1) throw new IOException($"Unexpected AcceptEx packet ({error})");
                pending = false;
                // A client that resets before the accept completes surfaces as
                // NETNAME_DELETED or CONNECTION_ABORTED through the port.
                if (stopping() || error is Aborted or 64 or 1236 || Native.RetryAccept(error)) return -1;
                if (error != 0) throw new Win32Exception(error);
            }
            // Both calls fail on this socket alone if its peer is already gone.
            if (setsockopt(fd, 0xffff, 0x700B, listener, IntPtr.Size) != 0) return -1; // SO_UPDATE_ACCEPT_CONTEXT
            try
            {
                Native.Option(fd, 6, 1, 1); // TCP_NODELAY
                Native.KeepAlive(fd, keepAliveSeconds);
            }
            catch (Win32Exception) { return -1; }
            admitted = true;
            return fd;
        }
        finally { if (!admitted) Native.Close(fd); }
    }

    public void Dispose()
    {
        CloseHandle(port);
        if (!pending && pin.IsAllocated) pin.Free();
    }
}
