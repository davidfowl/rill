using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Rill;

static partial class WindowsRioLab
{
    // WSASend/WSARecv and RIOSend/RIOReceive both keep one send and one
    // receive per socket. One client thread owns all outstanding operations.
    [StructLayout(LayoutKind.Sequential)]
    struct Packet { public nint Key, Overlapped, Reserved; public uint Bytes; }

    [DllImport("kernel32", SetLastError = true)]
    static extern int GetQueuedCompletionStatusEx(nint port, ref Packet entries, uint capacity, out uint count,
        uint timeout, int alertable);

    const int TimeoutMs = 10000;
    const int ClientBatch = 16;
    const int MeasuredFrames = 65536;

    sealed class Driver : IDisposable
    {
        const int Overlap = CompletionPool.OverlappedBytes;
        readonly nint[] sockets, requests;
        readonly RioQueue? queue;
        readonly RioQueue.Slice[] ranges;
        readonly Packet[] packets;
        readonly RioQueue.Result[] results;
        readonly int[] offset, sequence;
        readonly long[] stamp;
        readonly byte[] buffers, operations;
        GCHandle data, metadata;
        readonly nint port;
        int pending;
        internal readonly Histogram Latency = new();
        internal long Completions, Batches, Calls, Notifications, Waits;
        internal int Registered => queue?.RegisteredBytes ?? 0;

        internal Driver(int serverPort, bool registered, int connections, int batch)
        {
            int slots = connections * 2;
            sockets = new nint[connections];
            Array.Fill(sockets, -1);
            requests = new nint[connections];
            offset = new int[slots];
            sequence = new int[connections];
            stamp = new long[connections];
            packets = new Packet[batch];
            results = new RioQueue.Result[batch];
            ranges = registered ? new RioQueue.Slice[slots] : [];
            buffers = registered ? [] : new byte[slots * FrameSize];
            operations = registered ? [] : new byte[slots * Overlap];
            try
            {
                if (registered) queue = new RioQueue(connections);
                else
                {
                    port = CreateIoCompletionPort(-1, 0, 0, 1);
                    if (port == 0) throw new Win32Exception(Native.Error);
                    data = GCHandle.Alloc(buffers, GCHandleType.Pinned);
                    metadata = GCHandle.Alloc(operations, GCHandleType.Pinned);
                }
                for (int i = 0; i < sockets.Length; i++)
                {
                    var fd = sockets[i] = registered ? RioQueue.Socket() : WSASocketW(2, 1, 6, 0, 0, 1);
                    if (fd == -1) throw new Win32Exception(Native.Error);
                    var address = new Native.Address(serverPort);
                    Native.Check(connect(fd, ref address, 16));
                    Native.Option(fd, 6, 1, 1);
                    if (queue != null)
                    {
                        requests[i] = queue.Attach(fd, (ulong)i+1);
                        ranges[2*i] = queue.Rent(false);
                        ranges[2*i+1] = queue.Rent(true);
                    }
                    else if (CreateIoCompletionPort(fd, port, i+1, 1) != port)
                        throw new Win32Exception(Native.Error);
                }
            }
            catch { Dispose(); throw; }
        }

        Span<byte> Frame(int slot) => queue == null ? buffers.AsSpan(slot * FrameSize, FrameSize) : ranges[slot].Data[..FrameSize];

        void SubmitPart(int slot)
        {
            int i = slot >> 1, start = offset[slot];
            bool send = (slot & 1) != 0;
            if (queue != null)
            {
                int error = queue.Post(requests[i], send, ranges[slot], start, FrameSize - start, (ulong)slot + 1);
                if (error != 0) throw new Win32Exception(error);
            }
            else
            {
                var buffer = new SocketBuffer
                {
                    Address = data.AddrOfPinnedObject() + slot * FrameSize + start,
                    Length = (uint)(FrameSize - start)
                };
                operations.AsSpan(slot * Overlap, Overlap).Clear();
                nint operation = metadata.AddrOfPinnedObject() + slot * Overlap;
                uint flags = 0;
                int rc = send ? WSASend(sockets[i], in buffer, 1, 0, 0, operation, 0)
                              : WSARecv(sockets[i], in buffer, 1, 0, ref flags, operation, 0);
                if (rc != 0 && Marshal.GetLastPInvokeError() != 997) throw new Win32Exception(Native.Error);
            }
            pending++;
        }

