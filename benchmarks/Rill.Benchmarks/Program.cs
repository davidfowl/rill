using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using static System.Diagnostics.Stopwatch;
using Rill;
using Lab;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
if (args is ["counter-burst", var depth, var burstRun]) { CounterBurst.Run(int.Parse(depth), int.Parse(burstRun)); return; }
if (args is ["echo-cost", var echoWork, var echoRun]) { EchoLoad.Run(echoWork, int.Parse(echoRun)); return; }
if (args is ["echo-lifetime", var lifeWork]) { EchoLoad.Run(lifeWork, 1, lifetime: true); return; }
if (args is ["poller-study"]) { PollerStudy.Run(); return; }
if (args is ["allocations", "header"]) { Console.WriteLine(AllocationLab.Header); return; }
if (args is ["allocations", var allocRun]) { AllocationLab.Run(int.Parse(allocRun)); return; }
if (args is ["resident", "header"]) { Console.WriteLine(ResidentMemory.Header); return; }
if (args is ["pressure" or "pressure-shards", ..]) { RefreshLab.Pressure(args); return; }
if (args is ["rio"]) { WindowsRioLab.Run(); return; }
if (args is ["rio-compare"]) { WindowsRioLab.Run(compare: true); return; }
if (args is ["rio-batch"]) { WindowsRioLab.Compare(); return; }
if (args is ["rio-idle", var idleTransport]) { WindowsRioLab.Idle(idleTransport); return; }
if (args is ["rio-serve", var transport, var batchText, var capacityText])
{
    WindowsRioLab.Serve(transport, int.Parse(batchText), int.Parse(capacityText));
    return;
}
if (args is ["threads", var threadCount]) { ThreadCensus.Run(int.Parse(threadCount)); return; }
if (args is ["storm"]) { StormLab.Run(); return; }
if (args is ["refresh", var target, var clients, var period, var preheat, var iteration])
{
    RefreshLab.Run(target, int.Parse(clients), int.Parse(period), int.Parse(preheat), int.Parse(iteration));
    return;
}
if (args is ["deadlines", var indexName, var entries, var passes, var pass])
{
    DeadlineLab.Measure(indexName, 4096, 32, 0);
    DeadlineLab.Measure(indexName, int.Parse(entries), int.Parse(passes), int.Parse(pass));
    return;
}
if (args is ["fixtures", var output]) { RuntimePeer.Fixtures(output); return; }
if (args is ["network", "header"]) { Console.WriteLine(NetworkProbe.Header); return; }
if (args is ["runtime" or "network" or "network-shards" or "runtime-shards", var engine, var workload, var count, var durationText, var warmup, var run])
{
    RuntimePeer.Measure(engine, workload, int.Parse(count), int.Parse(durationText), int.Parse(warmup), int.Parse(run),
        args[0] is "network" or "network-shards", args[0] is "network-shards" or "runtime-shards");
    return;
}
if (args is ["serve", var work, var policy, var num, var port, ..] && args.Length <= 6)
{
    ServerRuntime.Verify("rill");
    Func<ISession> make = work switch
    {
        "http" => () => new ObjectSession(),
        "redis" => () => new CacheSession(),
        "ws" => () => new Realtime(),
        "ping" or "hop" or "hop-source" or "task" or "delay" or "wsecho" => () => throw new ArgumentException("Set RILL_API to inline, floor or async"),
        _ => throw new ArgumentException("Unknown protocol")
    };
    using var proc = Process.GetCurrentProcess();
    var options = new Options
    {
        Workers = int.Parse(num),
        Port = int.Parse(port),
        Policy = Enum.Parse<Scheduling>(policy),
#if RILL_IDLE_PROBES
        IdleProbes = int.Parse(Environment.GetEnvironmentVariable("RILL_IDLE_PROBES") ?? "0"),
#endif
        PollBatch = int.Parse(Environment.GetEnvironmentVariable("RILL_POLL_BATCH") ?? "64"),
        FinishReadyBatch = Environment.GetEnvironmentVariable("RILL_FINISH_BATCH") == "1",
        LazyPause = Environment.GetEnvironmentVariable("RILL_LAZY_PAUSE") != "0",
        BalancedPoll = Enum.Parse<EpollMode>(Environment.GetEnvironmentVariable("RILL_EPOLL") ?? "Level"),
        UseIoUring = Environment.GetEnvironmentVariable("RILL_RING") == "1",
        UseIocp = Environment.GetEnvironmentVariable("RILL_IOCP") == "1",
        PostOnlyIocp = Environment.GetEnvironmentVariable("RILL_IOCP_POST") == "1",
        UseRio = Environment.GetEnvironmentVariable("RILL_RIO") == "1",
        RioReceiveBytes = int.Parse(Environment.GetEnvironmentVariable("RILL_RIO_RECEIVE") ?? "64"),
        RioBulkSendBytes = int.Parse(Environment.GetEnvironmentVariable("RILL_RIO_BULK") ?? "0"),
        RioWarmSends = int.Parse(Environment.GetEnvironmentVariable("RILL_RIO_WARM") ?? "0"),
        RioCloseDelayMs = int.Parse(Environment.GetEnvironmentVariable("RILL_RIO_CLOSE_DELAY_MS") ?? "100"),
        IocpZeroByteReads = Environment.GetEnvironmentVariable("RILL_IOCP_ZERO") == "1",
        ConnectionTimers = Enum.Parse<TimerIndex>(Environment.GetEnvironmentVariable("RILL_TIMERS") ?? "Heap"),
        MaxConnections = int.Parse(Environment.GetEnvironmentVariable("RILL_LIMIT") ?? "4096")
    };
    if (args.Length == 6) options = options with { Quantum = int.Parse(args[5]) };
    string? api = Environment.GetEnvironmentVariable("RILL_API");
    using var shared = api == "shared" ? new SharedPayload(Objects.Response.Span) : null;
    if (shared is { UsesSendFile: false } && Environment.GetEnvironmentVariable("RILL_REQUIRE_SENDFILE") == "1")
        throw new NotSupportedException("A shared-payload trial requires Linux sendfile.");
    using IServerControl server = api switch
    {
        { } model when work == "wsecho" => WebSocketModels.Start(model, options),
        "matched" => MatchedProtocol.Start(work, options),
        null or "session" => new Server(make, options),
        "protocol" or "timed" => Server.StartProtocol(() => (IProtocol)make(), options),
        "inline" or "inline-timed" => work switch
        {
            "http" => new Server<HttpProtocol, HttpState>(options),
            "redis" => new Server<CacheProtocol, CacheState>(options),
            "ws" => new Server<WebSocketProtocol, RealtimeState>(options),
            "ping" => new Server<PingProtocol, PingState>(options),
            "delay" => new Server<DelayProtocol, PingState>(options),
            "hop" or "hop-source" or "task" => new Server<HopProtocol, HopState>(options, () => new HopState(work == "task")),
            _ => throw new ArgumentException("Unknown protocol")
        },
        "floor" or "floor-timed" when work == "ping" => new Server<FloorProtocol<CoreSignal>, FloorState<CoreSignal>>(options),
        "floor-task" when work == "ping" => new Server<FloorProtocol<TaskSignal>, FloorState<TaskSignal>>(options),
        "floor-source" when work == "ping" => new Server<FloorProtocol<TurnSignal>, FloorState<TurnSignal>>(options),
        "async" or "async-token" or "async-timed" => AsyncHandlers.Start(work, options),
        "direct" when work == "redis" => new Server<DirectCacheProtocol, CacheState>(options),
        "shared" when work == "http" => new Server<SharedHttpProtocol, SharedHttpState>(options,
            () => new SharedHttpState(shared!)),
        _ => throw new ArgumentException("Unknown RILL_API mode")
    };
    if (api == "matched") ThreadPlacement.Workers(server.ScheduleAt, options.Workers, work);
    Console.WriteLine(server.Port);
    using var gcStudy = GcStudy.Start(work);
    while (Console.ReadLine() is string command)
    {
        if (command == "registered")
        {
            // The pools only grow. Ask after the measured clients go quiet.
            Console.WriteLine(server.RioRegisteredBytes);
            continue;
        }
#if RILL_TIMING
        if (command is "clock-start" or "clock-stop")
        {
            if (command == "clock-start") CallTiming.Start(); else CallTiming.Stop();
            Console.WriteLine("ok");
            continue;
        }
#endif
        if (command is not ("sample" or "collect")) break;
        if (command == "collect") GC.GetTotalMemory(true);
        proc.Refresh();
        var ready = server.Readiness;
        Console.WriteLine(JsonSerializer.Serialize(new Snapshot(server.Stats,
            proc.TotalProcessorTime.Ticks, proc.WorkingSet64, proc.PeakWorkingSet64,
            GC.GetTotalAllocatedBytes(true), GC.GetTotalMemory(false), GC.CollectionCount(0), ready.Events, ready.Repeats)));
    }
#if RILL_TIMING
    server.Dispose();
    CallTiming.Report("server");
#endif
    gcStudy?.Report(server.RioRegisteredBytes, server.Stats.Active);
    if (options.UseRio)
        Console.Error.WriteLine($"RIOCLOSE,{RioPoll.ClosedIdle},{RioPoll.ClosedWithReceive},{RioPoll.ClosedWithSend}");
    server.Dispose();
    if (server.Failure is { } failure) throw failure;
    return;
}
if (args is ["timers"]) { TimersLab.Bench(); return; }
if (args is ["dispatch"]) { DispatchLab.Run(); return; }
if (args is ["quantum"])
{
    Console.WriteLine("run,quantum_bytes,operations,body_gbps,cpu_us_op,p99_us,turns_op,blocked,slowest_client_ops,fastest_client_ops");
    for (int round = 1; round <= 4; round++)
    {
        foreach (int quantum in round % 2 == 1 ? new[] { 65536, 524288 } : new[] { 524288, 65536 })
        {
            using var remote = new Remote("http", "Balanced", "2", quantum);
            var trial = Load.Saturated(remote, "http", 3, 3);
            var before = trial.Before.Stats;
            var after = trial.After.Stats;
            var n = trial.Latency.Count;
            if (trial.Least <= 0 || after.Faults != 0 || after.Active != 8 || after.Rejected != 0 ||
                after.WrittenBytes - before.WrittenBytes != n * Objects.Response.Length ||
                after.ReadBytes - before.ReadBytes != n * 41) throw new IOException("Incorrect quantum run");
            Console.WriteLine(string.Join(",", round, quantum, n, n * Objects.Size * 8e-9 / trial.Seconds,
                (trial.After.Cpu - trial.Before.Cpu) / (10d * n), trial.Latency.P(990),
                (after.Turns - before.Turns) / (double)n, after.WouldBlock - before.WouldBlock, trial.Least, trial.Most));
        }
    }
    return;
}
if (args is ["async-cost", ..]) { AsyncCostLab.Run(args[1..]); return; }
if (args is ["close-stress", var stressSeconds]) { CloseStress.Run(int.Parse(stressSeconds)); return; }
if (args is ["heartbeats"]) { BoundTimersLab.Run(); return; }
if (args is ["memory"]) { IdleMemory.Run(); return; }
if (args is ["cycles"]) { IdleMemory.Run(true); return; }
if (args is ["bench", var repeats, var seconds, var wsSeconds, var workers, var kind, var variant])
{
    string[] names = kind == "all" ? ["redis", "http", "ws"] : [kind];
    string[] modes = variant == "all" ? Enum.GetNames<Scheduling>() : variant.Split(',');
    bool rioSizes = Environment.GetEnvironmentVariable("RILL_RIO") == "1" && Environment.GetEnvironmentVariable("RILL_RIO_REPORT") == "1";
    Console.WriteLine("run,work,policy,workers,clients,seconds,operations,ops_s,body_gbps,p50_us,p99_us,p999_us,max_us,miss_50ms,cpu_s,cpu_cores,cpu_us_op,alloc_B_op,gen0,rss_ready_MiB,rss_end_MiB,rss_high_MiB,heap_end_MiB,turns,polls,rearms,steals,blocked,rx_bytes,tx_bytes,slowest_client_ops,fastest_client_ops" +
        (rioSizes ? ",registered_B" : ""));
    for (int r = 0; r < int.Parse(repeats); r++)
        foreach (string name in names)
            for (int i = 0; i < modes.Length; i++)
            {
                string mode = modes[(i + r * 2) % modes.Length];
                int duration = int.Parse(name == "ws" ? wsSeconds : seconds);
                using var remote = new Remote(name, mode, workers);
                if (duration < 1) throw new ArgumentOutOfRangeException(nameof(duration));
                var m = name == "ws" ? Load.State(remote, duration) : Load.Saturated(remote, name, duration);
                m.Print(r + 1, name, mode, workers, rioSizes ? remote.Registered() : null);
            }
    return;
}
Console.Error.WriteLine("storm | rio | refresh <heap|wheel|cpp|tokio> <clients> <seconds> <warm> <run> | deadlines <heap|wheel|locked|eager> <entries> <rounds> <run> | dispatch | quantum | timers | heartbeats | memory | cycles | serve <redis|http|ws> <policy> <workers> <port> [quantum] | bench <repeats> <seconds> <wsSeconds> <workers> <all|redis|http|ws> <all|comma-separated policies> | fixtures <path> | runtime <name> <work> <workers> <seconds> <warmup> <run>");
Environment.ExitCode = 2;

