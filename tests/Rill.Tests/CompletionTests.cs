using Lab;
using Rill;
using System.Runtime.InteropServices;

internal static class CompletionTests
{
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    static void Wait(Func<bool> done, string reason) => Check(SpinWait.SpinUntil(done, 5000), reason);

    public static void Run()
    {
        OperationLifetime();
        NotificationLifetime();
        try
        {
            Options.Validate(new() { UseIocp = true, UseIoUring = true });
            throw new Exception("Conflicting backends accepted");
        }
        catch (ArgumentException) { }
        foreach (var invalid in new[] { new Options { UseRio = true, Policy = Scheduling.Steal },
            new Options { UseRio = true, UseIocp = true }, new Options { UseRio = true, UseIoUring = true } })
        {
            try { Options.Validate(invalid); throw new Exception("Invalid RIO ownership accepted"); }
            catch (ArgumentException) { }
        }
        bool windows = OperatingSystem.IsWindows();
        if (windows && RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            foreach (var invalid in new[] { new Options { RioReceiveBytes = 512 }, new Options { UseRio = true, RioReceiveBytes = 96 },
                new Options { UseRio = true, RioReceiveBytes = 8192 }, new Options { UseRio = true, RioBulkSendBytes = 4096 },
                new Options { UseRio = true, RioBulkSendBytes = 6000 }, new Options { UseRio = true, RioWarmSends = -1 } })
            {
                try { Options.Validate(invalid); throw new Exception("Invalid RIO buffer size accepted"); }
                catch (ArgumentException) { }
            }
            // Repeat every RIO lifetime check with a larger receive range,
            // bulk send registrations and a prewarmed send pool.
            foreach (var backend in new[] { new Options { UseRio = true },
                new Options { UseRio = true, RioReceiveBytes = 512, RioBulkSendBytes = 65536, RioWarmSends = 8 },
                new Options { UseRio = true, RioReceiveBytes = 4096 }, new Options { UseIocp = true, PostOnlyIocp = true } })
            {
                var options = backend with { Workers = 2, PollBatch = 1, ConnectionTimers = TimerIndex.HierarchicalWheel };
                Reuse(options);
                Backpressure(options);
                Burst(options with { Workers = 1, PollBatch = 8 });
                Console.WriteLine($"Post-only {(backend.UseRio ? $"RIO receive={backend.RioReceiveBytes} bulk={backend.RioBulkSendBytes} warm={backend.RioWarmSends}" : "IOCP")} passed fragmentation, timers, reuse, backpressure and shutdown");
            }
        }
        if (!windows && !(OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("RILL_TEST_RING") == "1"))
            return;

        if (!windows) CancelBeforeFirstPoll();
        foreach (bool alternate in new[] { false, true })
        {
            var backend = new Options { UseIocp = windows, UseIoUring = !windows,
                IocpZeroByteReads = windows && alternate, BatchRingReceives = !windows && alternate };
            foreach (var policy in new[] { Scheduling.Balanced, Scheduling.Steal })
            {
                if (backend.BatchRingReceives && policy == Scheduling.Steal) continue;
                var options = backend with
                {
                    Workers = 2, Policy = policy, PollBatch = 1,
                    ConnectionTimers = policy == Scheduling.Balanced ? TimerIndex.Heap : TimerIndex.HierarchicalWheel
                };
                Reuse(options);
                Backpressure(options);
                Console.WriteLine($"{(windows ? "IOCP" : "io_uring")} {policy} zero={backend.IocpZeroByteReads} batch={backend.BatchRingReceives} passed fragmented reads, timer writes, slot reuse, duplex abort and shutdown");
            }
            Burst(backend with { Workers = 1, PollBatch = 8 });
        }
    }

