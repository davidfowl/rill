using System.ComponentModel;
using System.Runtime.InteropServices;
using Rill;

// Windows x64, separate probe process. A registered-I/O client exchanges
// numbered frames with the normal Rill TCP server. No library dependency on RIO.
static unsafe class WindowsRioLab
{
    const int FrameSize = 64;
    const int Iterations = 4096;
    const uint RegisteredOverlapped = 0x101;
    const uint GetMultipleExtensionFunctionPointer = 0xc8000024;

    [StructLayout(LayoutKind.Sequential)]
    struct Buffer { public nint Id; public uint Offset, Length; }
    [StructLayout(LayoutKind.Sequential)]
    struct Completion { public int Status; public uint Bytes; public ulong Socket, Request; }
    [StructLayout(LayoutKind.Sequential)]
    struct Notification { public int Type; public nint Port, Key, Overlapped; }
    [StructLayout(LayoutKind.Sequential)]
    struct Functions
    {
        public uint Size;
        public delegate* unmanaged<nint, Buffer*, uint, uint, nint, int> Receive;
        public nint ReceiveEx;
        public delegate* unmanaged<nint, Buffer*, uint, uint, nint, int> Send;
        public nint SendEx;
        public delegate* unmanaged<nint, void> CloseCQ;
        public delegate* unmanaged<uint, Notification*, nint> CreateCQ;
        public delegate* unmanaged<nint, uint, uint, uint, uint, nint, nint, nint, nint> CreateRQ;
        public delegate* unmanaged<nint, Completion*, uint, uint> Dequeue;
        public delegate* unmanaged<nint, void> Deregister;
        public delegate* unmanaged<nint, int> Notify;
        public delegate* unmanaged<byte*, uint, nint> Register;
        public nint ResizeCQ, ResizeRQ;
    }

    [DllImport("ws2_32", SetLastError = true)]
    static extern nint WSASocketW(int af, int type, int protocol, nint info, uint group, uint flags);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int WSAIoctl(nint fd, uint code, Guid* input, uint size, Functions* output,
        uint capacity, out uint returned, nint overlapped, nint routine);
    [DllImport("ws2_32", SetLastError = true)]
    static extern int connect(nint fd, ref Native.Address address, int length);
    [DllImport("kernel32", SetLastError = true)]
    static extern nint CreateIoCompletionPort(nint fd, nint existing, nint key, uint concurrency);
    [DllImport("kernel32", SetLastError = true)]
    static extern int GetQueuedCompletionStatus(nint port, out uint bytes, out nint key, out nint overlapped, uint ms);
    [DllImport("kernel32")]
    static extern int CloseHandle(nint handle);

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

    public static void Run()
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("Run the RIO probe on Windows x64");
        using var server = new Server<Echo, State>(new() { Workers = 1 });
        nint socket = WSASocketW(2, 1, 6, 0, 0, RegisteredOverlapped);
        if (socket == -1) throw new Win32Exception(Native.Error);
        nint port = 0, cq = 0, buffer = 0;
        uint page = (uint)Environment.SystemPageSize;
        byte* memory = (byte*)NativeMemory.AlignedAlloc(page, page);
        // Keep the descriptors alive as well as the data if an I/O times out.
        nint* context = (nint*)NativeMemory.AllocZeroed(4, (nuint)sizeof(nint));
        Buffer* range = (Buffer*)NativeMemory.Alloc((nuint)sizeof(Buffer));
        Functions api = default;
        bool pending = false;
        try
        {
            var guid = new Guid("8509e081-96dd-4005-b165-9e2ee8c79e3f");
            Native.Check(WSAIoctl(socket, GetMultipleExtensionFunctionPointer, &guid, 16, &api,
                (uint)sizeof(Functions), out uint bytes, 0, 0));
            if (bytes < sizeof(Functions) || api.Size < sizeof(Functions)) throw new IOException("Short RIO table");
            var address = new Native.Address(server.Port);
            Native.Check(connect(socket, ref address, 16));
            Native.Option(socket, 6, 1, 1);
            port = CreateIoCompletionPort(-1, 0, 0, 1);
            if (port == 0) throw new Win32Exception(Native.Error);
            // One dedicated OVERLAPPED for the CQ. Keep it outside the registered page.
            var notification = new Notification { Type = 2, Port = port, Key = 99, Overlapped = (nint)context };
            cq = api.CreateCQ(8, &notification);
            if (cq == 0) throw new IOException("RIOCreateCompletionQueue failed");
            nint rq = api.CreateRQ(socket, 1, 1, 1, 1, cq, cq, 17);
            if (rq == 0) throw new IOException("RIOCreateRequestQueue failed");
            buffer = api.Register(memory, page);
            if ((nuint)buffer == uint.MaxValue) throw new IOException("RIORegisterBuffer failed");
            var frame = new Span<byte>(memory, FrameSize);
            var expected = new byte[FrameSize];
            int completions = 0;
            for (int i = 1; i <= Iterations; i++)
            {
                BitConverter.TryWriteBytes(expected, i);
                expected.CopyTo(frame);
                // Serial reuse. The whole registration is unavailable until send completion.
                for (int direction = 0; direction < 2; direction++)
                {
                    if (direction == 1) frame.Clear();
                    *range = new Buffer { Id = buffer, Length = FrameSize };
                    while (range->Length != 0)
                    {
                        nint request = ++completions;
                        var submit = direction == 0 ? api.Send : api.Receive;
                        if (submit(rq, range, 1, 0, request) == 0) throw new IOException("RIO submission failed");
                        pending = true;
                        int error = api.Notify(cq);
                        if (error != 0) throw new Win32Exception(error);
                        if (GetQueuedCompletionStatus(port, out _, out var key, out var ptr, 5000) == 0)
                            throw new Win32Exception(Native.Error);
                        Completion result;
                        if (key != 99 || ptr != (nint)context || api.Dequeue(cq, &result, 1) != 1 ||
                            result.Socket != 17 || result.Request != (ulong)request)
                            throw new IOException("RIO completion identity");
                        pending = false;
                        if (result.Status != 0 || result.Bytes == 0 || result.Bytes > range->Length)
                            throw new IOException($"RIO completion status={result.Status} bytes={result.Bytes}");
                        range->Offset += result.Bytes;
                        range->Length -= result.Bytes;
                    }
                }
                if (!frame.SequenceEqual(expected)) throw new IOException("RIO data mismatch");
            }
            if (server.Failure != null || server.Stats.Faults != 0) throw new IOException("Echo failure");
            Console.WriteLine($"Windows RIO + IOCP passed {Iterations} TCP exchanges, {completions} completions, {page} registered bytes");
        }
        finally
        {
            Native.Close(socket);
            // An exceptional timeout terminates this isolated process. Never
            // free registered memory while a failed request may still refer to it.
            if (!pending)
            {
                if (cq != 0) api.CloseCQ(cq);
                if (buffer != 0 && (nuint)buffer != uint.MaxValue) api.Deregister(buffer);
                NativeMemory.Free(range);
                NativeMemory.Free(context);
                NativeMemory.AlignedFree(memory);
                if (port != 0) CloseHandle(port);
            }
        }
    }
}