record Snapshot(Statistics Stats, long Cpu, long Rss, long High, long Alloc, long Heap, int Gen0, long Events = 0, long Repeats = 0);

interface IEndpoint
{
    int Port { get; }
    int PortFor(int ordinal) => Port;
    Snapshot Sample(bool collect = false);
}

sealed class Remote : IDisposable, IEndpoint
{
    readonly Process child;
    internal int Pid => child.Id;
    public int Port { get; }
    public Remote(string name, string mode, string workers, int? quantum = null)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(typeof(Remote).Assembly.Location);
        foreach (var word in new[] { "serve", name, mode, workers, "0" }) info.ArgumentList.Add(word);
        if (quantum.HasValue)
        {
            info.ArgumentList.Add(quantum.Value.ToString());
            info.Environment["RILL_API"] = "inline";
            info.Environment.Remove("RILL_RING");
            info.Environment.Remove("RILL_EPOLL");
        }
        ServerRuntime.Configure(info);
        // Optional EventPipe file for the server alone, readable by PerfView.
        if (Environment.GetEnvironmentVariable("RILL_GC_TRACE") is { Length: > 0 } trace)
        {
            info.Environment["DOTNET_EnableEventPipe"] = "1";
            info.Environment["DOTNET_EventPipeConfig"] = "Microsoft-Windows-DotNETRuntime:0x1:5";
            info.Environment["DOTNET_EventPipeOutputPath"] = $"{trace}-{name}.nettrace";
        }
        child = Process.Start(info)!;
        Port = int.Parse(child.StandardOutput.ReadLine() ?? throw new IOException("Server startup failed"));
        // Lets a script attach dotnet-counters, strace or perf to the server alone.
        if (Environment.GetEnvironmentVariable("RILL_REPORT_PID") == "1") Console.Error.WriteLine($"SERVER {child.Id}");
    }
    public Snapshot Sample(bool collect = false)
    {
        child.StandardInput.WriteLine(collect ? "collect" : "sample");
        return JsonSerializer.Deserialize<Snapshot>(child.StandardOutput.ReadLine() ?? throw new IOException("Lost server"))!;
    }
    // High-water registered bytes over all workers, with the clients still connected.
    public long Registered()
    {
        child.StandardInput.WriteLine("registered");
        return long.Parse(child.StandardOutput.ReadLine() ?? throw new IOException("Lost server"));
    }
    public void Dispose()
    {
        child.StandardInput.Close();
        if (!child.WaitForExit(10000)) { child.Kill(); throw new TimeoutException("Server shutdown"); }
        if (child.ExitCode != 0) throw new Exception("Server failed");
        child.Dispose();
    }
}

