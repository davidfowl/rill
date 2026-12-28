using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Lab;
using Rill;

static class InlineTests
{
    struct Data
    {
        public long Id;
        public int Sequence;
        public byte[] Buffer;
        public Data() => throw new InvalidOperationException("Slots must use default(TState)");
    }

    // Exercise the public native-handle escape from outside the transport.
    [DllImport("libc", EntryPoint = "getsockopt", SetLastError = true)]
    static extern int UnixOption(int fd, int level, int option, ref int value, ref int size);
    [DllImport("ws2_32.dll", EntryPoint = "getsockopt", SetLastError = true)]
    static extern int WindowsOption(nint fd, int level, int option, ref int value, ref int size);
    [DllImport("libc", SetLastError = true)] static extern int fcntl(int fd, int cmd);

    static void CheckFlags(nint fd)
    {
        Require((Native.Check(fcntl((int)fd, 1)) & 1) != 0);     // F_GETFD, FD_CLOEXEC
        Require((Native.Check(fcntl((int)fd, 3)) & 0x800) != 0); // F_GETFL, O_NONBLOCK
    }

    static int closed, reportedOption;
    static Exception? probeError;
    static void Require(bool value)
    {
        if (!value) throw new InvalidOperationException("Inline protocol invariant");
    }

    readonly struct Probe : IProtocol<Data>
    {
        public static void OnOpen(ref ConnectionContext c, ref Data state)
        {
            Require(state.Id == 0 && state.Sequence == 0 && state.Buffer == null);
            state.Id = c.Id;
            nint fd = c.DangerousGetSocketHandle();
            if (OperatingSystem.IsLinux()) CheckFlags(fd);
            // TCP_NODELAY (IPPROTO_TCP = 6) is set by Rill on every accepted stream.
            // Winsock may return a short boolean. Zero the whole destination
            // before the call so bytes outside the result cannot make it true.
            int size = sizeof(int), value = 0;
            bool win = OperatingSystem.IsWindows();
            int result = win
                ? WindowsOption(fd, 6, 1, ref value, ref size)
                : UnixOption((int)fd, 6, 1, ref value, ref size);
            int error = Marshal.GetLastPInvokeError();
            if (result != 0 || value == 0 || !(size == sizeof(int) || (win && size is 1 or 2)))
            {
                var ex = new InvalidOperationException(
                    $"getsockopt TCP_NODELAY returned {result}, error {error}, size {size}, value {value}");
                Interlocked.CompareExchange(ref probeError, ex, null);
                throw ex;
            }
            if (Interlocked.Exchange(ref reportedOption, 1) == 0)
                Console.WriteLine($"Native TCP_NODELAY returned {size} bytes, value {value}");
            state.Buffer = new byte[4];
            c.ScheduleAfter(TimeSpan.FromMinutes(1), 0);
            c.Write("ready"u8.ToArray());
        }

        public static void OnRead(ref ConnectionContext c, ref Data state, ReadOnlySpan<byte> input)
        {
            Require(c.Id == state.Id);
            if (input.Length < 4) return;
            Require(BinaryPrimitives.ReadInt32BigEndian(input) == ++state.Sequence);
            c.Consume(4);
            c.PauseReads();
            c.ScheduleAt(0, 1);
            c.Yield();
        }

        public static void OnTimer(ref ConnectionContext c, ref Data state, int timerId)
        {
            Require(timerId == 1 && c.Id == state.Id && c.ReadsPaused && c.CanWrite);
            BinaryPrimitives.WriteInt32BigEndian(state.Buffer, state.Sequence);
            c.Write(state.Buffer);
        }

        public static void OnWritable(ref ConnectionContext c, ref Data state)
        {
            Require(c.CanWrite && c.Id == state.Id);
            if (state.Sequence == 4) c.Close();
            else c.ResumeReads();
        }

        public static void OnClose(ref ConnectionContext c, ref Data state)
        {
            Require(c.Id == state.Id && !c.CancelTimer(0) && state.Sequence == 4);
            Interlocked.Increment(ref closed);
        }
    }

    readonly struct FaultProbe : IProtocol<Data>
    {
        public static void OnRead(ref ConnectionContext c, ref Data state, ReadOnlySpan<byte> input)
        {
            Require(state.Id == 42 && state.Sequence == 0 && state.Buffer == null);
            state.Buffer = input[..1].ToArray();
            state.Sequence++;
            if (input[0] == (byte)'!') throw new ApplicationException("Read failed");
            c.Consume(1);
            c.Write(state.Buffer);
            c.Close();
        }

        public static void OnClose(ref ConnectionContext c, ref Data state)
        {
            if (state.Buffer?[0] == (byte)'!') throw new ApplicationException("Cleanup failed");
        }
    }

