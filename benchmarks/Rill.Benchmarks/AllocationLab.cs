using System.Runtime;
using Lab;
using Rill;

// Measure only the dedicated server workers. The control thread owns the
// clients, submits the two probes and verifies every byte of every response.
static class AllocationLab
{
    internal const string Header = "run,work,workers,clients,rounds,operations,read_B,written_B,worker0_B,worker1_B,control0_B,control1_B";

    internal static void Run(int run)
    {
        if (run < 1 || !GCSettings.IsServerGC || !ProtocolDriver.Timed)
            throw new ArgumentException("Expected DOTNET_gcServer=1 RILL_API=inline-timed and a positive run number");
        Measure<HttpProtocol, HttpState>("http", run, 128);
        Measure<CacheProtocol, CacheState>("redis", run, 4096);
        Measure<WebSocketProtocol, RealtimeState>("ws", run, 8192);
    }

    static void Measure<TProtocol, TState>(string work, int run, int rounds)
        where TProtocol : struct, IProtocol<TState> where TState : struct
    {
        const int count = 8;
        using var server = new Server<TProtocol, TState>(new() { Workers = 2, MaxConnections = count });
        var peers = new List<Peer>(count);
        var requests = new (byte[] Request, byte[] Reply)[count];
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
                            if (!buffer.AsSpan().SequenceEqual(requests[i].Reply))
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
                long bytes = -1;
                server.ScheduleAt(0, () =>
                {
                    if (control) GC.KeepAlive(new byte[4096]);
                    Volatile.Write(ref bytes, GC.GetAllocatedBytesForCurrentThread());
                }, index);
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref bytes) >= 0, TimeSpan.FromSeconds(10)))
                    throw new TimeoutException("Allocation snapshot");
                return bytes;
            }
            Drive(rounds / 4);
            long control0 = Snapshot(0), control1 = Snapshot(1);
            control0 = Snapshot(0, true) - control0;
            control1 = Snapshot(1, true) - control1;
            if (control0 < 4096 || control1 < 4096) throw new IOException("Allocation control failed");
            var before = server.Stats;
            long w0 = Snapshot(0), w1 = Snapshot(1);
            Drive(rounds);
            w0 = Snapshot(0) - w0;
            w1 = Snapshot(1) - w1;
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
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }
}