        void Begin(int socket)
        {
            stamp[socket] = Stopwatch.GetTimestamp();
            int read = 2*socket;
            offset[read] = offset[read+1] = 0;
            Frame(read).Clear();
            var bytes = Frame(read+1);
            BitConverter.TryWriteBytes(bytes, socket);
            BitConverter.TryWriteBytes(bytes[4..], ++sequence[socket]);
            BitConverter.TryWriteBytes(bytes[^4..], ~sequence[socket]);
            SubmitPart(read);
            SubmitPart(read+1);
        }

        void CompletePart(int slot, ulong key, uint size, int quota)
        {
            if ((uint)slot >= offset.Length || (ulong)(slot/2+1) != key || size == 0 || size > FrameSize - offset[slot])
                throw new IOException("Invalid completion identity or progress");
            pending--;
            offset[slot] += (int)size;
            if (offset[slot] < FrameSize) { SubmitPart(slot); return; }
            if (offset[slot^1] != FrameSize) return;
            // The read can finish first. Wait for both before accessing
            // the registered transmit buffer, validating or starting again.
            int i = slot >> 1;
            if (!Frame(2*i).SequenceEqual(Frame(2*i+1))) throw new IOException("Wrong echo");
            Latency.Add(Stopwatch.GetTimestamp() - stamp[i]);
            if (sequence[i] < quota) Begin(i);
        }

        internal void Run(int frames)
        {
            int quota = frames / sockets.Length;
            if (quota * sockets.Length != frames || pending != 0) throw new ArgumentException();
            Latency.Reset();
            Completions = Batches = Calls = Notifications = Waits = 0;
            long initialCalls = queue?.Dequeues ?? 0, initialWaits = queue?.Waits ?? 0;
            long initialNotifications = queue?.Notifications ?? 0;
            Array.Clear(sequence);
            for (int i = 0; i < sockets.Length; i++) Begin(i);
            while (pending != 0)
            {
                Batches++;
                if (queue != null)
                {
                    int n = queue.Wait(results, TimeoutMs);
                    if (n == 0) throw new TimeoutException("RIO client timed out");
                    Completions += n;
                    for (int j = 0; j < n; j++)
                    {
                        ref readonly var r = ref results[j];
                        if (r.Status != 0) throw new Win32Exception(r.Status);
                        CompletePart(checked((int)r.Request-1), r.Socket, r.Bytes, quota);
                    }
                }
                else
                {
                    if (GetQueuedCompletionStatusEx(port, ref packets[0], (uint)packets.Length, out uint n, TimeoutMs, 0) == 0)
                        throw new Win32Exception(Native.Error);
                    Completions += n;
                    for (int j = 0; j < n; j++)
                    {
                        ref readonly var p = ref packets[j];
                        long index = p.Overlapped - metadata.AddrOfPinnedObject();
                        if (index < 0 || index >= operations.Length || index % Overlap != 0 || Marshal.ReadInt32(p.Overlapped) != 0)
                            throw new IOException("Unexpected IOCP completion");
                        CompletePart((int)(index / Overlap), (ulong)p.Key, p.Bytes, quota);
                    }
                }
            }
            if (Latency.Count != frames || Completions < 2*frames) throw new IOException("Incomplete exchange");
            Waits = queue == null ? Batches : queue.Waits - initialWaits;
            Notifications = queue == null ? 0 : queue.Notifications - initialNotifications;
            Calls = queue == null ? Batches : queue.Dequeues - initialCalls;
        }