    static void TestFaults()
    {
        int attempts = 0;
        var admission = new ApplicationException("Admission failed");
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        using var server = new Server<FaultProbe, Data>(new Options { Workers = 1, MaxConnections = 1, CaptureFaults = true },
            createState: () =>
            {
                if (++attempts == 1) throw admission;
                Data seed = default;
                seed.Id = 42;
                return seed;
            });
        using (var peer = new Peer(server.Port))
        {
            Require(SpinWait.SpinUntil(() => server.Stats is { Accepted: 0, Active: 0, Faults: 1 }, 5000));
            var sample = server.TakeFault();
            Require(sample is { Source: FaultSource.StateFactory, ConnectionId: null } &&
                ReferenceEquals(sample.Exception, admission) && sample.Timestamp >= start &&
                sample.Timestamp <= System.Diagnostics.Stopwatch.GetTimestamp() &&
                sample.ManagedThreadId != Environment.CurrentManagedThreadId);
            Require(server.TakeFault() == null);
        }
        using (var peer = new Peer(server.Port))
        {
            peer.Send("!"u8);
            Require(SpinWait.SpinUntil(() => server.Stats is { Active: 0, Faults: 3 }, 5000));
            // OnClose also threw. It must not overwrite the original read error.
            var sample = server.TakeFault();
            Require(sample is { Source: FaultSource.Turn, ConnectionId: not null,
                Exception: ApplicationException { Message: "Read failed" } });
            Require(server.TakeFault() == null);
        }
        using (var peer = new Peer(server.Port))
        {
            peer.Send("x"u8);
            peer.Expect("x"u8);
            Require(SpinWait.SpinUntil(() => server.Stats.Active == 0, 5000));
        }
        Require(server.Stats is { Accepted: 2, Faults: 3 } && server.Failure == null && server.TakeFault() == null);
    }

    static void CheckIdleWake(TimerIndex index)
    {
        using var ready = new CountdownEvent(2);
        using var fired = new CountdownEvent(128);
        var server = new Server<Probe, Data>(new Options { Workers = 2, ConnectionTimers = index });
        try
        {
            for (int i = 0; i < 2; i++)
            {
                server.ScheduleAt(System.Diagnostics.Stopwatch.GetTimestamp() + 60 * System.Diagnostics.Stopwatch.Frequency,
                    () => throw new Exception("Unexpected late timer"), i);
                server.ScheduleAt(0, () => ready.Signal(), i);
            }
            Require(ready.Wait(5000));
            // Let both workers block on the far deadline. A missing eventfd
            // wake would leave this batch waiting for the one-second cap.
            Thread.Sleep(80);
            Parallel.For(0, fired.InitialCount, i => server.ScheduleAt(0, () => fired.Signal(), i & 1));
            Require(fired.Wait(750));
            Thread.Sleep(80);
        }
        finally
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            server.Dispose();
            Require(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds < 750);
        }
        Require(server.Stats.Faults == 0 && server.Failure == null);
    }

    public static void Run()
    {
        if (OperatingSystem.IsLinux())
        {
            foreach (var index in Enum.GetValues<TimerIndex>()) CheckIdleWake(index);
            foreach (int code in new[] { 4, 11, 64, 71, 92, 95, 100, 101, 103, 104, 112, 113 })
                Require(Native.RetryAccept(code));
            foreach (int code in new[] { 9, 12, 22, 23, 24, 88, 105 })
                Require(!Native.RetryAccept(code));
            nint listener = Native.Listen(0, false, out int port);
            try
            {
                CheckFlags(listener);
                Require(Native.Accept(listener) == -1 && Native.Again(Native.Error));
                using var client = new Peer(port);
                Require((Native.Check(fcntl((int)client.Fd, 1)) & 1) != 0);     // FD_CLOEXEC
                Require((Native.Check(fcntl((int)client.Fd, 3)) & 0x800) == 0); // blocking
            }
            finally { Native.Close(listener); }
        }
        TestFaults();
        Span<byte> messages = stackalloc byte[16];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteInt32BigEndian(messages[(4 * i)..], i + 1);
        foreach (var policy in Enum.GetValues<Scheduling>())
        {
            using var server = new Server<Probe, Data>(new Options { Workers = 2, Policy = policy, MaxConnections = 80 });
            for (int pass = 0; pass < 2; pass++)
            {
                int start = closed;
                var peers = new List<Peer>();
                try
                {
                    // Cross a page boundary, release all slots, then force reuse.
                    for (int i = 0; i < 80; i++) peers.Add(new Peer(server.Port));
                    foreach (var p in peers) { p.Expect("ready"u8); p.Send(messages[..2]); }
                    foreach (var p in peers) p.Send(messages[2..]);
                    foreach (var p in peers) p.Expect(messages);
                    Require(SpinWait.SpinUntil(() => Volatile.Read(ref closed) == start + peers.Count &&
                        server.Stats.Active == 0, 5000));
                    Require(server.Failure == null && server.Stats.Faults == 0);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"Inline protocol {policy}, pass {pass}, {server.Stats}", probeError ?? server.Failure ?? ex);
                }
                finally { foreach (var p in peers) p.Dispose(); }
            }
        }
        Console.WriteLine("Inline state, callback failures, native TCP_NODELAY, fragmented frames, timers, pause, yield and slot reuse passed");
    }
}
