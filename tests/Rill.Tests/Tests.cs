using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Lab;
using Rill;

static class Tests
{
    sealed class Echo : ISession, IDisposable
    {
        internal static int Disposals;
        int busy;
        public Reply Receive(ReadOnlySpan<byte> input)
        {
            if (Interlocked.Exchange(ref busy, 1) != 0) throw new Exception("Concurrent owner");
            try
            {
                int end = input.IndexOf((byte)10);
                if (end < 0) return Reply.More;
                if (input[0] == '!') throw new ApplicationException("intentional");
                if (input[0] == '?') return new(int.MaxValue, default);
                return new(end + 1, input[..(end + 1)].ToArray(), input[0] == '#');
            }
            finally { Volatile.Write(ref busy, 0); }
        }
        public void Dispose() => Interlocked.Increment(ref Disposals);
    }
    static void Require(bool success, string reason)
    {
        if (!success) throw new Exception(reason);
    }
    static void Wait(Func<bool> done)
    {
        if (!SpinWait.SpinUntil(done, 5000)) throw new TimeoutException("Server did not reach expected state");
    }
    internal static void Closed(Peer p)
    {
        Span<byte> one = stackalloc byte[1];
        int n = Native.Read(p.Fd, one);
        Require(n == 0 || (n < 0 && Native.Error is 104 or 54 or 10054), "Expected EOF or connection reset");
    }

    public static void Run()
    {
        TestOptionBounds();
        WorkerStall.Run();
        TestInputTail();
        // Check the built library and native load generator. The optional
        // Kestrel reference server is a separate assembly with its own stack.
        foreach (var assembly in new[] { typeof(Server).Assembly, typeof(Peer).Assembly })
        {
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                string name = reference.Name!;
                Require(!name.StartsWith("System.Net.", StringComparison.Ordinal) &&
                    !name.StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal) &&
                    name != "System.IO.Pipelines", $"Unexpected network dependency in {assembly.GetName().Name}: {name}");
            }
        }
        Console.WriteLine("Library and load generator have no managed networking assembly references");
        if (!OperatingSystem.IsWindows()) ConnectTests.Run();
        BatchTests.Run();
        CompletionTests.Run();
#if RILL_POLL_PAIR
        PairedPollTests.Run();
