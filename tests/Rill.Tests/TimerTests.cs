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

    public static void Test()
    {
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

        foreach (var index in Enum.GetValues<TimerIndex>()) WorkerTests(index);
    }

    static void WorkerTests(TimerIndex index)
    {
        using var signal = new ManualResetEventSlim();
        using var server = new Server(() => new CacheSession(), new() { Workers = 2, ConnectionTimers = index });
        var old = server.ScheduleAt(GetTimestamp() + 60 * Frequency, () => throw new Exception("cancelled"), 1);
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
        peer.Expect(answer);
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
