using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Rill;

// Windows x64, separate probe process. A registered-I/O client exchanges
// numbered frames with the normal Rill TCP server. No library dependency on RIO.
static partial class WindowsRioLab
{
    const int FrameSize = 64;
    const int Iterations = 4096;
    const uint RegisteredOverlapped = 0x101;
    const uint GetMultipleExtensionFunctionPointer = 0xc8000024;

    [StructLayout(LayoutKind.Sequential)]
    struct Buffer { public nint Id; public uint Offset, Length; }
    [StructLayout(LayoutKind.Sequential)]
    struct SocketBuffer { public uint Length; public nint Address; }
    [StructLayout(LayoutKind.Sequential)]
    struct Completion { public int Status; public uint Bytes; public ulong Socket, Request; }
    [StructLayout(LayoutKind.Sequential)]
    struct Notification { public int Type; public nint Port, Key, Overlapped; }
    [StructLayout(LayoutKind.Sequential)]
    struct Functions
    {
        public uint Size;
        public nint Receive, ReceiveEx, Send, SendEx, CloseCQ, CreateCQ, CreateRQ;
        public nint Dequeue, Deregister, Notify, Register, ResizeCQ, ResizeRQ;
    }

    // Resolve the Winsock extension table once, outside the exchange loop.
    // Only the buffer ID, request descriptor and OVERLAPPED outlive a call.
    delegate int Submit(nint queue, nint range, uint count, uint flags, nint request);
    delegate void Release(nint handle);
    delegate nint CreateCompletionQueue(uint capacity, in Notification notification);
    delegate nint CreateRequestQueue(nint socket, uint receives, uint receiveBuffers, uint sends,
        uint sendBuffers, nint receiveCQ, nint sendCQ, nint key);
    delegate uint DequeueCompletion(nint queue, out Completion result, uint count);
    delegate int NotifyQueue(nint queue);
    delegate nint RegisterBuffer(nint address, uint bytes);

    [DllImport("ws2_32", SetLastError = true)]
    static extern nint WSASocketW(int af, int type, int protocol, nint info, uint group, uint flags);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int WSAIoctl(nint fd, uint code, in Guid input, uint size, out Functions output,
        uint capacity, out uint returned, nint overlapped, nint routine);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int connect(nint fd, ref Native.Address address, int length);
    [DllImport("kernel32", SetLastError = true)]
    static extern nint CreateIoCompletionPort(nint fd, nint existing, nint key, uint concurrency);
    [DllImport("kernel32", SetLastError = true)]
    static extern int GetQueuedCompletionStatus(nint port, out uint bytes, out nint key, out nint overlapped, uint ms);
    [DllImport("kernel32")]
    static extern int CloseHandle(nint handle);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int WSARecv(nint socket, in SocketBuffer range, uint count, nint received, ref uint flags,
        nint overlapped, nint callback);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int WSASend(nint socket, in SocketBuffer range, uint count, nint sent, uint flags,
        nint overlapped, nint callback);
    [DllImport("kernel32", SetLastError = true)]
    static extern int GetThreadTimes(nint thread, out long created, out long exited, out long kernel, out long user);

    static long ThreadCpu()
    {
        // GetCurrentThread's pseudo-handle is valid only on this thread.
        if (GetThreadTimes(-2, out _, out _, out long kernel, out long user) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        return kernel + user;
    }

    readonly struct Echo : IProtocol<State>
    {
        public static void OnRead(ref ConnectionContext c, ref State state, ReadOnlySpan<byte> input)
        {
            if (input.Length < FrameSize) return;
            state.Data ??= new byte[FrameSize];
            input[..FrameSize].CopyTo(state.Data);
            c.Consume(FrameSize);
            c.Write(state.Data);
        }
    }
    struct State { public byte[]? Data; }

    public static void Run(bool compare = false)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("Run the RIO probe on Windows x64");
        if (!compare) { Exchange(true, 0); return; }
        Console.WriteLine("run,engine,frames,frame_bytes,completions,seconds,client_kernel_user_ms,p50_us,p99_us,p999_us,registered_bytes");
        // Alternate the order. Both clients await one completion per
        // submission on IOCP and connect to the same kind of echo server.
        for (int run = 1; run <= 4; run++)
        {
            Exchange(run % 2 == 0, run);
            Exchange(run % 2 != 0, run);
        }
    }

