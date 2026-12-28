using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Rill;

// Single owner. One request queue per socket, one shared completion queue,
// one notification OVERLAPPED and an independent control key on the port.
internal sealed class RioQueue : IDisposable
{
    const uint RegisteredOverlapped = 0x101, MultipleExtensionFunctions = 0xc8000024;
    const int WaitTimeout = 258;
    const nint NotifyKey = 1, WakeKey = 2;
    internal const int MaxBulkBytes = 1 << 20;

    [StructLayout(LayoutKind.Sequential)]
    internal struct Result { internal int Status; internal uint Bytes; internal ulong Socket, Request; }
    [StructLayout(LayoutKind.Sequential)]
    struct Buffer { internal nint Id; internal uint Offset, Length; }
    [StructLayout(LayoutKind.Sequential)]
    struct Notification { internal int Type; internal nint Port, Key, Overlapped; }
    [StructLayout(LayoutKind.Sequential)]
    struct Table
    {
        internal uint Size;
        internal nint Receive, ReceiveEx, Send, SendEx, CloseCQ, CreateCQ, CreateRQ;
        internal nint Dequeue, Deregister, Notify, Register, ResizeCQ, ResizeRQ;
    }

    [DllImport("ws2_32", SetLastError = true)]
    static extern nint WSASocketW(int af, int type, int protocol, nint info, uint group, uint flags);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int WSAIoctl(nint fd, uint code, in Guid input, uint size, out Table table,
        uint capacity, out uint returned, nint overlapped, nint routine);
    [DllImport("kernel32", SetLastError = true)]
    static extern nint CreateIoCompletionPort(nint fd, nint existing, nint key, uint concurrency);
    [DllImport("kernel32", SetLastError = true)]
    static extern int GetQueuedCompletionStatus(nint port, out uint bytes, out nint key, out nint overlapped, int timeout);
    [DllImport("kernel32", SetLastError = true)]
    static extern int PostQueuedCompletionStatus(nint port, uint bytes, nint key, nint overlapped);
    [DllImport("kernel32")]
    static extern int CloseHandle(nint handle);

    [UnmanagedFunctionPointer(CallingConvention.Winapi, SetLastError = true)]
    delegate int Submit(nint rq, in Buffer buffer, uint count, uint flags, ulong token);
    [UnmanagedFunctionPointer(CallingConvention.Winapi, SetLastError = true)]
    delegate nint CreateCQ(uint capacity, in Notification completion);
    [UnmanagedFunctionPointer(CallingConvention.Winapi, SetLastError = true)]
    delegate nint CreateRQ(nint socket, uint receives, uint readBuffers, uint sends, uint writeBuffers,
        nint readCQ, nint writeCQ, ulong context);
    [UnmanagedFunctionPointer(CallingConvention.Winapi, SetLastError = true)]
    delegate nint Register(nint address, uint size);
    delegate void Release(nint handle);
    delegate int Notify(nint cq);
    delegate uint Dequeue(nint cq, ref Result first, uint capacity);

    readonly Submit send, receive;
    readonly CreateRQ create;
    readonly Register register;
    readonly Release close, deregister;
    readonly Notify notify;
    readonly Dequeue dequeue;
    readonly Stack<Slice> sends = new(), reads = new(), bulk = new();
    readonly List<Page> pages = [];
    readonly int receiveBytes, bulkBytes;
    GCHandle notification;
    nint port, cq;
    bool armed;
    int wake;
    internal long Notifications { get; private set; }
    internal long Waits { get; private set; }
    internal long Dequeues { get; private set; }
    internal int RegisteredBytes { get; private set; }
    internal int ReceiveBytes => receiveBytes;
    internal int BulkBytes => bulkBytes;