sealed class Histogram
{
    // 1 us buckets to 100 ms, then 100 us buckets through 10 s. Exact maximum.
    public readonly long[] Bins = new long[200001];
    public long Count, Max, Missed;
    public void Reset()
    {
        Array.Clear(Bins);
        Count = Max = Missed = 0;
    }
    public void Add(long ticks)
    {
        long us = ticks * 1000000 / Frequency;
        Bins[us < 100000 ? us : Math.Min(200000, 100000 + (us - 100000) / 100)]++;
        Count++;
        Max = Math.Max(Max, us);
        if (us >= 50000) Missed++;
    }
    public long P(int permille)
    {
        long sum = 0;
        for (int i = 0; i < Bins.Length; i++)
        {
            sum += Bins[i];
            if (sum * 1000 >= Count * permille) return i == 200000 ? Max : i < 100000 ? i : 100000 + (i - 100000) * 100L;
        }
        throw new Exception();
    }
    public void Merge(Histogram other)
    {
        for (int i = 0; i < Bins.Length; i++) Bins[i] += other.Bins[i];
        Count += other.Count;
        Missed += other.Missed;
        Max = Math.Max(Max, other.Max);
    }
}

record Result(Snapshot Before, Snapshot After, Histogram Latency, double Seconds, int Clients,
              int Batch, int BodyBytes, long Least, long Most)
{
    public void Print(int run, string work, string mode, string workers, long? registered = null)
    {
        long ops = Latency.Count * Batch;
        double rate = ops / Seconds, cpu = (After.Cpu - Before.Cpu) / 1e7;
        var a = After.Stats; var b = Before.Stats;
        if (a.Faults != 0 || a.Rejected != 0 || b.Active != Clients || a.Active != Clients || Least == 0 ||
            ops <= 0) throw new Exception($"Failed run {work} {mode}: {a}, minimum {Least}, max {Latency.Max} us");
        Console.WriteLine(string.Join(",", run, work, mode, workers, Clients, Seconds, ops, rate,
            rate * BodyBytes * 8e-9, Latency.P(500), Latency.P(990), Latency.P(999), Latency.Max,
            Latency.Missed, cpu, cpu / Seconds, cpu * 1e6 / ops, (After.Alloc - Before.Alloc) / (double)ops,
            After.Gen0 - Before.Gen0, Before.Rss / 1048576d, After.Rss / 1048576d, After.High / 1048576d,
            After.Heap / 1048576d, a.Turns - b.Turns, a.Polls - b.Polls, a.Arms - b.Arms,
            a.Steals - b.Steals, a.WouldBlock - b.WouldBlock, a.ReadBytes - b.ReadBytes,
            a.WrittenBytes - b.WrittenBytes, Least, Most) + (registered is { } bytes ? "," + bytes : ""));
    }
}

