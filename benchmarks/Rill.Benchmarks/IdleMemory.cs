using Lab;

// Separate process and forced collections only in this diagnostic. No collections
// are requested by the normal workload comparison or the long-running trial.
static class IdleMemory
{
    public static void Run(bool reuse = false)
    {
        Console.WriteLine("run,connections,heap_bytes,heap_growth,rss_bytes,rss_growth,closed");
        using var shared = reuse ? new Remote("ws", "Balanced", "2") : null;
        Snapshot? baseline = null;
        for (int run = 1; run <= 3; run++)
        {
            using var fresh = reuse ? null : new Remote("ws", "Balanced", "2");
            var server = shared ?? fresh!;
            var peers = new List<Peer>();
            try
            {
                using (var warm = new Peer(server.Port))
                {
                    warm.Upgrade();
                    warm.Update(0);
                    warm.Verify();
                    warm.Goodbye();
                }
                WaitForClose(server);
                server.Sample(true);
                if (baseline == null || !reuse) baseline = server.Sample(true);
                foreach (int target in new[] { 0, 128, 512, 1024, 2048, 4096 })
                {
                    while (peers.Count < target)
                    {
                        var p = new Peer(server.Port);
                        peers.Add(p);
                        p.Upgrade();
                        p.Update(peers.Count);
                        p.Verify();
                    }
                    Write(run, target, baseline, server.Sample(true), false);
                }
                foreach (var p in peers)
                {
                    p.Update(-5);
                    p.Verify();
                    p.Goodbye();
                }
                WaitForClose(server);
                Write(run, 0, baseline, server.Sample(true), true);
            }
            finally { foreach (var p in peers) p.Dispose(); }
        }
    }

    static void WaitForClose(Remote remote)
    {
        for (int i = 0; i < 200; i++)
        {
            if (remote.Sample().Stats.Active == 0) return;
            Thread.Sleep(10);
        }
        throw new TimeoutException("Live sessions remain after close");
    }

    static void Write(int run, int target, Snapshot baseline, Snapshot current, bool closed)
    {
        if (current.Stats.Active != target || current.Stats.Faults != 0 || current.Stats.Rejected != 0)
            throw new IOException("Unexpected server state");
        Console.WriteLine(string.Join(",", run, target, current.Heap, current.Heap - baseline.Heap,
            current.Rss, current.Rss - baseline.Rss, closed ? 1 : 0));
    }
}
