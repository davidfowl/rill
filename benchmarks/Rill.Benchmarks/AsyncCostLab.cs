using System.Runtime.CompilerServices;
using Lab;
using Rill;
using Rill.Async;
using static System.Diagnostics.Stopwatch;

// What does an async handler cost over callbacks, and which layer adds it?
//   callbacks          time and allocation per exchange with no kernel or client
//   threads <work>     server CPU and context switches by thread, from /proc
//   idle <work> <n>    heap per connection, then wait so a tool can attach
static class AsyncCostLab
{
    internal static void Run(string[] args)
    {
        switch (args)
        {
            case ["callbacks"]: Callbacks(); break;
            case ["threads", var work]: Threads(work); break;
            case ["idle", var work, var count]: Idle(work, int.Parse(count)); break;
            default: throw new ArgumentException("async-cost callbacks | threads <work> | idle <work> <connections>");
        }
    }

    static void Callbacks()
    {
        const int Rounds = 2_000_000, Trials = 9;
        var cases = new (string Name, Func<int, (double Ns, long Bytes)> Run)[]
        {
            ("callback", Make<PingProtocol, PingState>(() => default)),
            ("floor-task", Make<FloorProtocol<TaskSignal>, FloorState<TaskSignal>>(() => default)),
            ("floor", Make<FloorProtocol<CoreSignal>, FloorState<CoreSignal>>(() => default)),
            ("floor-source", Make<FloorProtocol<TurnSignal>, FloorState<TurnSignal>>(() => default)),
            ("layer", Make<AsyncProtocol, AsyncState>(() => AsyncState.Create(AsyncHandlers.Ping, 4096))),
            ("layer-token", Make<AsyncProtocol, AsyncState>(() => AsyncState.Create(c => AsyncHandlers.Ping(c, new(), false), 4096))),
            ("layer-timeout", Make<AsyncProtocol, AsyncState>(() => AsyncState.Create(c => AsyncHandlers.Ping(c, new(), true), 4096))),
            ("one-suspension", Suspension),
            ("set-context", SetContext),
        };
        foreach (var item in cases) for (int i = 0; i < 5; i++) { item.Run(200_000); Thread.Sleep(50); }
        Console.WriteLine("trial,case,ns_op,B_op");
        for (int trial = 0; trial < Trials; trial++)
            for (int i = 0; i < cases.Length; i++)
            {
                var item = cases[(i + trial) % cases.Length];
                var (ns, bytes) = item.Run(Rounds);
                Console.WriteLine(FormattableString.Invariant($"{trial},{item.Name},{ns:F2},{(double)bytes / Rounds:F3}"));
            }
    }