        public void Dispose()
        {
            foreach (var fd in sockets) if (fd != -1) Native.Close(fd);
            // On failed I/O retain all pins and let this isolated probe exit.
            if (pending != 0) return;
            queue?.Dispose();
            if (metadata.IsAllocated) metadata.Free();
            if (data.IsAllocated) data.Free();
            if (port != 0) CloseHandle(port);
        }
    }

    // The control pipe only runs between phases. Sample on the event loop
    // after all echo writes retire and every socket is waiting for input.
    internal static void Serve(string engine, int batch, int capacity)
    {
        Lab.ServerRuntime.Verify("rio-serve");
        if (engine is not ("iocp" or "posted" or "rio")) throw new ArgumentException(nameof(engine));
        using var server = new Server<Echo, State>(new()
        {
            Workers = 1, Policy = Scheduling.Balanced, MaxConnections = capacity, PollBatch = batch,
            UseRio = engine == "rio", UseIocp = engine != "rio", PostOnlyIocp = engine == "posted",
            // Only the idle size check sets this. The echo matrix keeps 64 bytes.
            RioReceiveBytes = engine == "rio" ? int.Parse(Environment.GetEnvironmentVariable("RILL_RIO_RECEIVE") ?? "64") : 64
        });
        var poll = (CompletionPoller)server.WorkerPoller(0);
        using var ready = new ManualResetEventSlim();
        long ticks = 0, allocated = 0;
        void Sample()
        {
            ticks = ThreadCpu();
            allocated = GC.GetAllocatedBytesForCurrentThread();
            ready.Set();
        }
        Action callback = Sample;
        Console.WriteLine(server.Port);
        while (Console.ReadLine() is { } command)
        {
            if (command == "stop") break;
            long expected = long.Parse(command) * FrameSize;
            if (!SpinWait.SpinUntil(() => server.Failure != null || server.Stats is var stats &&
                stats.Active == capacity && stats.ReadBytes == expected && stats.WrittenBytes == expected &&
                poll.Outstanding == capacity, TimeoutMs) || server.Failure != null || server.Stats.Faults != 0)
                throw new IOException($"Unexpected server totals {server.Stats}, outstanding {poll.Outstanding}", server.Failure);
            ready.Reset();
            server.ScheduleAt(Stopwatch.GetTimestamp(), callback);
            if (!ready.Wait(TimeoutMs)) throw new TimeoutException("Worker snapshot");
            var rio = poll as RioPoll;
            var iocp = poll as IocpPoll;
            Console.WriteLine(string.Join(",", ticks, allocated, rio?.Completed ?? iocp!.Completed,
                rio?.Batches ?? iocp!.Batches, rio?.Queue.Waits ?? server.Stats.Polls,
                rio?.Queue.Notifications ?? 0, rio?.Queue.RegisteredBytes ?? 0, server.Stats.Turns));
        }
        server.Dispose();
        if (server.Failure != null || server.Stats is not { Active: 0, Faults: 0 } || poll.Outstanding != 0)
            throw new IOException($"Server shutdown {server.Stats}, outstanding {poll.Outstanding}", server.Failure);
    }

    sealed class Host : IDisposable
    {
        readonly Process child;
        internal int Port { get; }
        internal Host(string engine, int depth, int batch)
        {
            var start = new ProcessStartInfo("dotnet")
            {
                ArgumentList = { typeof(WindowsRioLab).Assembly.Location, "rio-serve", engine, batch.ToString(), depth.ToString() },
                RedirectStandardInput = true, RedirectStandardOutput = true
            };
            start.Environment["DOTNET_gcServer"] = "1";
            start.Environment["RILL_EXPECT_GC"] = "server";
            child = Process.Start(start)!;
            try { Port = int.Parse(Read()); }
            catch { Dispose(); throw; }
        }
        string Read() => child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult()
            ?? throw new IOException("Server stopped unexpectedly");