    internal static nint Socket()
    {
        if (!Native.Win || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("Windows x64 registered I/O only");
        var fd = WSASocketW(2, 1, 6, 0, 0, RegisteredOverlapped);
        return fd == -1 ? throw new Win32Exception(Native.Error) : fd;
    }

    // Receives share pages in equal ranges. An ordinary send owns one page.
    // A bulk send owns one larger registration, rented only for long output.
    internal RioQueue(int capacity, int receiveBytes = CompletionPool.InlineBytes, int bulkBytes = 0)
    {
        int page = Environment.SystemPageSize;
        if (receiveBytes < CompletionPool.InlineBytes || receiveBytes > page || !int.IsPow2(receiveBytes))
            throw new ArgumentOutOfRangeException(nameof(receiveBytes));
        if (bulkBytes != 0 && (bulkBytes <= page || bulkBytes > MaxBulkBytes || bulkBytes % page != 0))
            throw new ArgumentOutOfRangeException(nameof(bulkBytes));
        this.receiveBytes = receiveBytes;
        this.bulkBytes = bulkBytes;
        var fd = Socket();
        try
        {
            Guid id = new("8509e081-96dd-4005-b165-9e2ee8c79e3f");
            uint size = (uint)Marshal.SizeOf<Table>();
            Native.Check(WSAIoctl(fd, MultipleExtensionFunctions, id, 16, out var table, size, out uint bytes, 0, 0));
            if (bytes < size || table.Size < size) throw new IOException("Short RIO extension table");
            send = Marshal.GetDelegateForFunctionPointer<Submit>(table.Send);
            receive = Marshal.GetDelegateForFunctionPointer<Submit>(table.Receive);
            create = Marshal.GetDelegateForFunctionPointer<CreateRQ>(table.CreateRQ);
            register = Marshal.GetDelegateForFunctionPointer<Register>(table.Register);
            deregister = Marshal.GetDelegateForFunctionPointer<Release>(table.Deregister);
            close = Marshal.GetDelegateForFunctionPointer<Release>(table.CloseCQ);
            notify = Marshal.GetDelegateForFunctionPointer<Notify>(table.Notify);
            dequeue = Marshal.GetDelegateForFunctionPointer<Dequeue>(table.Dequeue);
            var make = Marshal.GetDelegateForFunctionPointer<CreateCQ>(table.CreateCQ);
            port = CreateIoCompletionPort(-1, 0, 0, 1);
            if (port == 0) throw new Win32Exception(Native.Error);
            // Lives as long as the worker. Allocate it on the pinned heap so the
            // handle never holds a young object in place.
            notification = GCHandle.Alloc(GC.AllocateArray<byte>(CompletionPool.OverlappedBytes, pinned: true), GCHandleType.Pinned);
            var config = new Notification
            {
                Type = 2, Key = NotifyKey, Port = port, Overlapped = notification.AddrOfPinnedObject()
            };
            // A duplex connection can owe a read and a write simultaneously.
            cq = make(checked((uint)capacity * 2), config);
            if (cq == 0) throw new Win32Exception(Native.Error);
        }
        catch { Dispose(); throw; }
        finally { Native.Close(fd); }
    }

    internal nint Attach(nint fd, ulong context)
    {
        nint rq = create(fd, 1, 1, 1, 1, cq, cq, context);
        if (rq == 0) throw new Win32Exception(Native.Error, $"RIOCreateRequestQueue failed ({Native.Error})");
        return rq;
    }

    // A send borrows its entire registration. Reads may occupy disjoint
    // ranges in one receive registration. Neither pool is shared across workers.
    // Registered memory is native. A registration locks whole pages for its
    // lifetime, so the range must be page aligned and can never move. Keeping
    // it off the managed heaps means growth cannot trigger a collection, a
    // collection has nothing to pin and no alignment padding is committed.
    internal sealed unsafe class Page
    {
        internal readonly byte* Address;
        internal readonly nint Id;

        internal Page(RioQueue owner, int size)
        {
            Address = (byte*)NativeMemory.AlignedAlloc((nuint)size, (nuint)Environment.SystemPageSize);
            NativeMemory.Clear(Address, (nuint)size);
            Id = owner.register((nint)Address, (uint)size);
            if ((nuint)Id == uint.MaxValue)
            {
                int code = Native.Error;
                NativeMemory.AlignedFree(Address);
                throw new Win32Exception(code, $"RIORegisterBuffer failed ({code})");
            }
        }

        // Only after RIODeregisterBuffer, with no request referring to the range.
        internal void Free() => NativeMemory.AlignedFree(Address);
    }

    internal readonly record struct Slice(Page Page, int Offset, int Capacity)
    {
        internal unsafe Span<byte> Data => new(Page.Address + Offset, Capacity);
    }

    Page Add(int size)
    {
        pages.EnsureCapacity(pages.Count + 1);
        Page page = new(this, size);
        pages.Add(page);
        RegisteredBytes += size;
        return page;
    }

    internal Slice Rent(bool write)
    {
        var stack = write ? sends : reads;
        if (stack.TryPop(out var free)) return free;
        int size = Environment.SystemPageSize;
        Page page = Add(size);
        if (!write)
            for (int offset = receiveBytes; offset < size; offset += receiveBytes)
                reads.Push(new(page, offset, receiveBytes));
        return new(page, 0, write ? size : receiveBytes);
    }

    internal Slice RentBulk()
    {
        if (bulkBytes == 0) throw new InvalidOperationException("No bulk registrations configured");
        return bulk.TryPop(out var free) ? free : new(Add(bulkBytes), 0, bulkBytes);
    }

    // A bulk registration is larger than any page-sized range.
    internal void Return(bool write, Slice slice) =>
        (!write ? reads : slice.Capacity > Environment.SystemPageSize ? bulk : sends).Push(slice);

    // Register ordinary send pages before traffic so the first burst of
    // simultaneous writers neither allocates nor calls RIORegisterBuffer.
    internal void Warm(int count)
    {
        var held = new Slice[count];
        for (int i = 0; i < count; i++) held[i] = Rent(true);
        sends.EnsureCapacity(count);
        foreach (var slice in held) sends.Push(slice);
    }

    internal int Post(nint rq, bool write, Slice slice, int offset, int length, ulong request)
    {
        if (length <= 0 || (uint)offset > slice.Capacity || length > slice.Capacity - offset)
            throw new ArgumentOutOfRangeException(nameof(length));
        var range = new Buffer { Id = slice.Page.Id, Offset = (uint)(slice.Offset + offset), Length = (uint)length };
        if ((write ? send : receive)(rq, range, 1, 0, request) != 0) return 0;
        int code = Native.Error;
        return code == 0 ? -1 : code;
    }

    internal void Wake()
    {
        if (Interlocked.Exchange(ref wake, 1) != 0) return;
        if (PostQueuedCompletionStatus(port, 0, WakeKey, 0) != 0) return;
        Volatile.Write(ref wake, 0);
        throw new Win32Exception(Native.Error);
    }

    int Take(Span<Result> results)
    {
        Dequeues++;
        uint count = dequeue(cq, ref MemoryMarshal.GetReference(results), (uint)results.Length);
        if (count > results.Length) throw new IOException("Corrupt RIO completion queue");
        return (int)count;
    }

    internal int Wait(Span<Result> results, int timeout, bool outstanding = true)
    {
        // A timeout or control packet does not consume an armed notification.
        // Reuse its OVERLAPPED only after receiving its own IOCP packet.
        // With no targets only a control packet can make progress. In
        // particular, do not arm a CQ before its first request queue exists.
        if (!armed && outstanding)
        {
            int n = Take(results);
            if (n != 0 || timeout == 0) return n;
            Notifications++;
            int code = notify(cq);
            if (code != 0) throw new Win32Exception(code);
            armed = true;
        }
        Waits++;
        if (GetQueuedCompletionStatus(port, out _, out var key, out var ptr, timeout) == 0)
        {
            int error = Native.Error;
            if (error == WaitTimeout) return 0;
            throw new Win32Exception(error);
        }
        if (key == WakeKey && ptr == 0)
        {
            Volatile.Write(ref wake, 0);
            return 0;
        }
        if (key != NotifyKey || ptr != notification.AddrOfPinnedObject())
            throw new IOException("Unknown RIO notification");
        armed = false;
        return Take(results);
    }

    // Called only after all sockets close and all target completions retire.
    public void Dispose()
    {
        if (cq != 0) { close(cq); cq = 0; }
        if (port != 0) { CloseHandle(port); port = 0; }
        if (notification.IsAllocated) notification.Free();
        foreach (var page in pages)
        {
            deregister(page.Id);
            page.Free();
        }
        pages.Clear();
    }
}