    // One exchange is OnRead with a full frame, then OnWritable. 64 connections
    // keep the branch and cache behavior closer to a server than one would.
    static Func<int, (double, long)> Make<TProtocol, TState>(Func<TState> create)
        where TProtocol : struct, IProtocol<TState> where TState : struct
    {
        const int Count = 64;
        // A real table, so that handles can find their slot. Keys count up from one.
        var slots = new Server<TProtocol, TState>.Slots(Count) { MaxResponse = 4096 };
        var timers = new Timers { Table = slots };
        var frame = new byte[PingProtocol.Bytes];
        for (int i = 0; i < Count; i++)
        {
            ref var slot = ref slots.Entry(slots.Add(new Connection(0, 0), create()));
            slot.Transport.Input = frame;
            var c = new ConnectionContext(ref slot.Transport, i + 1, timers, 4096);
            TProtocol.OnOpen(ref c, ref slot.ProtocolState);
        }
        return rounds => Pump<TProtocol, TState>(ref slots.Entry(1), Count, timers, frame, rounds);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static (double, long) Pump<TProtocol, TState>(ref Server<TProtocol, TState>.Slot first, int count, Timers timers, byte[] frame, int rounds)
        where TProtocol : struct, IProtocol<TState> where TState : struct
    {
        long bytes = GC.GetAllocatedBytesForCurrentThread(), start = GetTimestamp(), sent = 0;
        for (int i = 0; i < rounds; i++)
        {
            int index = i & (count - 1);
            ref var slot = ref Unsafe.Add(ref first, index);
            ref var transport = ref slot.Transport;
            transport.Start = 0;
            transport.End = frame.Length;
            var read = new ConnectionContext(ref transport, index + 1, timers, 4096, true);
            TProtocol.OnRead(ref read, ref slot.ProtocolState, frame);
            sent += transport.Pending.Length;
            transport.Pending = default;
            var written = new ConnectionContext(ref transport, index + 1, timers, 4096);
            TProtocol.OnWritable(ref written, ref slot.ProtocolState);
        }
        long elapsed = GetTimestamp() - start;
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        if (sent != (long)rounds * PingProtocol.Bytes) throw new IOException("Missing replies");
        return (elapsed * 1e9 / Frequency / rounds, bytes);
    }

    static CoreSignal signal;
    static bool looping;
    static (double, long) Suspension(int rounds)
    {
        if (!looping) { looping = true; signal.Init(); _ = Loop(); }
        long bytes = GC.GetAllocatedBytesForCurrentThread(), start = GetTimestamp();
        for (int i = 0; i < rounds; i++) signal.Complete();
        long elapsed = GetTimestamp() - start;
        return (elapsed * 1e9 / Frequency / rounds, GC.GetAllocatedBytesForCurrentThread() - bytes);
        static async Task Loop() { while (await signal.Start()) { } }
    }

    static (double, long) SetContext(int rounds)
    {
        var context = new SynchronizationContext();
        long bytes = GC.GetAllocatedBytesForCurrentThread(), start = GetTimestamp();
        for (int i = 0; i < rounds; i++)
        {
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            SynchronizationContext.SetSynchronizationContext(previous);
        }
        long elapsed = GetTimestamp() - start;
        return (elapsed * 1e9 / Frequency / rounds, GC.GetAllocatedBytesForCurrentThread() - bytes);
    }

    readonly record struct Usage(int Threads, double UserMs, double SystemMs, long Voluntary, long Involuntary);

    static Dictionary<string, Usage> Census(int pid)
    {
        var result = new Dictionary<string, Usage>();
        foreach (var task in Directory.GetDirectories($"/proc/{pid}/task"))
        {
            try
            {
                string name = File.ReadAllText(task + "/comm").Trim();
                // comm can contain spaces. Fields resume after the last parenthesis.
                string stat = File.ReadAllText(task + "/stat");
                var fields = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
                long yes = 0, no = 0;
                foreach (var line in File.ReadLines(task + "/status"))
                {
                    if (line.StartsWith("voluntary_ctxt")) yes = long.Parse(line.Split(':')[1]);
                    if (line.StartsWith("nonvoluntary_ctxt")) no = long.Parse(line.Split(':')[1]);
                }
                string group = name.StartsWith("Rill ") && name != "Rill accept" ? "Rill worker" : name;
                var old = result.GetValueOrDefault(group);
                // Linux reports these in USER_HZ, which is 100 on every supported target.
                result[group] = new(old.Threads + 1, old.UserMs + 10 * long.Parse(fields[11]),
                    old.SystemMs + 10 * long.Parse(fields[12]), old.Voluntary + yes, old.Involuntary + no);
            }
            catch (IOException) { } // The thread exited after enumeration.
        }
        return result;
    }

    static void Threads(string work)
    {
        const int Seconds = 4;
        using var remote = new Remote(work, "Balanced", "2");
        Dictionary<string, Usage>? before = null, after = null;
        double window = 0;
        var sampler = new Thread(() =>
        {
            Thread.Sleep(1700); // Load warms up for one second.
            before = Census(remote.Pid);
            long start = GetTimestamp();
            Thread.Sleep(2500);
            after = Census(remote.Pid);
            window = GetElapsedTime(start).TotalSeconds;
        });
        sampler.Start();
        var result = Load.Saturated(remote, work, Seconds);
        sampler.Join();
        double ops = result.Latency.Count * result.Batch / result.Seconds * window;
        Console.WriteLine("work,thread,threads,user_us_op,system_us_op,voluntary_op,involuntary_op,ops_s");
        foreach (var (name, end) in after!.OrderByDescending(p => p.Value.UserMs + p.Value.SystemMs))
        {
            var start = before!.GetValueOrDefault(name);
            double user = end.UserMs - start.UserMs, system = end.SystemMs - start.SystemMs;
            long yes = end.Voluntary - start.Voluntary, no = end.Involuntary - start.Involuntary;
            if (user + system == 0 && yes + no < 10) continue;
            Console.WriteLine(FormattableString.Invariant(
                $"{work},{name},{end.Threads},{user * 1000 / ops:F3},{system * 1000 / ops:F3},{yes / ops:F4},{no / ops:F4},{ops / window:F0}"));
        }
    }

    static void Idle(string work, int count)
    {
        using var remote = new Remote(work, "Balanced", "2");
        var peers = new List<Peer>();
        try
        {
            void Exchange(Peer peer, int id)
            {
                var (request, reply) = Load.Request(work, id);
                if (work == "wsecho") peer.Upgrade();
                peer.Send(request);
                peer.Expect(reply.Span);
            }
            using (var warm = new Peer(remote.Port)) Exchange(warm, 0);
            remote.Sample(true);
            var empty = remote.Sample(true);
            for (int i = 0; i < count; i++)
            {
                var peer = new Peer(remote.Port);
                peers.Add(peer);
                Exchange(peer, i);
            }
            remote.Sample(true);
            var full = remote.Sample(true);
            Console.WriteLine("work,connections,heap_B_connection,rss_B_connection");
            Console.WriteLine(FormattableString.Invariant(
                $"{work},{count},{(full.Heap - empty.Heap) / (double)count:F1},{(full.Rss - empty.Rss) / (double)count:F1}"));
            if (Environment.GetEnvironmentVariable("RILL_REPORT_PID") == "1") Console.ReadLine();
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }
}