#endif
        TestSlots();
        TestReadiness();
        TestSenderOrder();
        TestArrivalBatch();
        TestRefillTrace();
        if (OperatingSystem.IsLinux()) TestShortReply();
        if (OperatingSystem.IsLinux()) TestPlacementList();
        if (OperatingSystem.IsLinux()) TestReadyBurst();
        TimerTests.Test();
        ProtocolTests.Run();
        InlineTests.Run();
        AsyncTests.Run();
        WebSocketModelTests.Run();
        WebSocketAppTests.Run();
        OutputTests.Run();
        SharedPayloadTests.Run();
        HttpTests.Run();
        BulkTests.Run();
        UpgradeTests.Run();
        WebSocketTests.Run();
        Require(Realtime.Accept("dGhlIHNhbXBsZSBub25jZQ==") == "s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", "WebSocket handshake");
        foreach (var mode in Enum.GetValues<Scheduling>())
            foreach (var poll in mode == Scheduling.Balanced && OperatingSystem.IsLinux()
                ? Enum.GetValues<EpollMode>() : new[] { EpollMode.OneShot })
            {
                int initial = Echo.Disposals;
                using var s = new Server(() => new Echo(), new() { Workers = 3, Policy = mode, BalancedPoll = poll, MaxInputBytes = 12000, Quantum = 1024 });
                using (var p = new Peer(s.Port))
                {
                    p.Send("spl"u8);
                    Wait(() => s.Stats.ReadBytes == 3);
                    p.Send("it\nnext\n"u8);
                    p.Expect("split\nnext\n"u8);
                    byte[] line = Encoding.ASCII.GetBytes(new string('x', 11999) + "\n");
                    p.Send(line); p.Expect(line);
                    p.Send("#end\n"u8); p.Expect("#end\n"u8);
                    Closed(p);
                }
                using (var p = new Peer(s.Port))
                {
                    p.Send("final\nline\n"u8);
                    Native.Check(Native.shutdown(p.Fd, 1)); // FIN after the last request
                    p.Expect("final\nline\n"u8);
                    Closed(p);
                }
                using (var p = new Peer(s.Port)) { p.Send(new byte[12000]); Closed(p); }
                using (var p = new Peer(s.Port)) { p.Send("!\n"u8); Closed(p); }
                using (var p = new Peer(s.Port)) { p.Send("?\n"u8); Closed(p); }
                var failures = new ConcurrentQueue<Exception>();
                var tasks = Enumerable.Range(0, 8).Select(i => new Thread(() =>
                {
                    try
                    {
                        byte[] input = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat($"message-{i}\n", 512)));
                        for (int k = 0; k < 8; k++)
                        {
                            using var p = new Peer(s.Port);
                            p.Send(input);
                            p.Expect(input);
                        }
                    }
                    catch (Exception e) { failures.Enqueue(e); }
                })).ToArray();
                foreach (var thread in tasks) thread.Start();
                foreach (var thread in tasks) thread.Join();
                if (!failures.IsEmpty) throw new AggregateException(failures);
                Wait(() => s.Stats.Active == 0 && Echo.Disposals == initial + 69);
                Require(s.Failure == null && s.Stats.Faults == 2 && s.TakeFault() == null,
                    "Handler isolation, default fault retention or shutdown");
                using (var http = new Server(() => new ObjectSession(), new() { Workers = 1, Policy = mode, BalancedPoll = poll }))
                {
                    var (q, r) = Load.Request("http", 0);
                    using var slow = new Peer(http.Port);
                    for (int k = 0; k < 12; k++) slow.Send(q);
                    Wait(() => mode == Scheduling.Rearm ? http.Stats.WrittenBytes > 0 : http.Stats.WouldBlock > 0);
                    using var other = new Peer(http.Port);
                    other.Send(q); other.Expect(r.Span);
                    Require(http.Stats.WrittenBytes < 13L * r.Length, "Slow reader should still have outstanding data");
                    for (int k = 0; k < 12; k++) slow.Expect(r.Span);
                    Require(http.Failure == null && http.Stats.Faults == 0, "Backpressure");
                }
                using (var cache = new Server(() => new CacheSession(), new() { Workers = 1, Policy = mode, BalancedPoll = poll }))
                {
                    var (q, r) = Load.Request("redis", 23);
                    using var p = new Peer(cache.Port);
                    p.Send(q.AsSpan(0, 9)); p.Send(q.AsSpan(9)); p.Expect(r.Span);
                }
                using (var ws = new Server(() => new Realtime(), new() { Workers = 1, Policy = mode, BalancedPoll = poll }))
                {
                    using var p = new Peer(ws.Port);
                    p.Upgrade();
                    p.Send([0x89, 0x81, 0x01, 0, 0, 0, 0x40]); p.Expect([0x8a, 1, 0x41]);
                    byte[] ping = new byte[131];
                    ping[0] = 0x89; ping[1] = 0xfd;
                    for (int i = 2; i < ping.Length; i++) ping[i] = (byte)i;
                    p.Send(ping.AsSpan(0, 8)); p.Send(ping.AsSpan(8));
                    byte[] pong = new byte[127];
                    pong[0] = 0x8a; pong[1] = 125;
                    for (int i = 0; i < 125; i++) pong[i + 2] = (byte)(ping[6 + i] ^ ping[2 + i % 4]);
                    p.Expect(pong);
                    if (OperatingSystem.IsLinux())
                    {
                        Require(!p.TryVerify(), "An empty FIFO must stay at the same sequence");
                        p.Update(7);
                        Wait(p.TryVerify);
                        Require(!p.TryVerify(), "A ready reply must be consumed exactly once");
                    }
                    for (int i = 0; i < 100; i++) { p.Update(i - 55); p.Verify(); }
                    p.Goodbye(); Closed(p);
                }
                Console.WriteLine($"{mode}/{poll}: framing, FIN, limits, callback isolation, churn, backpressure and three protocol checks passed");
            }
        using (var cap = new Server(() => new Echo(), new() { Workers = 1, MaxConnections = 1 }))
        {
            using var keep = new Peer(cap.Port);
            keep.Send("a\n"u8); keep.Expect("a\n"u8);
            using var reject = new Peer(cap.Port);
            Closed(reject);
            Require(cap.Stats.Rejected == 1, "Admission control");
            cap.Dispose();
            Closed(keep);
        }
        Console.WriteLine("Admission limit and shutdown passed");
        TestSteals();
    }
    static void TestInputTail()
    {
        var c = new Connection(-1, 0);
        byte[]? spare = System.Buffers.ArrayPool<byte>.Shared.Rent(Connection.InitialInputBytes);
        var initial = spare;
        try
        {
            // A pool bucket can be larger than the protocol's actual limit.
            var tail = c.Tail(7, ref spare);
            Require(spare == null && c.Input == initial && tail.Length == 7, "Spare or input limit lost");
            "abcdefg"u8.CopyTo(tail);
            c.End = 7;
            Require(c.Tail(7, ref spare).IsEmpty, "Full unconsumed input has writable space");
            c.Start = 3;
            tail = c.Tail(7, ref spare);
            Require(c.Start == 0 && c.End == 4 && tail.Length == 3 && c.Input == initial, "Lost compacted range");
            "hij"u8.CopyTo(tail);
            Require(initial.AsSpan(0, 7).SequenceEqual("defghij"u8), "Compaction damaged the unconsumed suffix");
            c.Release();

            const int limit = Connection.InitialInputBytes + 7;
            var first = c.Tail(limit, ref spare);
            first.Fill(42);
            c.End = first.Length;
            tail = c.Tail(limit, ref spare);
            Require(c.Start == 0 && c.End + tail.Length == limit &&
                !c.Input.AsSpan(0, c.End).ContainsAnyExcept((byte)42), "Growth changed the buffered prefix or limit");
        }
        finally
        {
            c.Release();
            if (spare != null) System.Buffers.ArrayPool<byte>.Shared.Return(spare);
        }
    }

    static void TestOptionBounds()
    {
        // Validate the public bounds without starting 128 threads, allocating
        // the largest input buffer or binding a potentially occupied port.
        var defaults = new Options();
        Require(defaults.Workers == Math.Clamp(Environment.ProcessorCount, 1, 8), "Automatic worker count");
        Require(defaults.MaxConnections == 8192 && defaults.MaxInputBytes == 65536 &&
            defaults.MaxResponseBytes == 4 * 1024 * 1024 && defaults.Quantum == 65536, "Capacity defaults");
        Options.Validate(defaults with { Workers = 1, MaxConnections = 1, MaxInputBytes = 1,
            MaxResponseBytes = 1, Quantum = 1024, PollBatch = 1, Port = 0 });
        Options.Validate(defaults with { Workers = 128, MaxConnections = 8193, MaxInputBytes = 64 * 1024 * 1024,
            MaxResponseBytes = int.MaxValue, Quantum = 16 * 1024 * 1024, PollBatch = 64, Port = 65535 });
        foreach (var invalid in new[]
        {
            defaults with { Workers = 0 }, defaults with { Workers = 129 },
            defaults with { MaxConnections = 0 }, defaults with { MaxResponseBytes = 0 },
            defaults with { MaxInputBytes = 0 }, defaults with { MaxInputBytes = 64 * 1024 * 1024 + 1 },
            defaults with { Quantum = 1023 }, defaults with { Quantum = 16 * 1024 * 1024 + 1 },
            defaults with { PollBatch = 0 }, defaults with { PollBatch = 65 },
            defaults with { Port = -1 }, defaults with { Port = 65536 },
            defaults with { Policy = (Scheduling)(-1) }, defaults with { ConnectionTimers = (TimerIndex)(-1) }
        })
        {
            try { Options.Validate(invalid); }
            catch (ArgumentOutOfRangeException) { continue; }
            throw new Exception($"Expected invalid options to be rejected: {invalid}");
        }
        Console.WriteLine("Option defaults and inclusive bounds passed");
    }

    static void TestSlots()
    {
#if RILL_SLOT_STUDY
        foreach (int workers in new[] { 1, 2, 3, 4, 7, 64, 128 })
        {
            var pages = new Server<SessionAdapter, SessionAdapter>.Slots(192, workers);
            var keys = new HashSet<int>();
            for (int i = 0; i < 192; i++)
            {
                int home = i % workers;
                int key = pages.Add(new Connection(i, home), default);
                Require(keys.Add(key) && key is >= 1 and <= 192 && pages.At(key).Home == home, "Worker placement");
                if (workers == 4) Require((key-1)%64/16 == home, "Worker group");
            }
            var freed = keys.Where(key => key % 3 == 1).ToArray();
            foreach (int key in freed) { pages.Remove(key); keys.Remove(key); }
            foreach (int _ in freed) Require(keys.Add(pages.Add(new Connection(1, 0), default)), "Skewed refill");
            Require(keys.Count == 192 && pages.Count == 192, "Stranded slot");
        }
#endif
        var slots = new Server<SessionAdapter, SessionAdapter>.Slots(128);
        var entry = new Connection(42, 0);
        for (int i = 1; i <= 65; i++) Require(slots.Add(entry, default) == i, "slot index");
        foreach (int id in new[] { 1, 65 }) // Both a retained and a reclaimed page
        {
            long stale = slots.At(id).Tag(id);
            Require(slots.IsCurrent(stale), "current cookie");
            slots.Remove(id);
            Require(!slots.IsCurrent(stale), "released cookie");
            Require(slots.Add(entry, default) == id, "slot reuse");
            Require(!slots.IsCurrent(stale) && slots.IsCurrent(slots.At(id).Tag(id)), "stale cookie accepted");
        }
        Require(!slots.IsCurrent(0) && !slots.IsCurrent(-1), "reserved cookie");
        Console.WriteLine("Stale readiness rejected across slot and page reuse");
    }

    readonly record struct BurstState(Action OnBurst, Action? OnExpiry);

    readonly struct ByteReply : IProtocol<BurstState>
    {
        static readonly byte[] Ack = [1];
        public static void OnRead(ref ConnectionContext connection, ref BurstState state, ReadOnlySpan<byte> input)
        {
            bool burst = input[0] == 2;
            if (burst) state.OnBurst();
            connection.Consume(1);
            if (burst && state.OnExpiry != null)
            {
                connection.ScheduleAt(0, 77);
                connection.Yield();
                return;
            }
            connection.Write(Ack);
        }

        public static void OnTimer(ref ConnectionContext connection, ref BurstState state, int timerId)
        {
            Require(timerId == 77, "Unexpected burst deadline");
            state.OnExpiry!();
            connection.Write(Ack);
        }
    }

    static void TestPlacementList()
    {
        const string variable = "RILL_TEST_CPU_LIST";
        string? prior = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, "65,0,1023");
            Require(ThreadPlacement.Read(variable, 3)!.SequenceEqual(new[] { 65, 0, 1023 }), "CPU order");
            foreach (var input in new[] { "0", "0,0", "0,1,2", "3,", ",4", "1,-1", "x,0", "0,1024" })
            {
                Environment.SetEnvironmentVariable(variable, input);
                try { ThreadPlacement.Read(variable, 2); }
                catch (ArgumentException) { continue; }
                throw new IOException($"Invalid CPU assignment accepted {input}");
            }
        }
        finally { Environment.SetEnvironmentVariable(variable, prior); }
    }

    sealed class Fragment : ISession
    {
        int step;
        public Reply Receive(ReadOnlySpan<byte> input)
        {
            if (input.IsEmpty) return Reply.More;
            return new(1, ++step % 2 == 1 ? new byte[] { 0x82, 16, 0 } : new byte[15]);
        }
    }

    static void TestShortReply()
    {
        using var server = new Server(() => new Fragment(), new() { Workers = 1 });
        using var p = new Peer(server.Port);
        var data = new byte[18];
        int n = 0;
        foreach (bool probe in new[] { true, false })
        {
            p.Send([1]);
            Wait(() => !p.VerifyHead(data, ref n, true) && n == 3);
            Require(!p.VerifyHead(data, ref n, true) && n == 3, "Partial head lost on EAGAIN");
            p.Send([2]);
            Wait(() => p.VerifyHead(data, ref n, probe));
            Require(n == 0, "Partial head was not cleared");
        }

        using var other = new Peer(server.Port);
        Peer.PendingReply a = default, b = default;
        p.Send([1]);
        Wait(() => !a.TryRead(p) && a.Received == 3);
        other.Send([1, 2]);
        Wait(() => b.TryRead(other));
        Require(!a.TryRead(p) && a.Received == 3 && b.Received == 0, "Interleaved replies lost their partial frames");
        p.Send([2]);
        Wait(() => a.TryRead(p));
        Require(a.Received == 0, "Completed socket retained partial state");
    }

    static void TestRefillTrace()
    {
        // Each deadline is 500 ticks after its arrival. The first group
        // has one late reply. A silent group must not erase its timestamps.
        RefillTrace t = default;
        t.Observe(100, 650, 1050, 500);
        t.EndGroup();
        t.EndGroup();
        t.Observe(150, 1100, 1200, 500); // late at previous first dispatch
        t.Observe(550, 1110, 1210, 500); // previous last verification
        t.Observe(600, 1115, 1220, 500); // current first dispatch
        t.Observe(620, 1120, 1230, 500); // own dispatch
        t.Observe(630, 1121, 1240, 500); // own verification
        t.Observe(800, 1122, 1250, 500); // on time
        t.EndGroup();
        Require(t.Replies == 7 && t.Groups == 2 && t.BusyTicks == 550, "Refill group duration");
        Require(t.BeforePrevious == 1 && t.DuringPrevious == 1 && t.Between == 2 &&
            t.Sending == 1 && t.Verifying == 1, "Each missed deadline must be counted exactly once");
    }

    static void TestArrivalBatch()
    {
        // A slow reply can survive a full lap. Do not reserve arrivals
        // beyond it or charge the silent position when wrapping.
        long[] pending = [0, 0, 0, 0, 0];
        Require(ArrivalBatch.ReadySlots(pending, 1023, 1026, 5, true) == 4, "Silent slot charged");
        Require(ArrivalBatch.ReadySlots(pending, 1023, 1026, 5, false) == 5, "Active slot skipped");
        pending[2] = 123;
        Require(ArrivalBatch.ReadySlots(pending, 1023, 1026, 5, true) == 3, "Claim crossed a pending reply");
        Require(ArrivalBatch.ReadySlots(pending, 1023, 1026, 2, true) == 2, "Claim exceeded available credits");
        Require(ArrivalBatch.ReadySlots(pending, 1023, 1024, 3, true) == 0, "Silent position before busy socket");
        Require(ArrivalBatch.ReadySlots(pending, 1023, 1025, 3, false) == 0, "Busy socket reused");

        // Includes a silent position (1024), lane wrap and a partial final
        // group. Reordering must preserve every socket's two timestamps.
        const int first = 1011, endExclusive = 1035;
        for (int size = 1; size <= endExclusive - first; size++)
        for (int head = first; head < endExclusive; head++)
        {
            int Wrap(int offset) => first + (head - first + offset) % (endExclusive - first);
            for (int i = 0; i < size; i++)
            {
                var pair = ArrivalBatch.TailFirst(first, endExclusive, Wrap(size), size, i);
                int expected = (size - 1 + i) % size;
                Require(pair == (Wrap(expected), expected), "Tail-first verification lost its timestamp or socket");
            }
        }

        const int limit = 80012;
        var sent = new int[limit];
        long lastClaimed = -1;
        Parallel.For(0, 3, lane =>
        {
            int size = 17;
            while (true)
            {
                long start = ArrivalBatch.Claim(ref lastClaimed, size);
                if (start >= limit) break;
                long last = ArrivalBatch.Last(start, limit, 1, size);
                for (long i = start; i <= last; i++) Interlocked.Increment(ref sent[i]);
                size = 7 - lane;
            }
        });
        Require(sent.All(n => n == 1), "Pooled batch skipped or repeated an arrival");

        // Two senders with eight slots each. No extra credit until the
        // sixteenth arrival is due. Slot zero is silent for one sender.
        long claimed = -1, due = 15 * Stopwatch.Frequency / 1000;
        Require(ArrivalBatch.TryClaimBacklog(ref claimed, 50, due - 1, 1000, 2, 8, 7) == -1 &&
            claimed == -1, "Catch-up claimed a future group");
        Require(ArrivalBatch.TryClaimBacklog(ref claimed, 50, due, 1000, 2, 8, 7) == 0 &&
            claimed == 6, "Catch-up counted a silent position");
        Require(ArrivalBatch.TryClaimBacklog(ref claimed, 50, due, 1000, 2, 8, 8) == -1 &&
            claimed == 6, "Two senders claimed the same backlog");
        Require(ArrivalBatch.TryClaimBacklog(ref claimed, 22, 2 * due, 1000, 2, 8, 8) == -1 &&
            claimed == 6, "Catch-up extended a short final group");
        Array.Clear(sent);
        lastClaimed = -1;
        Parallel.For(0, 4, lane =>
        {
            while (true)
            {
                int size = 32 - lane;
                long start = ArrivalBatch.TryClaimBacklog(ref lastClaimed, limit, Stopwatch.Frequency, limit, 4, 32, size);
                if (start < 0)
                {
                    size = 7;
                    start = ArrivalBatch.Claim(ref lastClaimed, size);
                }
                if (start >= limit) break;
                for (long i = start; i < Math.Min(start + size, limit); i++) Interlocked.Increment(ref sent[i]);
            }
        });
        Require(sent.All(n => n == 1), "Competing catch-up groups lost or repeated an arrival");
        for (long pause = 125_000_000; pause < 4_000_000_000; pause += 250_000_000)
        {
            long resume = pause + 2_000_000;
            Require(RecoveryProbe.Release(pause - 1) == pause - 1 && RecoveryProbe.Release(pause) == resume &&
                RecoveryProbe.Release(resume - 1) == resume && RecoveryProbe.Release(resume) == resume,
                "Incorrect diagnostic pause boundary");
        }

        foreach (var (start, end) in new[] { (0, 1024), (1011, 1035), (1024, 4096), (4090, 8199) })
        foreach (int width in new[] { 1, 12, end - start })
        {
            int active = 0;
            for (int i = start; i < start + width; i++) if (i % 1024 != 0) active++;
            for (int offset = start; offset < end; offset++)
            {
                Require(ArrivalBatch.ActiveSlots(start, end, offset, width) == active, "Silent slot at FIFO wrap");
                if (offset % 1024 == 0) active++;
                if ((start + (offset - start + width) % (end - start)) % 1024 == 0) active--;
            }
        }
        for (int lane = 0; lane < 3; lane++)
        for (int ordinal = lane; ordinal < 101; ordinal += 3)
        {
            long last = ArrivalBatch.Last(ordinal, 101, 3, 7);
            Require(last >= ordinal && last < 101 && last % 3 == lane &&
                (last == ordinal + 18 || last + 3 >= 101), "Incorrect arrival group boundary");
        }
    }

    static void TestSenderOrder()
    {
        const int count = 4096;
        // Reproduce the global shuffle used in the previous measurements.
        var expected = Enumerable.Range(0, count).ToArray();
        var random = new Random(1776);
        for (int i = count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (expected[i], expected[j]) = (expected[j], expected[i]);
        }
        Require(RefreshLab.Order(count, 1).SequenceEqual(expected), "Global sequence changed");
        foreach (int groups in new[] { 2, 4, 8 })
        {
            var order = RefreshLab.Order(count, groups);
            Require(order.Order().SequenceEqual(Enumerable.Range(0, count)), "Missing or duplicate socket");
            for (int i = 0; i < count; i++)
                Require(order[i] % groups == i / (count / groups), "Sender crossed a worker partition");
        }
    }

    // Make more sockets readable than fit in one epoll batch. The worker
    // acknowledges one byte per connection before and after the burst.
    static void TestReadyBurst()
    {
        foreach (var (batch, finish, defer) in new[] { (64, false, false), (8, false, false), (1, true, false), (64, true, false), (64, true, true) })
        {
            using var waiting = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            int received = 0, observed = 0, expired = 0, beforeExpiry = 0;
            long initialEvents = 0, firstBatch = 0;
            // A yield puts the connection behind the entire returned batch.
            // Its deadline must coalesce with that continuation.
            Action? onExpiry = defer ? () =>
            {
                if (Interlocked.Increment(ref expired) == 1) Volatile.Write(ref beforeExpiry, received);
            } : null;
            Action onBurst = () => throw new InvalidOperationException("Unexpected admission");
            using var server = new Server<ByteReply, BurstState>(new()
            {
#if RILL_IDLE_PROBES
                IdleProbes = finish ? 16 : 4,
#endif
                Workers = 1, Policy = Scheduling.Balanced, PollBatch = batch, FinishReadyBatch = finish
            }, createState: () => new(onBurst, onExpiry));
            // A longer wait between epoll calls must not defer timer checks.
            // Arm from inside the first burst callback with more sockets ready.
            var control = (IServerControl)server;
            onBurst = () =>
            {
                if (++received == 1)
                {
                    firstBatch = control.Readiness.Events - initialEvents;
                    server.ScheduleAt(0, () => Volatile.Write(ref observed, received));
                }
            };
            var clients = new List<Peer>();
            try
            {
                int size = defer ? 24 : 96;
                for (int i = 0; i < size; i++)
                {
                    var client = new Peer(server.Port);
                    clients.Add(client);
                    client.Send([1]);
                    client.Expect([1]);
                }
                server.ScheduleAt(0, () =>
                {
                    waiting.Set();
                    if (!release.Wait(5000)) throw new TimeoutException();
                });
                Require(waiting.Wait(5000), "Worker did not pause");
                var paused = server.GetWorkerStatistics(0);
                var before = control.Readiness;
                initialEvents = before.Events;
                foreach (var client in clients) client.Send([2]);
                // Data is ready in the kernel. It cannot reach the runnable
                // queue until the blocked timer callback returns to the loop.
                Require(paused == server.GetWorkerStatistics(0) && paused.OutstandingIo == null &&
                    paused.ReadBytes == size && paused.WrittenBytes == size, "Blocked worker snapshot");
                release.Set();
                foreach (var client in clients) client.Expect([1]);
                Require(Volatile.Read(ref observed) == 1, "Worker timer was delayed by a readiness batch");
                Require(firstBatch > 0 && firstBatch <= batch, "Poll exceeded configured batch");
                if (defer)
                {
                    Require(firstBatch > 1 && Volatile.Read(ref beforeExpiry) >= firstBatch,
                        "Yield overtook a ready socket");
                    Require(Volatile.Read(ref expired) == size, "Lost or duplicate burst deadline");
                }
                var after = control.Readiness;
                long repeats = after.Repeats - before.Repeats;
                Require(after.Events - before.Events == clients.Count + repeats, "Lost readiness");
                Require(batch == 64 && !finish ? repeats > 0 : repeats == 0, "Unexpected repeated readiness");
                foreach (var client in clients) { client.Send([1]); client.Expect([1]); }
                Require(server.Failure == null && server.Stats.Faults == 0, "Burst corrupted worker state");
                Console.WriteLine($"LT burst batch={batch} finish={finish} defer={defer} repeats={repeats}");
            }
            finally
            {
                release.Set();
                foreach (var client in clients) client.Dispose();
            }
        }
    }

    static void TestReadiness()
    {
        using var server = new Server(() => new Echo(), new() { Workers = 1 });
        long[] events = new long[4];
        const long cookie = unchecked((long)0x89abcdef00000001UL);
        foreach (var mode in OperatingSystem.IsLinux() ? Enum.GetValues<EpollMode>() : new[] { EpollMode.OneShot })
        {
            using var peer = new Peer(server.Port);
            using var poll = Poller.Create(mode);
            int recordBytes = OperatingSystem.IsWindows() ? 0 : OperatingSystem.IsMacOS() ? Poller.MaxEventBytes :
                Poller.PackedEpoll ? Poller.PackedEventBytes : Poller.PaddedEventBytes;
            Require(poll.ScratchBytes(Options.MaxEventsPerPoll) == Options.MaxEventsPerPoll * recordBytes,
                "Native event layout no longer matches the fixed worker buffer");
            int capacity = poll.ScratchBytes(events.Length);
            var scratch = new byte[capacity + 32];
            Array.Fill(scratch, (byte)0xa5);
            if (capacity != 0)
            {
                try
                {
                    poll.Wait(events, 0, scratch.AsSpan(0, capacity - 1));
                    throw new Exception("Accepted a short native event buffer");
                }
                catch (ArgumentOutOfRangeException) { }
            }
            void Ready()
            {
                int n = 0;
                Array.Fill(events, -2L);
                Wait(() => (n = poll.Wait(events, 25000, scratch.AsSpan(0, capacity))) != 0);
                Require(n == 1 && events[0] == cookie, $"Readiness count {n}, cookie {events[0]:x}");
                Require(!events.AsSpan(1).ContainsAnyExcept(-2L), "Decoded an unused native event");
                Require(!scratch.AsSpan(capacity).ContainsAnyExcept((byte)0xa5), "Native batch exceeded capacity");
            }
            poll.Arm(peer.Fd, false, true, cookie);
            peer.Send("readable\n"u8);
            Ready();
            // Consume only a single byte. LT repeats, ET needs another edge,
            // and EPOLLONESHOT must be explicitly rearmed.
            peer.Expect("r"u8);
            Require(poll.Wait(events, 0, scratch) == (mode == EpollMode.Level ? 1 : 0), "unexpected repeated readiness");
            if (mode == EpollMode.OneShot)
            {
                poll.Arm(peer.Fd, false, false, cookie);
                Ready();
            }
            peer.Expect("eadable\n"u8);
            Require(poll.Wait(events, 0, scratch) == 0, "idle read interest");
            if (mode == EpollMode.Level)
            {
                poll.Arm(peer.Fd, true, false, cookie);
                Ready();
                Require(poll.Wait(events, 0, scratch) == 1, "writable level");
                poll.Arm(peer.Fd, false, false, cookie);
                Require(poll.Wait(events, 0, scratch) == 0, "left writable interest armed");
            }
        }
        Console.WriteLine("Native poll cookies, one-shot rearm and readiness transitions passed");
    }

    sealed class SlowSession : ISession
    {
        public Reply Receive(ReadOnlySpan<byte> input)
        {
            Thread.Sleep(5);
            return new Reply(1, new byte[] { input[0] });
        }
    }

    static void TestSteals()
    {
        using var server = new Server(() => new SlowSession(), new Options { Workers = 2, Policy = Scheduling.Steal });
        var peers = new List<Peer>();
        try
        {
            // Every other peer is idle. One shard is processing a slow
            // callback when the rest of its queued requests become ready.
            for (int i = 0; i < 48; i++) peers.Add(new Peer(server.Port));
            Wait(() => server.Stats.Active == peers.Count);
            for (int i = 0; i < peers.Count; i += 2) peers[i].Send([(byte)i]);
            for (int i = 0; i < peers.Count; i += 2) peers[i].Expect([(byte)i]);
            Require(server.Stats.Steals > 0 && server.Stats.Faults == 0, "Expected the idle shard to steal");
            Console.WriteLine($"Skewed callback test passed with {server.Stats.Steals} steals");
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }
}
