using Lab;
using Rill;
using static System.Diagnostics.Stopwatch;

// Persistent WebSockets. Two independent senders issue batches of 64,
// then verify every response. One peer per 1,024 goes silent after warmup.
static class RefreshLab
{
    internal static void Run(string engine, int clients, int seconds, int warm, int run)
    {
        const int senders = 2, batch = 64, idleMs = 3000;
        if (clients is < 1024 or > 1048576 || clients % 1024 != 0 || seconds < 4 || warm < 1)
            throw new ArgumentOutOfRangeException();
        bool managed = engine is "heap" or "wheel";
        if (!managed && engine is not ("cpp" or "tokio")) throw new ArgumentException(nameof(engine));
        using var server = new RuntimePeer(engine, "ws", 2, idleMs, clients);
        var peers = new List<Peer>(clients);
        var threads = new List<Thread>();
        using var ready = new CountdownEvent(senders);
        using var go = new ManualResetEventSlim();
        var histogram = new Histogram();
        var counts = new int[clients];
        long deadline = 0;
        Exception? failure = null;
        try
        {
            for (int i = 0; i < clients; i++)
            {
                var p = new Peer(server.Port);
                peers.Add(p);
                p.Upgrade();
                p.Update(i);
                p.Verify();
            }
            long until = GetTimestamp() + warm * Frequency;
            for (int i = 0; i < senders; i++)
            {
                int start = i * clients / senders;
                var thread = new Thread(() =>
                {
                    bool signalled = false;
                    try
                    {
                        var h = new Histogram();
                        long[] timestamps = new long[batch];
                        int offset = start;
                        void Round(bool timed)
                        {
                            for (int j = 0; j < batch; j++)
                            {
                                int id = offset + j;
                                if (timed && id % 1024 == 0) continue;
                                timestamps[j] = GetTimestamp();
                                peers[id].Update(id % 17 - 8);
                            }
                            for (int j = 0; j < batch; j++)
                            {
                                int id = offset + j;
                                if (timed && id % 1024 == 0) continue;
                                peers[id].Verify();
                                if (timed) { h.Add(GetTimestamp() - timestamps[j]); counts[id]++; }
                            }
                            offset += batch;
                            if (offset == start + clients / senders) offset = start;
                        }
                        do Round(false); while (GetTimestamp() < until);
                        ready.Signal();
                        signalled = true;
                        go.Wait();
                        while (GetTimestamp() < deadline) Round(true);
                        lock (histogram) histogram.Merge(h);
                    }
                    catch (Exception ex) { Interlocked.CompareExchange(ref failure, ex, null); }
                    finally { if (!signalled) ready.Signal(); }
                });
                thread.Start();
                threads.Add(thread);
            }
            ready.Wait();
            if (failure != null) throw failure;
            var silent = new long[clients / 1024];
            for (int i = 0; i < silent.Length; i++)
            {
                silent[i] = GetTimestamp();
                peers[i * 1024].Update(0);
                peers[i * 1024].Verify();
            }
            if (managed) server.ManagedSample(); // prime control channel
            var first = managed ? server.ManagedSample() : null;
            var before = server.Sample();
            long startTime = GetTimestamp();
            deadline = startTime + seconds * Frequency;
            go.Set();
            Console.Error.WriteLine($"MEASURE {server.Pid} {engine} {clients} {seconds}");
            Span<byte> one = stackalloc byte[1];
            for (int i = 0; i < silent.Length; i++)
            {
                if (Native.Read(peers[i * 1024].Fd, one) != 0 || GetElapsedTime(silent[i]).TotalMilliseconds < idleMs)
                    throw new IOException("Expected idle EOF after deadline");
            }
            foreach (var thread in threads) thread.Join();
            double elapsed = GetElapsedTime(startTime).TotalSeconds;
            var after = server.Sample();
            var last = managed ? server.ManagedSample() : null;
            if (failure != null) throw failure;
            long ops = histogram.Count;
            if (first != null && last != null &&
                (first.Stats.Active != clients || last.Stats.Active != clients - silent.Length ||
                 last.Stats.Faults != 0 || last.Stats.Rejected != 0 ||
                 last.Stats.ReadBytes - first.Stats.ReadBytes != ops * 22 ||
                 last.Stats.WrittenBytes - first.Stats.WrittenBytes != ops * 18))
                throw new IOException($"Unexpected server counters {first.Stats} -> {last.Stats}");
            int least = int.MaxValue;
            for (int i = 0; i < clients; i++)
            {
                if (i % 1024 == 0) continue;
                least = Math.Min(least, counts[i]);
                peers[i].Update(1);
                peers[i].Verify();
                peers[i].Goodbye();
            }
            double cpu = (after.Cpu - before.Cpu) / 1e7;
            if (least == 0 || ops != counts.Sum(v => (long)v) || cpu <= 0) throw new IOException("Incomplete workload");
            Console.WriteLine(string.Join(",", engine, run, clients, elapsed, ops, silent.Length, ops / elapsed,
                cpu, cpu * 1e6 / ops, histogram.P(500), histogram.P(990), histogram.P(999), histogram.Max,
                histogram.Missed, least, counts.Max(), before.Rss / 1048576d, after.Rss / 1048576d,
                last?.Alloc - first?.Alloc, last?.Gen0 - first?.Gen0));
        }
        finally
        {
            go.Set();
            foreach (var thread in threads) thread.Join();
            foreach (var p in peers) p.Dispose();
        }
    }
}
