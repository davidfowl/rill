using System.Runtime;
using Lab;
using Rill;

// Measure only the dedicated server workers. The control thread owns the
// clients, submits the two probes and verifies every byte of every response.
static class AllocationLab
{
    internal const string Header = "run,work,workers,clients,rounds,operations,read_B,written_B,worker0_B,worker1_B,control0_B,control1_B";

    internal static void Run(int run, bool workloadCounts = false)
    {
        if (run < 1 || !GCSettings.IsServerGC || !ProtocolDriver.Timed)
            throw new ArgumentException("Expected DOTNET_gcServer=1 RILL_API=inline-timed and a positive run number");
        Measure<HttpProtocol, HttpState>("http", run, 128);
        Measure<CacheProtocol, CacheState>("redis", run, 4096, count: workloadCounts ? 24 : 8);
        if (workloadCounts)
        {
            var options = new Options { Workers = 2, MaxConnections = 4096, CaptureFaults = true,
                ConnectionTimers = TimerIndex.HierarchicalWheel, FinishReadyBatch = true };
            Measure("ws", run, 128, new Server<WebSocketProtocol, RealtimeState>(options), options.MaxConnections);
        }
        else Measure<WebSocketProtocol, RealtimeState>("ws", run, 8192);
    }

    internal static void RunMatched(int run, bool workloadCounts = false)
    {
        if (run < 1 || !GCSettings.IsServerGC || Environment.GetEnvironmentVariable("RILL_IDLE_MS") != "3000")
            throw new ArgumentException("Expected Server GC, a 3000 ms idle deadline and a positive run number");
        var options = new Options
        {
            Workers = 2,
            MaxConnections = 8,
            ConnectionTimers = TimerIndex.HierarchicalWheel,
            FinishReadyBatch = true
        };
        // MatchedProtocol selects one fixture at a time. Dispose each
        // server and join its workers before switching workloads.
        Measure("http", run, 128, MatchedProtocol.Start("http", options));
        int redis = workloadCounts ? 24 : 8;
        int sockets = workloadCounts ? 4096 : 8;
        Measure("redis", run, 4096, MatchedProtocol.Start("redis", options with { MaxConnections = redis }), redis);
        // Keep every socket active for the allocation interval. Expiry and
        // teardown are measured separately in the transport comparison.
        Measure("ws", run, workloadCounts ? 128 : 8192,
            MatchedProtocol.Start("ws", options with { MaxConnections = sockets }), sockets);
    }

    static void Measure<TProtocol, TState>(string work, int run, int rounds,
        Server<TProtocol, TState>? instance = null, int count = 8)
        where TProtocol : struct, IProtocol<TState> where TState : struct
    {
        // Mirror the sample consoles. Matched transports supply their own
        // instance with fault capture disabled, as in the throughput runs.
        using var server = instance ?? new Server<TProtocol, TState>(new()
            { Workers = 2, MaxConnections = count, CaptureFaults = true });
        var peers = new List<Peer>(count);
        var requests = new (byte[] Request, ReadOnlyMemory<byte> Reply)[count];
        bool ws = work == "ws";
        try
        {
            for (int i = 0; i < count; i++)
            {
                var peer = new Peer(server.Port);
                peers.Add(peer);
                if (ws) peer.Upgrade();
                else requests[i] = Load.Request(work, i);
            }
            var buffer = new byte[ws ? 0 : requests[0].Reply.Length];
            void Drive(int iterations)
            {
                for (int n = 0; n < iterations; n++)
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (ws) peers[i].Update(i - 4);
                        else peers[i].Send(requests[i].Request);
                    }
                    for (int i = 0; i < count; i++)
                    {
                        if (ws) peers[i].Verify();
                        else
                        {
                            peers[i].Read(buffer);
                            if (!buffer.AsSpan().SequenceEqual(requests[i].Reply.Span))
                                throw new IOException("Incorrect reply");
                        }
                    }
                }
            }

            // Workers never execute the client. Read the allocation
            // counter before signalling and check its sensitivity in a
            // separate interval with an intentional allocation per worker.
            long Snapshot(int index, bool control = false)
            {
#if RILL_WORKER_SNAPSHOTS
                return server.SampleWorker(index, control);
#else
                long bytes = -1;
                server.ScheduleAt(0, () =>
                {
                    if (control) GC.KeepAlive(new byte[4096]);
                    Volatile.Write(ref bytes, GC.GetAllocatedBytesForCurrentThread());
                }, index);
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref bytes) >= 0, TimeSpan.FromSeconds(10)))
                    throw new TimeoutException("Allocation snapshot");
                return bytes;
#endif
            }
            (long Worker0, long Worker1, int Gen0, int Gen1, int Gen2) Interval(int iterations)
            {
                int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
                long start0 = Snapshot(0), start1 = Snapshot(1);
                Drive(iterations);
                long worker0 = Snapshot(0) - start0, worker1 = Snapshot(1) - start1;
                return (worker0, worker1, GC.CollectionCount(0) - g0, GC.CollectionCount(1) - g1,
                    GC.CollectionCount(2) - g2);
            }

            Drive(rounds / 4);
            long control0 = Snapshot(0), control1 = Snapshot(1);
            control0 = Snapshot(0, true) - control0;
            control1 = Snapshot(1, true) - control1;
            if (control0 < 4096 || control1 < 4096) throw new IOException("Allocation control failed");
            var before = server.Stats;
            var sample = Interval(rounds);
            long w0 = sample.Worker0, w1 = sample.Worker1;
            var after = server.Stats;
            long read = after.ReadBytes - before.ReadBytes, written = after.WrittenBytes - before.WrittenBytes;
            long exchanges = count * rounds;
            if (server.Failure is { } failure) throw failure;
            if (after.Active != count || after.Faults != 0 || w0 < 0 || w1 < 0 ||
                read != exchanges * (ws ? 22 : requests[0].Request.Length) ||
                written != exchanges * (ws ? 18 : buffer.Length))
                throw new IOException("Incomplete allocation trial");
            long ops = exchanges * (work == "redis" ? Cache.Batch : 1);
            Console.WriteLine(string.Join(",", run, work, 2, count, rounds, ops, read, written, w0, w1, control0, control1));

            // Preserve the original row even if the anomaly disappears. The
            // extra intervals use these same sockets and never replace it.
            if (w0 != 0 || w1 != 0 || Environment.GetEnvironmentVariable("RILL_ALLOCATION_PROBES") == "1")
            {
                Console.Error.WriteLine($"Allocation diagnostics for {work} on {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
                Console.Error.WriteLine("interval,rounds,worker0_B,worker1_B,gen0,gen1,gen2");
                Console.Error.WriteLine($"original,{rounds},{w0},{w1},{sample.Gen0},{sample.Gen1},{sample.Gen2}");
                for (int i = 0; i <= 8; i++)
                {
                    int size = i == 0 ? 0 : rounds / 8;
                    var probe = Interval(size);
                    Console.Error.WriteLine($"{i},{size},{probe.Worker0},{probe.Worker1},{probe.Gen0},{probe.Gen1},{probe.Gen2}");
                }
                if (server.Failure is { } error) throw error;
                if (server.Stats.Active != count || server.Stats.Faults != 0)
                    throw new IOException("Incomplete allocation follow-up");
            }
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }
}
