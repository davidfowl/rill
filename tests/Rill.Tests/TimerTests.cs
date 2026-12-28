using Rill;
using System.Runtime.CompilerServices;
using static System.Diagnostics.Stopwatch;
using Lab;

// These tests intentionally exercise the scheduler directly, without any timer thread.
static class TimerTests
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void CheckDelayConversion()
    {
        const long ticksPerSecond = TimeSpan.TicksPerSecond;
        foreach (long frequency in new[] { Frequency, ticksPerSecond, 1_000_000_000L, 3_579_545L, 24_000_000L })
        {
            foreach (long ticks in new[] { 0L, 1, 2, 7, ticksPerSecond - 1, ticksPerSecond, ticksPerSecond + 1,
                30_000_000, long.MaxValue / 100, long.MaxValue / 100 + 1, long.MaxValue })
            {
                Int128 product = (Int128)ticks * frequency;
                bool fits = product <= (Int128)long.MaxValue * ticksPerSecond;
                try
                {
                    long delta = ConnectionContext.DelayTicks(TimeSpan.FromTicks(ticks), frequency);
                    Int128 excess = (Int128)delta * ticksPerSecond - product;
                    Require(fits && excess >= 0 && excess < ticksPerSecond, "Deadline rounded incorrectly");
                }
                catch (OverflowException) when (!fits) { }
            }
        }
        try
        {
            ConnectionContext.DelayTicks(TimeSpan.FromTicks(-1), Frequency);
            throw new Exception("Negative delay accepted");
        }
        catch (ArgumentOutOfRangeException e) when (e.ParamName == "delay") { }
    }

    public static void Test()
    {
        CheckDelayConversion();
        var heap = new Timers();
        var rng = new Random(42);
        var expected = new List<(int Due, int Id)>();
        var actual = new List<int>();
        TimerToken[] handles = new TimerToken[20000];
        var removed = new HashSet<int>();
        for (int i = 0; i < handles.Length; i++)
        {
            int id = i, due = rng.Next(250);
            handles[i] = heap.Add(due, () => actual.Add(id), null);
            expected.Add((due, id));
            if (i % 2 == 0)
            {
                int index = rng.Next(i + 1);
                Require(handles[index].Cancel() == removed.Add(index), "cancel mismatch");
            }
        }
        for (int due = 0; due < 250; due++)
        {
            while (heap.TakeDue(due) is { } callback) callback();
            Require(heap.Next > due, "missed expiration");
        }
        Require(actual.SequenceEqual(expected.Order().Where(x => !removed.Contains(x.Id)).Select(x => x.Id)),
            "wrong deadline or tie order");
        Require(handles.All(h => !h.Cancel()), "stale token");
        var first = heap.Add(123, static () => { }, null);
        Require(first.Cancel(), "first cancel");
        var replacement = heap.Add(456, static () => { }, null);
        Require(!first.Cancel() && replacement.Cancel(), "token cancelled reused slot");
        Require(!default(TimerToken).Cancel(), "default token");
        heap.Stop();

        foreach (var index in Enum.GetValues<TimerIndex>())
        {
            WakeFailure(index);
            DispatchBoundary(index, ownerOnly: false);
            DispatchBoundary(index, ownerOnly: true);
            WorkerTests(index);
        }
    }

    sealed class FailingWake : Poller
    {
        internal int Attempts;

        internal override void Wake()
        {
            Attempts++;
            throw new IOException("Simulated wake failure");
        }

        internal override void Arm(nint fd, bool write, bool first, long key) => throw new NotSupportedException();
        internal override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch) => throw new NotSupportedException();
        public override void Dispose() { }
    }

    static void WakeFailure(TimerIndex index)
    {
        // An earlier callback is published under the timer gate before
        // Wake. A failed wake must undo that insertion and release the gate.
        using var poll = new FailingWake();
        var timers = new Timers(index, ownerOnly: true);
        Action original = static () => { };
        var old = timers.Add(5, original, null);
        var later = timers.Add(9, static () => { }, poll);
        Require(poll.Attempts == 0, "A later deadline woke the poller");
        try
        {
            timers.Add(1, static () => throw new Exception("Rolled back callback ran"), poll);
            throw new Exception("Wake failure was swallowed");
        }
        catch (IOException) { }
        Require(poll.Attempts == 1 && timers.Next == 5 && timers.TakeDue(1) == null, "Wake rollback lost the next deadline");
        var replacement = timers.Add(3, static () => { }, null);
        Require(replacement.Cancel() && timers.TakeDue(5) == original && !old.Cancel(), "Wake rollback corrupted reuse");
        Require(later.Cancel() && timers.Next == long.MaxValue, "Wake rollback lost a later timer");
        timers.Stop();
    }

    static void DispatchBoundary(TimerIndex index, bool ownerOnly)
    {
        // Drive dispatch one step at a time without relying on thread timing.
        var timers = new Timers(index, ownerOnly: ownerOnly);
        bool ran = false;
        var token = timers.Add(0, () => ran = true, null);
        var copy = token;
        var claimed = timers.TakeDue(0) ?? throw new Exception("Missing worker callback");
        Require(!copy.Cancel() && !ran, "Worker cancellation won after claim");
        claimed();
        Require(ran && !token.Cancel(), "Claimed worker timer did not run");

        int head = 0;
        timers.Schedule(ref head, 42, 0, 7);
        timers.TakeDue(0, out long tag);
        Require(tag == 42 && timers.CancelBound(ref head, 7), "Cannot cancel ready deadline");
        Require(!timers.TryClaim(ref head, out _), "Cancelled deadline still ready");
        timers.Schedule(ref head, 42, 0, 7);
        timers.TakeDue(0, out tag);
        Require(tag == 42 && timers.TryClaim(ref head, out int id) && id == 7, "Missing bound timer");
        Require(!timers.CancelBound(ref head, 7), "Bound cancellation won after claim");
        timers.Schedule(ref head, 42, Frequency, 7);
        timers.Schedule(ref head, 42, Frequency * 2, 7);
        Require(timers.CancelBound(ref head, 7) && head == 0 && timers.Next == long.MaxValue,
            "Cancellation by ID must remove the replacement");
        timers.Stop();
    }

    static void WorkerTests(TimerIndex index)
    {
        using var signal = new ManualResetEventSlim();
        using var server = new Server(() => new CacheSession(), new() { Workers = 2, ConnectionTimers = index, CaptureFaults = true });
        long due = GetTimestamp() + 60 * Frequency;
        var old = server.ScheduleAt(due, () => throw new Exception("cancelled"), 1);
        Require(server.WorkerCount == 2 && server.GetWorkerStatistics(0) is
            { OutstandingIo: null, Runnable: 0, NextTimerTimestamp: long.MaxValue } &&
            server.GetWorkerStatistics(1).NextTimerTimestamp == due, "Per-worker timer visibility");
        _ = server.Stats;
        _ = server.TakeFault();
        long before = GC.GetAllocatedBytesForCurrentThread();
        long reads = 0;
        for (int i = 0; i < 1024; i++)
        {
            Require(server.TakeFault() == null, "Unexpected timer failure");
            reads += server.Stats.ReadBytes + server.GetWorkerStatistics(i & 1).ReadBytes;
        }
        Require(GC.GetAllocatedBytesForCurrentThread() == before && reads == 0, "Worker monitoring allocated");
        Require(server.GetWorkerStatistics(1).NextTimerTimestamp == due, "Monitoring disturbed an idle deadline");
        Thread.Sleep(10); // let worker enter the poll wait
        long target = GetTimestamp() + Frequency / 200;
        long fired = 0;
        string? worker = null;
        var live = server.ScheduleAt(target, () =>
        {
            fired = GetTimestamp();
            worker = Thread.CurrentThread.Name;
            server.ScheduleAt(GetTimestamp(), signal.Set, 1);
        }, 1);
        Require(signal.Wait(3000) && fired >= target && worker == "Rill 1", "wake or affinity");
        Require(!live.Cancel() && old.Cancel(), "expiry vs cancellation");
        signal.Reset();
        server.ScheduleAt(0, static () => throw new Exception("intentional"));
        server.ScheduleAt(0, signal.Set);
        Require(signal.Wait(3000) && server.Stats.Faults == 1, "callback failure isolation");
        int consumers = 0;
        Parallel.For(0, 8, _ =>
        {
            if (server.TakeFault() is not { } fault) return;
            Require(fault is { Source: FaultSource.StandaloneTimer, ConnectionId: null,
                Exception.Message: "intentional" }, "Misattributed timer fault");
            Interlocked.Increment(ref consumers);
        });
        Require(consumers == 1 && server.Failure == null, "Timer fault must be consumed once");

        // Keep a deadline due at all times and check a connection can still run.
        int stop = 0;
        void Flood()
        {
            if (Volatile.Read(ref stop) == 0) server.ScheduleAt(0, Flood);
            else signal.Set();
        }
        signal.Reset();
        server.ScheduleAt(0, Flood);
        using var peer = new Peer(server.Port);
        var (req, answer) = Load.Request("redis", 12);
        peer.Send(req);
        peer.Expect(answer.Span);
        Volatile.Write(ref stop, 1);
        Require(signal.Wait(3000), "repeated timer");
        RaceCancellation(server);
        var pending = server.ScheduleAt(GetTimestamp() + 60 * Frequency, static () => { });
        server.Dispose();
        Require(!pending.Cancel(), "pending timer survived shutdown");
        try { server.ScheduleAt(0, static () => { }); throw new Exception("accepted after shutdown"); }
        catch (ObjectDisposedException) { }
        Console.WriteLine($"Timer order, cancellation, reuse, wakeup, fairness, shutdown passed. Connection slot {Server<SessionAdapter, SessionAdapter>.SlotBytes} B, token {Unsafe.SizeOf<TimerToken>()} B.");
    }

    static void RaceCancellation(Server server)
    {
        // Four external producers race cancellation against immediate dispatch.
        // A later barrier on each worker ensures that any winning callback has returned.
        const int batch = 2000;
        var results = new int[4 * batch];
        var producers = Enumerable.Range(0, 4).Select(n => new Thread(() =>
        {
            for (int i = 0; i < batch; ++i)
            {
                int id = n * batch + i;
                var timer = server.ScheduleAt(0, () => Interlocked.Increment(ref results[id]), i % 2);
                if (timer.Cancel()) Interlocked.Increment(ref results[id]);
            }
        })).ToArray();
        foreach (var thread in producers) thread.Start();
        foreach (var thread in producers) thread.Join();
        using var barrier = new CountdownEvent(2);
        server.ScheduleAt(0, () => barrier.Signal(), 0);
        server.ScheduleAt(0, () => barrier.Signal(), 1);
        Require(barrier.Wait(5000) && results.All(value => value == 1), "dispatch/cancel race");
        Console.WriteLine($"Concurrent timers passed. Exactly one outcome for each of {results.Length} registrations.");
    }

}