    // Normal Balanced polls every eight turns. Force a full SQ here, then
    // cancel the first target of the next batch before any Wait. Leave its
    // socket open and silent so a lost cancellation cannot pass via EOF.
    static void CancelBeforeFirstPoll()
    {
        const int Count = 65, TimeoutUs = 20_000;
        var pool = new CompletionPool(Count);
        using var poll = new UringPoll(pool, Count, batchReads: true);
        var peers = new List<Peer>(Count);
        var sockets = new List<nint>(Count);
        nint listener = Native.Listen(0, false, out int port);
        try
        {
            for (int i = 1; i <= Count; i++)
            {
                peers.Add(new Peer(port));
                nint fd = -1;
                Wait(() => (fd = Native.Accept(listener)) != -1, "Cannot accept batch client");
                sockets.Add(fd);
                var c = new Connection(fd, 0) { Generation = 1 };
                Check(!poll.Start(i, ref c, false, 1), "Early batch result");
            }
            Check(!poll.Retire(Count, sockets[^1]), "Canceled before target retirement");
            for (int i = 1; i < Count; i++) peers[i - 1].Send([(byte)i]);
            var tags = new long[Options.MaxEventsPerPoll];
            var seen = new HashSet<long>();
            Wait(() =>
            {
                int n = poll.Wait(tags, TimeoutUs, []);
                for (int i = 0; i < n; i++) Check(seen.Add(tags[i]), "Repeated batch target");
                return poll.Outstanding == 0;
            }, "A staged receive or cancellation was lost");
            Span<byte> input = stackalloc byte[1];
            for (int i = 1; i <= Count; i++)
            {
                Check(seen.Remove((1L << 32) | (uint)i), "Missing batch target");
                if (i < Count)
                    Check(poll.Read(i, sockets[i - 1], input) == 1 && input[0] == i, "Misdirected receive");
                Check(poll.Retire(i, sockets[i - 1]), "Target did not retire");
            }
        }
        finally
        {
            Native.Close(listener);
            foreach (var fd in sockets) Native.Close(fd);
            foreach (var peer in peers) peer.Dispose();
            if (poll.Outstanding == 0) pool.Dispose();
        }
    }

    // Control packet order explicitly, including a late packet for an older
    // operation on the same connection. Real kernel tests follow this one.
    sealed class Packets(CompletionPool pool, bool notify = false) : CompletionPoller(pool)
    {
        internal ulong Token;
        internal nint Data;
        internal int Cancels;
        internal long Deliver(ulong token, int result) => Complete(token, result);
        protected override void Submit(nint fd, bool first, ulong token, CompletionKind kind, nint address, int length)
        {
            Check((ulong)Marshal.ReadInt64(address - CompletionPool.DataOffset + CompletionPool.OverlappedBytes) == token, "Token offset");
            Check(Marshal.ReadInt64(address - CompletionPool.DataOffset) == 0, "OVERLAPPED offset");
            Check(notify ? kind == CompletionKind.PollRead && length == 0 :
                kind == CompletionKind.Receive && length == 3, "Exceeded input bound");
            Token = token;
            Data = address;
        }
        protected override void Cancel(nint fd, ulong token, nint address)
        {
            Check(token == Token && address == Data, "Wrong cancellation target");
            Cancels++;
        }
        protected override int Receive(Span<long> output, int timeoutUs) => throw new Exception("Outstanding operation");
        internal override void Wake() { }
        public override void Dispose() { }
    }

    static void NotificationLifetime()
    {
        using var pool = new CompletionPool(65, zeroByteReads: true);
        using var port = new Packets(pool, notify: true);
        var c = new Connection(-1, 0) { Generation = 9 };
        Check(pool.At(63, false, out var a).Data.IsEmpty && pool.At(64, false, out var b).Data.IsEmpty &&
            b - a == CompletionPool.DataOffset && pool.At(65, true, out _).Data.Length == CompletionPool.InlineBytes,
            "A notification must omit its payload without shrinking writes");
        Check(!port.Start(64, ref c, false, 3), "Notification completed inline");
        Check(port.Deliver(port.Token, 0) == c.Tag(64) && pool.Find(64, false).Header.Result < 0,
            "Zero-byte notification mistaken for EOF");
        Check(port.Retire(64, c.Fd), "Notification leaked after completion");
        Check(!port.Start(65, ref c, false, 3) && !port.Retire(65, c.Fd), "Released a live notification");
        port.Deliver(port.Token, 0);
        Check(port.Retire(65, c.Fd), "Lost canceled notification");
        port.Drain();
    }

    static void OperationLifetime()
    {
        using var pool = new CompletionPool(1);
        using var port = new Packets(pool);
        var c = new Connection(-1, 0) { Generation = 7 };
        Check(!port.Start(1, ref c, false, 3), "Unexpected inline completion");
        ulong first = port.Token;
        Marshal.WriteByte(port.Data, 0, 4);
        Marshal.WriteByte(port.Data, 1, 5);
        Marshal.WriteByte(port.Data, 2, 6);
        Check(port.Deliver(first, 3) == c.Tag(1), "Wrong completion generation");
        Span<byte> part = stackalloc byte[2];
        Check(port.Read(1, c.Fd, part) == 2 && part[0] == 4 && part[1] == 5, "Truncated staged read");
        Check(port.Start(1, ref c, false, 3) && port.Read(1, c.Fd, part) == 1 && part[0] == 6,
            "Did not preserve the rest of a staged read");
        Check(!port.Start(1, ref c, false, 3) && port.Token != first, "Operation token reused");
        try
        {
            port.Deliver(first, 1);
            throw new Exception("Accepted stale completion");
        }
        catch (IOException) { }
        Check(!port.Retire(1, c.Fd) && !port.Retire(1, c.Fd) && port.Cancels == 1,
            "Cancellation retired an outstanding operation");
        Check(port.Deliver(port.Token, 1) == c.Tag(1) && port.Retire(1, c.Fd), "Lost success racing cancellation");
        port.Drain();
    }

