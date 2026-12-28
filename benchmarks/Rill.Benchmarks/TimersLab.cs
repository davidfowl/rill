using Rill;
using static System.Diagnostics.Stopwatch;
using Lab;

static class TimersLab
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    public static void Bench()
    {
        // Exercise the same indexed heap used by the event loops. Preallocate all
        // handles and reuse a delegate to exclude application closure allocation.
        var heap = new Timers();
        Action callback = static () => { };
        var ids = new TimerToken[65536];
        for (int pass = 0; pass < 6; pass++)
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long t0 = GetTimestamp();
            for (int i = 0; i < ids.Length; i++) ids[i] = heap.Add((i * 7919) & 65535, callback, null);
            long t1 = GetTimestamp();
            for (int i = 0; i < ids.Length; i += 2) Require(ids[i].Cancel(), "cancellation");
            long t2 = GetTimestamp();
            int expired = 0;
            while (heap.TakeDue(long.MaxValue) is { } fire) { fire(); expired++; }
            long t3 = GetTimestamp();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            Require(expired == ids.Length / 2, "wrong expiration count");
            if (pass == 0) continue;
            double unit = 1e9 / Frequency / ids.Length;
            Console.WriteLine($"heap pass={pass} add_ns={(t1 - t0) * unit:F2} cancel_ns={(t2 - t1) * unit * 2:F2} expire_ns={(t3 - t2) * unit * 2:F2} thread_alloc_B={allocated}");
        }
        heap.Stop();
        if (OperatingSystem.IsLinux()) Run(false, false);
        Run(false, true);
        Run(true, true);
    }

    static void Run(bool loaded, bool precise)
    {
        using var server = new Server(() => new CacheSession(), new() { Workers = 1, PreciseTimers = precise });
        using var signal = new ManualResetEventSlim();
        const int total = 1000;
        var late = new long[total];
        long period = Frequency / 500;
        long due = GetTimestamp() + period;
        int count = 0;
        void Tick()
        {
            late[count++] = GetTimestamp() - due;
            if (count == total) signal.Set();
            else server.ScheduleAt(due += period, Tick);
        }
        var peers = new List<Peer>();
        long pipelines = 0;
        var (req, answer) = Load.Request("redis", 5);
        try
        {
            if (loaded)
                for (int i = 0; i < 8; i++) peers.Add(new Peer(server.Port));
            var end = GetTimestamp() + 10 * Frequency;
            due = GetTimestamp() + period;
            server.ScheduleAt(due, Tick);
            if (!loaded) Require(signal.Wait(10000), "timer timeout");
            while (!signal.IsSet && GetTimestamp() < end)
            {
                foreach (var peer in peers) peer.Send(req);
                foreach (var peer in peers) { peer.Expect(answer.Span); pipelines++; }
            }
            Require(signal.IsSet && late.Min() >= 0 && server.Stats.Faults == 0, "failed timer run");
            Array.Sort(late);
            double us = 1e6 / Frequency;
            Console.WriteLine($"loop precise={precise} loaded={loaded} updates={pipelines * Cache.Batch} timers={total} late_p50_us={late[499] * us:F1} late_p99_us={late[989] * us:F1} late_max_us={late[^1] * us:F1}");
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }
}
