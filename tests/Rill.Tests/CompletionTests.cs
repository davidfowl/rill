using Lab;
using Rill;

internal static class CompletionTests
{
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    static void Wait(Func<bool> done, string reason) => Check(SpinWait.SpinUntil(done, 5000), reason);

    public static void Run()
    {
        bool windows = OperatingSystem.IsWindows();
        if (!windows && !(OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("RILL_TEST_RING") == "1"))
            return;

        foreach (var policy in new[] { Scheduling.Balanced, Scheduling.Steal })
        {
            var options = new Options
            {
                Workers = 2, Policy = policy, PollBatch = 1, UseIocp = windows, UseIoUring = !windows,
                ConnectionTimers = policy == Scheduling.Balanced ? TimerIndex.Heap : TimerIndex.HierarchicalWheel
            };
            Reuse(options);
            Backpressure(options);
            Console.WriteLine($"{(windows ? "IOCP" : "io_uring")} {policy} passed fragmented reads, timer writes, slot reuse, duplex abort and shutdown");
        }
        Burst(new Options { Workers = 1, PollBatch = 8, UseIocp = windows, UseIoUring = !windows });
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
            Wait(() => server.Stats.Arms >= Count, "Failed to post all idle receives");
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            foreach (var peer in peers) peer.Send([1]);
            Wait(() => server.Stats.ReadBytes == Count && server.Stats.Arms >= Count * 2, "Lost receive on wraparound");
            server.Dispose();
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
        using var server = new Server<Parser, Frame>(options with { MaxConnections = 1 });
        for (int i = 1; i <= 8; i++)
        {
            using var peer = new Peer(server.Port);
            peer.Send("a"u8);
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
            report is { Opened: 4, Timers: 2, Writes: 1, Closed: 4 }, "Completion lifetime mismatch");
    }
}