    readonly struct Idle : IProtocol<int>
    {
        public static void OnRead(ref ConnectionContext c, ref int state, ReadOnlySpan<byte> input) =>
            c.Consume(input.Length);
    }

    static void Burst(Options options)
    {
        // Cross both the 64-entry SQ and a page boundary on a single worker.
        const int Count = 133;
        var peers = new List<Peer>(Count);
        var server = new Server<Idle, int>(options with { MaxConnections = Count });
        try
        {
            for (int i = 0; i < Count; i++) peers.Add(new Peer(server.Port));
            Wait(() => server.GetWorkerStatistics(0).OutstandingIo == Count, "Failed to post all idle receives");
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            foreach (var peer in peers) peer.Send([1]);
            Wait(() => server.Stats.ReadBytes == Count && server.Stats.Arms >= Count * 2, "Lost receive on wraparound");
            // A zero-byte notification can mean data or FIN. The next
            // nonempty recv must distinguish them and retire exactly one.
            Native.Check(Native.shutdown(peers[0].Fd, 1));
            Tests.Closed(peers[0]);
            Wait(() => server.Stats.Active == Count - 1 && server.GetWorkerStatistics(0).OutstandingIo == Count - 1,
                "FIN did not retire one parked receive");
            server.Dispose();
            Check(server.GetWorkerStatistics(0) is { OutstandingIo: 0, ReadBytes: Count },
                "Worker counters missed a completion or a final drain");
            Check(server.Failure == null && server.Stats.Active == 0, "Failed to drain a full cancellation burst");
        }
        finally
        {
            server.Dispose();
            foreach (var peer in peers) peer.Dispose();
        }
    }

    struct Frame
    {
        public long Id;
        public int Phase;
    }

    readonly struct Parser : IProtocol<Frame>
    {
        static readonly byte[] More = "more"u8.ToArray(), Done = "done"u8.ToArray();
        public static void OnRead(ref ConnectionContext c, ref Frame state, ReadOnlySpan<byte> input)
        {
            if (state.Phase == 0)
            {
                Check(state.Id == 0 && input.SequenceEqual("a"u8), "Reused parser state");
                state.Id = c.Id;
                state.Phase = 1;
                c.ScheduleAfter(TimeSpan.FromMilliseconds(5), 1);
            }
            // Keep the first byte buffered. A timer can write "more" while a
            // receive is still parked waiting for the rest of this frame.
            if (input.Length == 1) return;
            Check(state.Phase == 3 && input.SequenceEqual("ab"u8), "Lost or duplicated buffered input");
            c.Consume(2);
            state.Phase = 4;
            c.ScheduleAfter(TimeSpan.FromMilliseconds(5), 2);
        }

        public static void OnTimer(ref ConnectionContext c, ref Frame state, int id)
        {
            Check(state.Id == c.Id && c.CanWrite, "Stale receive completion");
            if (id == 1 && state.Phase == 1)
            {
                state.Phase = 2;
                c.Write(More);
                return;
            }
            Check(id == 2 && state.Phase == 4, "Unexpected receive deadline");
            state.Phase = 5;
            c.Write(Done);
            c.Close();
        }

        public static void OnWritable(ref ConnectionContext c, ref Frame state)
        {
            Check(c.CanWrite && state.Phase == 2, "Duplicate write callback");
            state.Phase = 3;
        }

        public static void OnClose(ref ConnectionContext c, ref Frame state) =>
            Check(state.Id == c.Id && state.Phase == 5, "Premature close");
    }

    static void Reuse(Options options)
    {
        using var server = new Server<Parser, Frame>(options with { MaxConnections = 1, CaptureFaults = true });
        for (int i = 1; i <= 8; i++)
        {
            using var peer = new Peer(server.Port);
            peer.Send("a"u8);
            if (!SpinWait.SpinUntil(() => server.Stats.WrittenBytes == 8*i - 4 ||
                server.Failure != null || server.Stats.Faults != 0, 5000) || server.Failure != null || server.Stats.Faults != 0)
                throw new IOException($"First reply failed. {server.Stats} worker={server.GetWorkerStatistics(0)} fault={server.TakeFault()}",
                    server.Failure);
            peer.Expect("more"u8);
            peer.Send("b"u8);
            peer.Expect("done"u8);
            Tests.Closed(peer);
            Wait(() => server.Stats.Active == 0, "Slot did not retire");
            var stats = server.Stats;
            Check(server.Failure == null && stats.Faults == 0 && stats.ReadBytes == 2 * i &&
                stats.WrittenBytes == 8 * i, "Incorrect completion byte accounting");
        }
    }