static partial class Load
{
    public static Result Saturated(IEndpoint remote, string work, int seconds, int warmup = 1,
        Histogram? probeDue = null, Histogram? probeService = null, int bulkClients = 8, NetworkProbe? measure = null)
    {
        if (bulkClients is < 1 or > 128) throw new ArgumentOutOfRangeException(nameof(bulkClients));
        bool bulk = work == "http";
        // Requests each client keeps outstanding. Above one, the next request can
        // arrive while the server is still waiting on work for the last.
        int depth = int.Parse(Environment.GetEnvironmentVariable("RILL_PIPELINE") ?? "1");
        int clients = bulk ? bulkClients : 24;
        int total = clients + (probeDue == null ? 0 : 4);
        var peers = new List<Peer>();
        var hist = Enumerable.Range(0, clients).Select(_ => new Histogram()).ToArray();
        using var ready = new CountdownEvent(total);
        using var go = new ManualResetEventSlim();
        using var done = new CountdownEvent(total);
        Exception? failure = null;
        long start = 0, end = 0;
        long warm = GetTimestamp() + warmup * Frequency;
        var threads = new List<Thread>();
        try
        {
            for (int i = 0; i < total; i++) peers.Add(new Peer(remote.PortFor(i)));
            if (work == "wsecho") foreach (var peer in peers) peer.Upgrade();
            for (int i = 0; i < total; i++)
            {
                int id = i;
                var t = new Thread(() =>
                {
                    bool signaled = false;
                    try
                    {
                        measure?.Pin(id);
                        bool probe = id >= clients;
                        var (req, answer) = probe
                            ? ("GET /probe HTTP/1.1\r\nHost: localhost\r\n\r\n"u8.ToArray(), Objects.Probe)
                            : Request(work, id);
                        var buffer = new byte[answer.Length];
                        var dueTimes = probe ? new Histogram() : null;
                        var serviceTimes = probe ? new Histogram() : null;
                        void Roundtrip()
                        {
                            peers[id].Send(req);
                            peers[id].Read(buffer);
                            if (!answer.Span.SequenceEqual(buffer)) throw new IOException("Incorrect body");
                        }
                        if (!probe) for (int i = 1; i < depth; i++) peers[id].Send(req);
                        do { Roundtrip(); if (probe) Thread.Sleep(4); } while (GetTimestamp() < warm);
                        ready.Signal(); signaled = true;
                        go.Wait();
                        if (probe)
                        {
                            // One small request each millisecond across four clients.
                            // Retain misses by measuring from the original scheduled tick.
                            for (int k = 0; k < 250 * seconds; k++)
                            {
                                long due = start + (k * 4L + id - clients) * Frequency / 1000;
                                while (GetTimestamp() < due) Thread.Sleep(1);
                                long sent = GetTimestamp();
                                Roundtrip();
                                long now = GetTimestamp();
                                dueTimes!.Add(now - due);
                                serviceTimes!.Add(now - sent);
                            }
                            lock (probeDue!)
                            {
                                probeDue.Merge(dueTimes!);
                                probeService!.Merge(serviceTimes!);
                            }
                            return;
                        }
                        do
                        {
                            long ts = GetTimestamp();
                            Roundtrip();
                            hist[id].Add(GetTimestamp() - ts);
                        } while (GetTimestamp() < end);
                    }
                    catch (Exception ex) { Interlocked.CompareExchange(ref failure, ex, null); }
                    finally { if (!signaled) ready.Signal(); done.Signal(); }
                })
                { IsBackground = true };
                t.Start();
                threads.Add(t);
            }
            ready.Wait();
            remote.Sample(); // prime the control channel
            measure?.Start();
            var before = remote.Sample();
            start = GetTimestamp();
            end = start + Frequency * seconds;
            go.Set();
            done.Wait();
            double elapsed = GetElapsedTime(start).TotalSeconds;
            var after = remote.Sample();
            measure?.Stop();
            if (failure != null) throw failure;
            var merged = new Histogram();
            foreach (var h in hist) merged.Merge(h);
            int batch = work == "redis" ? Cache.Batch : 1;
            return new(before, after, merged, elapsed, clients, batch, bulk ? Objects.Size : work == "redis" ? Cache.ValueSize : PingProtocol.Bytes,
                batch * hist.Min(h => h.Count), batch * hist.Max(h => h.Count));
        }
        finally
        {
            go.Set();
            foreach (var t in threads) t.Join();
            foreach (var peer in peers) peer.Dispose();
        }
    }

