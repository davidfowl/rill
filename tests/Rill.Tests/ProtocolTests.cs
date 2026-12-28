using Lab;
using Rill;

static class ProtocolTests
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void Wait(Func<bool> done) => Check(SpinWait.SpinUntil(done, 5000), "Protocol timed out");
    static void ExpectEof(Peer peer)
    {
        Span<byte> buffer = stackalloc byte[1];
        Check(Native.Read(peer.Fd, buffer) == 0, "Expected orderly closure");
    }

    sealed class Script : IProtocol, IDisposable
    {
        public long Id;
        public int Closed, Disposed, Writable, Fired;
        public void OnOpen(ref ConnectionContext c)
        {
            Id = c.Id;
            c.Write("hello"u8.ToArray());
            Check(!c.TryWrite("!"u8.ToArray()) && c.PendingBytes == 5, "Pending buffer overwritten");
            c.ScheduleAfter(TimeSpan.FromMinutes(1), 11);
            c.ScheduleAfter(TimeSpan.FromMilliseconds(5), 11);
            c.ScheduleAt(0, 22);
            Check(c.CancelTimer(22) && !c.CancelTimer(22), "Cancel failed");
        }
        public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
        {
            Check(c.Id == Id && !c.ReadsPaused, "Read during pause or wrong slot");
            int n = input.IndexOf((byte)'\n');
            if (n < 0) return;
            c.Consume(n + 1);
            if (input[0] == 'a')
            {
                c.PauseReads();
                c.Yield();
                c.ScheduleAfter(TimeSpan.FromMilliseconds(1), 33);
                return;
            }
            Check(input[0] == 'b' && Fired == 2, "Pipeline order");
            c.ScheduleAt(0, 44);
            c.Write("bye"u8.ToArray());
            c.Close();
        }
        public void OnTimer(ref ConnectionContext c, int timerId)
        {
            Check(c.Id == Id, "Stale timer");
            if (timerId == 11 && Fired == 0) c.Write("tick"u8.ToArray());
            else if (timerId == 33 && Fired == 1 && c.ReadsPaused)
            {
                c.ResumeReads();
                c.Write("resumed"u8.ToArray());
            }
            else throw new Exception("Unexpected timer");
            Fired++;
        }
        public void OnWritable(ref ConnectionContext c)
        {
            Check(c.CanWrite && c.PendingBytes == 0, "Early write completion");
            Writable++;
        }
        public void OnClose(ref ConnectionContext c)
        {
            Check(!c.CanWrite && !c.CancelTimer(44), "Live timer on close");
            Closed++;
        }
        public void Dispose()
        {
            Check(Closed == 1, "Dispose order");
            Disposed++;
        }
    }

    sealed class DueBurst : IProtocol
    {
        public int Fired;

        public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
        {
            c.Consume(input.Length);
            for (int id = 1; id <= 9; id++) c.ScheduleAt(0, id);
        }

        public void OnTimer(ref ConnectionContext c, int timerId)
        {
            Check(timerId == Fired + 1, "Timer order after a bounded turn");
            if (Interlocked.Increment(ref Fired) != 9) return;
            c.Write("ninth"u8.ToArray());
            c.Close();
        }
    }

    sealed class TimedEcho : IProtocol
    {
        int busy;
        byte value;
        public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
        {
            Check(Interlocked.Exchange(ref busy, 1) == 0, "Concurrent read");
            value = input[0];
            c.Consume(1);
            c.PauseReads();
            c.ScheduleAt(0, 1);
            // Let the home loop expire the timer while a thief still owns this slot.
            Thread.Sleep(3);
            Volatile.Write(ref busy, 0);
        }
        public void OnTimer(ref ConnectionContext c, int timerId)
        {
            Check(Volatile.Read(ref busy) == 0 && c.ReadsPaused, "Concurrent timer");
            c.Write(new byte[] { value });
            c.ResumeReads();
        }
    }

    sealed class Blocked : IProtocol
    {
        public int Fires, Writes;
        static readonly byte[] Body = new byte[8 * 1024 * 1024];
        public void OnOpen(ref ConnectionContext c)
        {
            c.Write(Body);
            c.ScheduleAfter(TimeSpan.FromMilliseconds(10), 0);
        }
        public void OnTimer(ref ConnectionContext c, int id)
        {
            Check(!c.CanWrite && c.PendingBytes > 0, "Lost backpressure");
            Interlocked.Increment(ref Fires);
        }
        public void OnWritable(ref ConnectionContext c)
        {
            Writes++;
            c.Write("last"u8.ToArray());
            c.Close();
        }
        public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => throw new Exception();
        public static void Verify(Peer peer)
        {
            peer.Expect(Body);
            peer.Expect("last"u8);
            ExpectEof(peer);
        }
    }

    sealed class Fault(int mode, ManualResetEventSlim armed) : IProtocol
    {
        public long Id;
        public int Closed;
        public void OnOpen(ref ConnectionContext c)
        {
            Id = c.Id;
            if (mode == 0) throw new Exception("Open");
            if (mode == 1) c.ScheduleAt(0, 0);
            if (mode == 2) c.Write(new byte[9]);
            if (mode == 3) c.Write(new byte[1]);
            if (mode == 5) c.Close();
            if (mode == 6)
            {
                c.ScheduleAfter(TimeSpan.FromMinutes(1), 0);
                armed.Set();
            }
        }
        public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => c.Consume(input.Length + 1);
        public void OnWritable(ref ConnectionContext c) => throw new Exception("Writable");
        public void OnTimer(ref ConnectionContext c, int id) => throw new Exception("Timer");
        public void OnClose(ref ConnectionContext c)
        {
            Closed++;
            if (mode == 5) throw new Exception("Close");
        }
    }

    static void TimerHeap()
    {
        var timers = new Timers();
        int head = 0;
        // Same deadline and cancellation after extraction but before callback dispatch.
        for (int i = 0; i < 40; i++) timers.Schedule(ref head, 42, 1, i);
        for (int i = 0; i < 40; i++)
            Check(timers.TakeDue(1, out var tag) == null && tag == 42, "Expiry missing");
        Check(timers.CancelBound(ref head, 1), "Unable to cancel queued timer");
        timers.Schedule(ref head, 42, 10, 2);
        timers.Schedule(ref head, 42, 20, -1);
        for (int i = 0; i < 40; i++)
            if (i != 1 && i != 2) Check(timers.TryClaim(ref head, out int n) && n == i, "Tie order");
        Check(!timers.TryClaim(ref head, out _) && timers.Next == 10, "Premature timer");
        timers.CancelAll(ref head);
        Check(head == 0 && timers.Next == long.MaxValue, "Leaked timer");
    }

    static void RandomDeadlines()
    {
        var heap = new Timers();
        var heads = new int[32];
        var model = new Dictionary<(int Connection, int Timer), (int Due, int Sequence)>();
        var random = new Random(12345);
        for (int order = 0; order < 20000; ++order)
        {
            int slot = random.Next(heads.Length), timer = random.Next(8);
            if (random.Next(4) == 0)
            {
                Check(heap.CancelBound(ref heads[slot], timer) == model.Remove((slot, timer)), "Cancellation mismatch");
            }
            else
            {
                int due = random.Next(100);
                model[(slot, timer)] = (due, order);
                heap.Schedule(ref heads[slot], slot + 1, due, timer);
            }
        }
        foreach (var pair in model.OrderBy(e => e.Value))
        {
            int slot = pair.Key.Connection;
            Check(heap.Next == pair.Value.Due, "Deadline mismatch after replacement");
            heap.TakeDue(heap.Next, out var tag);
            Check(tag == slot + 1 && heap.TryClaim(ref heads[slot], out int id) && id == pair.Key.Timer,
                "Timer delivered to wrong connection");
        }
        Check(heads.All(h => h == 0) && heap.Next == long.MaxValue, "Timer survived dispatch");
        Console.WriteLine("20,000 bound timer inserts, replacements and cancellations matched reference order");
    }

    public static void Run()
    {
        WheelTests.Run();
        TimerHeap();
        RandomDeadlines();
        foreach (var index in Enum.GetValues<TimerIndex>()) Exercise(index);
    }

    static void Exercise(TimerIndex index)
    {
        // With a persistent watch, the first eight callbacks leave the
        // socket armed and empty. No further input can rescue a lost wake.
        var burst = new DueBurst();
        using (var server = Server.StartProtocol(() => burst, new() { Workers = 1, ConnectionTimers = index }))
        using (var peer = new Peer(server.Port))
        {
            peer.Send([1]);
            Wait(() => Volatile.Read(ref burst.Fired) == 9);
            peer.Expect("ninth"u8);
            ExpectEof(peer);
            Check(server.Stats.Faults == 0 && server.Failure == null, "Lost timer wake");
        }

        foreach (var mode in Enum.GetValues<Scheduling>())
            foreach (var poll in mode == Scheduling.Balanced && OperatingSystem.IsLinux()
                ? Enum.GetValues<EpollMode>() : new[] { EpollMode.OneShot })
            {
                var options = new Options { ConnectionTimers = index, Workers = 2, Policy = mode, BalancedPoll = poll, MaxConnections = 1 };
                var sessions = new List<Script>();
                using var server = Server.StartProtocol(() =>
                {
                    var session = new Script();
                    sessions.Add(session);
                    return session;
                }, options);
                for (int i = 0; i < 4; i++)
                {
                    using var peer = new Peer(server.Port);
                    peer.Expect("hellotick"u8);
                    peer.Send("a"u8);
                    Wait(() => server.Stats.ReadBytes == 4 * i + 1);
                    peer.Send("\nb\n"u8);
                    peer.Expect("resumedbye"u8);
                    ExpectEof(peer);
                    Wait(() => server.Stats.Active == 0 && Volatile.Read(ref sessions[i].Disposed) == 1);
                }
                Check(sessions.Select(x => x.Id).Distinct().Count() == 4, "Reused lifetime ID");
                Check(sessions.All(x => x.Fired == 2 && x.Closed == 1 && x.Writable == 3), "Lifecycle");
                Check(server.Failure == null && server.Stats.Faults == 0, "Script failure");
                Console.WriteLine($"Protocol {index} {mode}/{poll} passed open, writable, timers, pause, yield, FIN and reuse");
            }

        using (var server = Server.StartProtocol(() => new TimedEcho(), new() { ConnectionTimers = index, Workers = 2, Policy = Scheduling.Steal }))
        {
            var peers = new List<Peer>();
            try
            {
                for (int i = 0; i < 48; i++) peers.Add(new Peer(server.Port));
                Wait(() => server.Stats.Active == peers.Count);
                for (int i = 0; i < peers.Count; i += 2) peers[i].Send([(byte)i]);
                for (int i = 0; i < peers.Count; i += 2) peers[i].Expect([(byte)i]);
                Check(server.Stats.Steals > 0 && server.Stats.Faults == 0, "Stolen timer serialization");
            }
            finally { foreach (var peer in peers) peer.Dispose(); }
        }
        foreach (var mode in new[] { Scheduling.Balanced, Scheduling.Steal })
        {
            var blocked = new Blocked();
            using var server = Server.StartProtocol(() => blocked, new()
            {
                Workers = 2,
                Policy = mode,
                ConnectionTimers = index,
                MaxResponseBytes = 8 * 1024 * 1024
            });
            using var peer = new Peer(server.Port);
            Wait(() => Volatile.Read(ref blocked.Fires) == 1 && server.Stats.WouldBlock > 0);
            Blocked.Verify(peer);
            Check(blocked.Writes == 1 && server.Stats.Faults == 0, "Duplicate write");
        }

        int next = 0;
        var faults = new List<Fault>();
        using var armed = new ManualResetEventSlim();
        using var isolated = Server.StartProtocol(() =>
        {
            var f = new Fault(next++, armed);
            faults.Add(f);
            return f;
        }, new() { ConnectionTimers = index, MaxResponseBytes = 8, Workers = 1, CaptureFaults = true });
        for (int i = 0; i < 6; i++)
        {
            using var p = new Peer(isolated.Port);
            if (i == 3) p.Expect([0]);
            if (i == 4) p.Send([0]);
            ExpectEof(p);
            Wait(() => isolated.Stats.Faults == i + 1 && isolated.Stats.Active == 0);
            var sample = isolated.TakeFault();
            Check(sample != null && sample.ConnectionId == faults[i].Id &&
                sample.Source == (i == 5 ? FaultSource.Close : FaultSource.Turn), "Wrong fault source or generation");
            Check(i == 0 || faults[i].Id != faults[i - 1].Id, "Reused connection ID");
        }
        using var last = new Peer(isolated.Port);
        // EOF can reach the previous client before its slot is retired.
        // Wait for this connection's OnOpen to install its shutdown timer.
        Check(armed.Wait(5000) && isolated.Stats.Active == 1, "Shutdown timer was not installed");
        isolated.Dispose();
        ExpectEof(last);
        Check(isolated.Failure == null && faults.Count == 7 && faults.All(f => f.Closed == 1), "Shutdown");
        Console.WriteLine("Bound timer cancellation, theft, partial writes, callback failures and shutdown passed");
    }
}