    static void Exchange(bool registered, int run)
    {
        const int TimedFrames = 65536;
        using var server = new Server<Echo, State>(new() { Workers = 1, UseIocp = run != 0 });
        nint socket = WSASocketW(2, 1, 6, 0, 0, registered ? RegisteredOverlapped : 1u);
        if (socket == -1) throw new Win32Exception(Native.Error);
        nint port = 0, cq = 0, buffer = 0;
        int page = Environment.SystemPageSize;
        GCHandle data = default, context = default, descriptor = default;
        Release? close = null, deregister = null;
        bool pending = false;
        try
        {
            var guid = new Guid("8509e081-96dd-4005-b165-9e2ee8c79e3f");
            uint size = (uint)Marshal.SizeOf<Functions>();
            Native.Check(WSAIoctl(socket, GetMultipleExtensionFunctionPointer, in guid, 16, out var api,
                size, out uint bytes, 0, 0));
            if (bytes < size || api.Size < size) throw new IOException("Short RIO table");
            var send = Marshal.GetDelegateForFunctionPointer<Submit>(api.Send);
            var receive = Marshal.GetDelegateForFunctionPointer<Submit>(api.Receive);
            var createCQ = Marshal.GetDelegateForFunctionPointer<CreateCompletionQueue>(api.CreateCQ);
            var createRQ = Marshal.GetDelegateForFunctionPointer<CreateRequestQueue>(api.CreateRQ);
            var dequeue = Marshal.GetDelegateForFunctionPointer<DequeueCompletion>(api.Dequeue);
            var notify = Marshal.GetDelegateForFunctionPointer<NotifyQueue>(api.Notify);
            var register = Marshal.GetDelegateForFunctionPointer<RegisterBuffer>(api.Register);
            close = Marshal.GetDelegateForFunctionPointer<Release>(api.CloseCQ);
            deregister = Marshal.GetDelegateForFunctionPointer<Release>(api.Deregister);

            // Register one aligned page wholly inside the pinned array. Keep
            // the unrelated OVERLAPPED and range in separate pinned storage.
            var storage = GC.AllocateUninitializedArray<byte>(checked(2 * page - 1), pinned: true);
            data = GCHandle.Alloc(storage, GCHandleType.Pinned);
            int offset = (int)(-data.AddrOfPinnedObject() & (page - 1));
            var frame = storage.AsSpan(offset, page)[..FrameSize];
            var operation = new nint[4];
            context = GCHandle.Alloc(operation, GCHandleType.Pinned);
            var ranges = new Buffer[1];
            descriptor = GCHandle.Alloc(ranges, GCHandleType.Pinned);
            ref var range = ref ranges[0];
            var address = new Native.Address(server.Port);
            Native.Check(connect(socket, ref address, 16));
            Native.Option(socket, 6, 1, 1);
            port = CreateIoCompletionPort(-1, 0, 0, 1);
            if (port == 0) throw new Win32Exception(Native.Error);
            // One dedicated OVERLAPPED for the CQ. Keep it outside the registered page.
            var notification = new Notification { Type = 2, Port = port, Key = 99, Overlapped = context.AddrOfPinnedObject() };
            nint rq = 0, start = data.AddrOfPinnedObject() + offset;
            if (registered)
            {
                cq = createCQ(8, in notification);
                if (cq == 0) throw new IOException("RIOCreateCompletionQueue failed");
                rq = createRQ(socket, 1, 1, 1, 1, cq, cq, 17);
                if (rq == 0) throw new IOException("RIOCreateRequestQueue failed");
                buffer = register(start, (uint)page);
                if ((nuint)buffer == uint.MaxValue) throw new IOException("RIORegisterBuffer failed");
            }
            else if (CreateIoCompletionPort(socket, port, 99, 1) != port)
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            var expected = new byte[FrameSize];
            var latency = new Histogram();
            int completions = 0, warm = 0;
            long origin = 0, cpu = 0;
            for (int i = 1; i <= Iterations + (run == 0 ? 0 : TimedFrames); i++)
            {
                if (i == Iterations + 1)
                {
                    warm = completions;
                    cpu = ThreadCpu();
                    origin = Stopwatch.GetTimestamp();
                }
                long stamp = Stopwatch.GetTimestamp();
                BitConverter.TryWriteBytes(expected, i);
                expected.CopyTo(frame);
                // Serial reuse. The whole registration is unavailable until send completion.
                for (int direction = 0; direction < 2; direction++)
                {
                    if (direction == 1) frame.Clear();
                    range = new Buffer { Id = buffer, Length = FrameSize };
                    while (range.Length != 0)
                    {
                        nint request = ++completions;
                        Array.Clear(operation);
                        if (registered)
                        {
                            var submit = direction == 0 ? send : receive;
                            if (submit(rq, descriptor.AddrOfPinnedObject(), 1, 0, request) == 0)
                                throw new IOException("RIO submission failed");
                            pending = true;
                            int error = notify(cq);
                            if (error != 0) throw new Win32Exception(error);
                        }
                        else
                        {
                            var slice = new SocketBuffer { Address = start + (int)range.Offset, Length = range.Length };
                            uint flags = 0;
                            int rc = direction == 0
                                ? WSASend(socket, in slice, 1, 0, 0, notification.Overlapped, 0)
                                : WSARecv(socket, in slice, 1, 0, ref flags, notification.Overlapped, 0);
                            const int IoPending = 997;
                            if (rc != 0 && Marshal.GetLastPInvokeError() != IoPending)
                                throw new Win32Exception(Marshal.GetLastPInvokeError());
                            pending = true;
                        }
                        if (GetQueuedCompletionStatus(port, out uint length, out var key, out var ptr, 5000) == 0)
                            throw new Win32Exception(Native.Error);
                        if (key != 99 || ptr != notification.Overlapped) throw new IOException("IOCP identity");
                        var result = new Completion { Bytes = length };
                        if (registered && (dequeue(cq, out result, 1) != 1 ||
                            result.Socket != 17 || result.Request != (ulong)request))
                            throw new IOException("RIO completion identity");
                        pending = false;
                        if (result.Status != 0 || result.Bytes == 0 || result.Bytes > range.Length)
                            throw new IOException($"Completion status={result.Status} bytes={result.Bytes}");
                        range.Offset += result.Bytes;
                        range.Length -= result.Bytes;
                    }
                }
                if (!frame.SequenceEqual(expected)) throw new IOException("Echo data mismatch");
                latency.Add(Stopwatch.GetTimestamp() - stamp);
                if (i == Iterations) latency.Reset();
            }
            double elapsed = Stopwatch.GetElapsedTime(origin).TotalSeconds;
            double clientMs = (ThreadCpu() - cpu) / (double)TimeSpan.TicksPerMillisecond;
            if (server.Failure != null || server.Stats.Faults != 0) throw new IOException("Echo failure");
            if (run != 0)
            {
                if (latency.Count != TimedFrames || completions - warm < 2 * TimedFrames)
                    throw new IOException("Incomplete echo workload");
                Console.WriteLine(string.Join(",", run, registered ? "rio" : "iocp", TimedFrames, FrameSize,
                    completions - warm, elapsed, clientMs, latency.P(500), latency.P(990), latency.P(999), registered ? page : 0));
                return;
            }
            Console.WriteLine($"Windows RIO + IOCP passed {Iterations} TCP exchanges, {completions} completions, {page} registered bytes");
        }
        finally
        {
            Native.Close(socket);
            // An exceptional timeout terminates this isolated process. Never
            // free registered memory while a failed request may still refer to it.
            if (!pending)
            {
                if (cq != 0) close!(cq);
                if (buffer != 0 && (nuint)buffer != uint.MaxValue) deregister!(buffer);
                if (descriptor.IsAllocated) descriptor.Free();
                if (context.IsAllocated) context.Free();
                if (data.IsAllocated) data.Free();
                if (port != 0) CloseHandle(port);
            }
        }
    }
}