    public static Result State(IEndpoint remote, int seconds, int warmup = 0)
    {
        const int count = 1024, active = 128, hz = 20;
        var peers = new List<Peer>();
        try
        {
            for (int i = 0; i < count; i++)
            {
                var peer = new Peer(remote.Port);
                peers.Add(peer);
                peer.Upgrade();
                peer.Update(i + 10);
                peer.Verify();
            }
            long warmStart = GetTimestamp();
            for (int tick = 0; tick < warmup * hz; tick++)
            {
                while (GetTimestamp() < warmStart + Frequency * tick / hz) Thread.Sleep(1);
                for (int j = 0; j < active; j++) peers[j].Update(tick - j);
                for (int j = 0; j < active; j++) peers[j].Verify();
            }
            var hist = new Histogram();
            remote.Sample();
            var before = remote.Sample();
            long start = GetTimestamp();
            for (int tick = 0; tick < seconds * hz; tick++)
            {
                if (remote is Remote && seconds >= 60 && tick > 0 && tick % (hz * 10) == 0)
                {
                    var checkpoint = remote.Sample();
                    Console.Error.WriteLine($"{tick / hz},{checkpoint.Stats.Active},{checkpoint.Rss},{checkpoint.Heap},{checkpoint.Cpu - before.Cpu},{hist.Count},{hist.Missed}");
                }
                long due = start + Frequency * tick / hz;
                while (GetTimestamp() < due) Thread.Sleep(1);
                for (int j = 0; j < active; j++) peers[j].Update((tick + j) % 17 - 8);
                for (int j = 0; j < active; j++)
                {
                    peers[j].Verify();
                    hist.Add(GetTimestamp() - due);
                }
            }
            while (GetTimestamp() < start + seconds * Frequency) Thread.Sleep(1);
            double elapsed = GetElapsedTime(start).TotalSeconds;
            var after = remote.Sample();
            foreach (var peer in peers)
            {
                peer.Update(1);
                peer.Verify();
                peer.Goodbye();
            }
            return new(before, after, hist, elapsed, count, 1, 16, seconds * hz, seconds * hz);
        }
        finally { foreach (var peer in peers) peer.Dispose(); }
    }
}