        internal long[] Sample(int frames)
        {
            child.StandardInput.WriteLine(frames);
            return Read().Split(',').Select(long.Parse).ToArray();
        }
        internal long WorkingSet()
        {
            child.Refresh();
            return child.WorkingSet64;
        }
        public void Dispose()
        {
            using (child)
            {
                child.StandardInput.Close();
                if (!child.WaitForExit(30000))
                {
                    child.Kill();
                    throw new TimeoutException("Server shutdown");
                }
                if (child.ExitCode != 0) throw new IOException($"Server exited {child.ExitCode}");
            }
        }
    }

    internal static void Idle(string engine)
    {
        const int Depth = 4096;
        var clients = new List<Lab.Peer>(Depth);
        try
        {
            using var host = new Host(engine, Depth, ClientBatch);
            long initial = host.WorkingSet();
            for (int i = 0; i < Depth; i++) clients.Add(new(host.Port));
            long[] sample = host.Sample(0);
            Console.WriteLine("server,sockets,initial_rss_B,server_rss_B,registered_B");
            Console.WriteLine($"{engine},{Depth},{initial},{host.WorkingSet()},{sample[6]}");
            // Dispose the server first with all its receives still posted.
        }
        finally { foreach (var peer in clients) peer.Dispose(); }
    }

    internal static void Compare()
    {
        if (!Native.Win || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("Windows x64 only");
        string[] engines = ["iocp", "posted", "rio"];
        int[] order = [0, 1, 5, 2, 4, 3];
        (int Depth,int Batch)[] sizes = [(1,ClientBatch), (16,ClientBatch), (64,1), (64,ClientBatch)];
        Console.WriteLine("run,server,client,sockets,batch,frames,seconds,worker_ms,client_ms,p50_us,p99_us,p999_us," +
            "server_completions,server_batches,server_waits,server_notifications,server_registered_B,server_turns," +
            "client_completions,client_batches,client_waits,client_notifications,client_registered_B,server_rss_B,worker_alloc_B,client_alloc_B");
        for (int run = 1; run <= order.Length; run++)
            for (int j = 0; j < sizes.Length; j++)
            {
                int index = (j + run - 1) % sizes.Length;
                var (depth, batch) = sizes[index];
                foreach (int position in order)
                {
                    int id = (position + run - 1 + index) % order.Length;
                    Trial(engines[id / 2], id % 2 != 0, run, depth, batch);
                }
            }
    }

    static void Trial(string server, bool registered, int run, int depth, int batch)
    {
        using var host = new Host(server, depth, batch);
        using var client = new Driver(host.Port, registered, depth, batch);
        client.Run(Iterations);
        host.Sample(Iterations); // Exercise the control pipe and prime its callback.
        long[] before = host.Sample(Iterations);
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long cpu = ThreadCpu();
        long start = Stopwatch.GetTimestamp();
        client.Run(MeasuredFrames);
        double elapsed = Stopwatch.GetElapsedTime(start).TotalSeconds;
        double clientMs = (ThreadCpu() - cpu) / (double)TimeSpan.TicksPerMillisecond;
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        long[] after = host.Sample(Iterations + MeasuredFrames);
        long Diff(int i) => after[i] - before[i];
        if (Diff(2) < MeasuredFrames * (server == "iocp" ? 1 : 2) || Diff(3) <= 0 || Diff(3) > Diff(2))
            throw new IOException($"Completion accounting {server}: {Diff(2)}, {Diff(3)}");
        Console.WriteLine(string.Join(",", run, server, registered ? "rio" : "iocp", depth, batch, MeasuredFrames,
            elapsed, Diff(0) / (double)TimeSpan.TicksPerMillisecond, clientMs,
            client.Latency.P(500), client.Latency.P(990), client.Latency.P(999),
            Diff(2), Diff(3), Diff(4), Diff(5), after[6], Diff(7),
            client.Completions, client.Batches, client.Waits, client.Notifications, client.Registered,
            host.WorkingSet(), Diff(1), allocated));
    }
}