    sealed class Report
    {
        public int Opened, Timers, Writes, Closed;
        public readonly byte[] Body = new byte[4 * 1024 * 1024];
    }

    readonly record struct Sender(Report Report);

    readonly struct Writer : IProtocol<Sender>
    {
        public static void OnOpen(ref ConnectionContext c, ref Sender state)
        {
            c.ScheduleAfter(TimeSpan.FromMinutes(1), 0);
            Interlocked.Increment(ref state.Report.Opened);
        }

        public static void OnRead(ref ConnectionContext c, ref Sender state, ReadOnlySpan<byte> input)
        {
            Check(input.Length == 1 && input[0] is (byte)'w' or (byte)'x', "Unexpected send request");
            c.Consume(1);
            // SO_SNDBUF keeps the response larger than the local send queue.
            bool windows = OperatingSystem.IsWindows();
            Native.Option(c.DangerousGetSocketHandle(), windows ? 0xffff : 1, windows ? 0x1001 : 7, 32 * 1024);
            if (input[0] == (byte)'x') c.ScheduleAfter(TimeSpan.FromMilliseconds(5), 2);
            else
            {
                c.Write(state.Report.Body);
                c.ScheduleAfter(TimeSpan.FromMilliseconds(25), 1);
            }
        }

        public static void OnTimer(ref ConnectionContext c, ref Sender state, int id)
        {
            if (id == 2)
            {
                // Start output while the receive remains outstanding. A later
                // timer aborts both directions before the peer drains anything.
                c.Write(state.Report.Body);
                c.ScheduleAfter(TimeSpan.FromMilliseconds(25), 3);
                return;
            }
            Check(id is 1 or 3 && c.PendingBytes > 0, "Lost outstanding write");
            if (id == 3) { c.Abort(); return; }
            Interlocked.Increment(ref state.Report.Timers);
        }

        public static void OnWritable(ref ConnectionContext c, ref Sender state)
        {
            Check(c.CanWrite && c.PendingBytes == 0, "Early write completion");
            Interlocked.Increment(ref state.Report.Writes);
            c.Close();
        }

        public static void OnClose(ref ConnectionContext c, ref Sender state)
        {
            Check(!c.CancelTimer(0), "Live deadline after close");
            Interlocked.Increment(ref state.Report.Closed);
        }
    }

    static void Backpressure(Options options)
    {
        var report = new Report();
        new Random(1776).NextBytes(report.Body);
        using var server = new Server<Writer, Sender>(options with { MaxConnections = 2 }, () => new(report));
        using var idle = new Peer(server.Port);
        using (var peer = new Peer(server.Port))
        {
            peer.Send("w"u8);
            Wait(() => Volatile.Read(ref report.Timers) == 1, "Timer stranded behind blocked send");
            peer.Expect(report.Body);
            Tests.Closed(peer);
            Wait(() => server.Stats.Active == 1 && Volatile.Read(ref report.Closed) == 1, "Writer did not retire");
            Check(server.Stats.WrittenBytes == report.Body.Length, "Incorrect partial send accounting");
        }

        using (var abort = new Peer(server.Port))
        {
            abort.Send("x"u8);
            Wait(() => server.Stats.Active == 1 && Volatile.Read(ref report.Closed) == 2, "Duplex abort did not retire");
            Check(server.Stats.Faults == 0 && report.Writes == 1, "Aborted write reported success");
        }

        // Neither peer helps the kernel finish. Disposal must retire both a
        // pending receive and a stalled send before dropping their storage.
        long written = server.Stats.WrittenBytes;
        using var slow = new Peer(server.Port);
        slow.Send("w"u8);
        Wait(() => Volatile.Read(ref report.Timers) == 2 && server.Stats.WrittenBytes > written,
            "Second blocked writer did not make progress");
        server.Dispose();
        Tests.Closed(idle);
        Check(server.Failure == null && server.Stats is { Faults: 0, Active: 0 } &&
            report is { Opened: 4, Timers: 2, Writes: 1, Closed: 4 },
            $"Completion lifetime mismatch. {server.Stats}, opened={report.Opened} timers={report.Timers} " +
            $"writes={report.Writes} closed={report.Closed} failure={server.Failure}");
    }
}
