using System.Diagnostics;
using Lab;

// Run the same clients against separate server processes. Sample from the parent
// for every implementation, including Rill, so GC and compiler threads count too.
sealed class RuntimePeer : IEndpoint, IDisposable
{
    const string Assets = "artifacts/peers";
    const double MiB = 1048576d;
    readonly Process child;
    public int Port { get; }

    public static void Fixtures(string directory)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, "http.bin"), Objects.Response.Span);
        File.WriteAllBytes(Path.Combine(directory, "redis.bin"), Cache.Records);
    }

    internal int Pid => child.Id;
    internal TimeSpan UserCpu => child.UserProcessorTime;

    internal static bool Controlled(string name) => name is
        "heap" or "wheel" or "match-rill" or "match-wheel" or "match-edge" or "match-oneshot" or "match-steal" or "match-adaptive"
        or "match-limit" or "match-batch";

    internal static bool SharedOnly(string name) => name is "match-netty" or "match-kestrel" or "match-libuv";

    internal RuntimePeer(string name, string work, int workers, int idleMs = 0, int limit = 4096, int? cpu = null)
    {
        bool matched = name.StartsWith("match-", StringComparison.Ordinal);
        bool wheel = name is "wheel" or "match-wheel" or "match-aot-wheel" or "match-aot-speed-wheel";
        if (name == "aot" && Environment.GetEnvironmentVariable("RILL_SAMPLE_WHEEL") == "1") wheel = true;
        bool limitPoll = name == "match-limit", finishBatch = name == "match-batch";
        string policy = name switch
        {
            "match-steal" => "Steal",
            "match-adaptive" => "Adaptive",
            _ => "Balanced"
        };
        string epoll = name switch { "match-edge" => "Edge", "match-oneshot" => "OneShot", _ => "Level" };
        if (matched)
        {
            if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
            if (SharedOnly(name) && (Environment.GetEnvironmentVariable("RILL_WS_WORKER_CPUS") != null ||
                Environment.GetEnvironmentVariable("RILL_NET_CPUS") != null))
                throw new ArgumentException("This peer supports process affinity only");
            name = name switch
            {
                _ when SharedOnly(name) => name[6..],
                "match-wheel" or "match-tokio" or "match-cpp" or "match-aot" or "match-aot-small" or "match-aot-reuse" => name[6..],
                "match-aot-wheel" => "aot",
                "match-aot-speed-wheel" => "aot-speed",
                _ when Controlled(name) => "rill",
                _ => throw new ArgumentException("Unknown matched peer")
            };
        }
        string[] command = name switch
        {
            "heap" or "wheel" or "rill" => ["dotnet", typeof(RuntimePeer).Assembly.Location, "serve", work, policy, workers.ToString(), "0"],
            "bulk" or "shared" or "shared-bulk" when work == "http" =>
                ["dotnet", typeof(RuntimePeer).Assembly.Location, "serve", work, "Balanced", workers.ToString(),
                    "0", name == "shared" ? "65536" : "524288"],
            "kestrel" when matched => ["dotnet", "benchmarks/peers/Kestrel/bin/Release/net11.0/Rill.KestrelPeer.dll", work,
                workers.ToString(), Assets, idleMs.ToString()],
            "kestrel" => ["dotnet", "benchmarks/peers/Kestrel/bin/Release/net11.0/Rill.KestrelPeer.dll", work, workers.ToString()],
            "tokio" => [Assets + "/rust/release/" + (matched ? "tokio-matched" : "rill-tokio-peer"), work, workers.ToString(), Assets, idleMs.ToString()],
            "aot" or "aot-speed" or "aot-small" or "aot-reuse" or "aot-reference" => [Assets + "/" + name + "/RillAot", work, workers.ToString()],
            "cpp" => [Assets + (matched ? "/cpp-matched" : "/cpp-peer"), work, workers.ToString(), Assets, idleMs.ToString()],
            "tokio-shared" when work == "http" =>
                [Assets + "/rust/release/rill-tokio-peer", work, workers.ToString(), Assets, "shared"],
            "netty" when matched => ["java", "-cp", Assets + "/netty" + Path.PathSeparator + Assets + "/netty/*",
                        "MatchedPeer", work, workers.ToString(), Assets, idleMs.ToString()],
            "libuv" when matched => [Assets + "/uv-matched", work, workers.ToString(), Assets, idleMs.ToString()],
            "netty" => ["java", "-cp", Assets + "/netty" + Path.PathSeparator + Assets + "/netty/*",
                        "NettyPeer", work, workers.ToString(), Assets],
            "libuv" => [Assets + "/uv-peer", work, workers.ToString(), Assets],
            _ => throw new ArgumentException(nameof(name))
        };
        var binary = command[0];
        // Apply before the server creates any threads. The launcher can
        // independently restrict the client with taskset.
        if ((cpu?.ToString() ?? Environment.GetEnvironmentVariable("RILL_SERVER_CPUS")) is { Length: > 0 } cpus)
        {
            if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
            if (cpus.Any(c => !char.IsAsciiDigit(c) && c != ',' && c != '-'))
                throw new ArgumentException("Expected a taskset CPU list");
            command = ["taskset", "-c", cpus, .. command];
        }
        // Benchmark-only. By default the child inherits its client's scheduler.
        // Apply the requested Linux class before the first worker starts.
        if (Environment.GetEnvironmentVariable("RILL_SERVER_SCHED") is { } scheduler)
        {
            if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
            if (scheduler is not ("batch" or "other")) throw new ArgumentException("Expected batch or other");
            command = ["chrt", "--" + scheduler, "0", .. command];
        }
        var start = new ProcessStartInfo(command[0])
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        };
        foreach (var arg in command.AsSpan(1)) start.ArgumentList.Add(arg);
        if (binary == "dotnet" || name is "aot" or "aot-speed" or "aot-small" or "aot-reuse" or "aot-reference") ServerRuntime.Configure(start);
        // A process restricted to one CPU normally selects workstation GC.
        // This experiment keeps the same verified GC mode on each replica.
        if (cpu.HasValue && name is "aot" or "aot-speed" or "kestrel") start.Environment["DOTNET_PROCESSOR_COUNT"] = "2";
        start.Environment["RILL_TIMERS"] = wheel ? "HierarchicalWheel" : "Heap";
        start.Environment["RILL_LIMIT"] = limit.ToString();
        start.Environment["RILL_IDLE_MS"] = idleMs.ToString();
        if (matched) start.Environment["LD_LIBRARY_PATH"] = Path.GetFullPath(Assets);
        start.Environment["RILL_API"] = matched ? "matched" : idleMs != 0 ? "inline-timed" : name is "shared" or "shared-bulk" ? "shared" : "inline";
        start.Environment["RILL_REQUIRE_SENDFILE"] = "1";
        start.Environment["RILL_POLL_BATCH"] = limitPoll ? "8" : "64";
        start.Environment["RILL_FINISH_BATCH"] = finishBatch ? "1" : "0";
        start.Environment["RILL_EPOLL"] = epoll;
        start.Environment.Remove("RILL_RING");
        child = Process.Start(start)!;
        try
        {
            string? ready = child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
            if (!int.TryParse(ready, out int port) || port is < 1 or > 65535)
                throw new IOException($"{name} startup failed. Expected port, received '{ready}'.");
            Port = port;
            if (cpu.HasValue)
            {
                string line = File.ReadLines($"/proc/{child.Id}/status").Single(l => l.StartsWith("Cpus_allowed_list:"));
                if (line.Split(':')[1].Trim() != cpu.Value.ToString()) throw new IOException("Unexpected server affinity");
                Console.Error.WriteLine($"REPLICA,{cpu.Value}");
            }
        }
        catch { Dispose(); throw; }
    }

    // Only CPU and RSS are comparable across runtimes. No synthetic GC or I/O counters in the report.
    public Snapshot Sample(bool collect = false)
    {
        if (collect) throw new NotSupportedException();
        child.Refresh();
        return new(default, child.TotalProcessorTime.Ticks, child.WorkingSet64, child.PeakWorkingSet64, 0, 0, 0);
    }

#if RILL_TIMING
    internal void SetTiming(bool enabled)
    {
        child.StandardInput.WriteLine(enabled ? "clock-start" : "clock-stop");
        if (child.StandardOutput.ReadLine() != "ok") throw new IOException("Sampling control lost");
    }
#endif

    internal void GcCheckpoint()
    {
        child.StandardInput.BaseStream.WriteByte(1);
        child.StandardInput.BaseStream.Flush();
        if (child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult() != "ok")
            throw new IOException("Server GC probe failed");
        child.Refresh();
        long rss = child.WorkingSet64;
        if (OperatingSystem.IsLinux())
        {
            string line = File.ReadLines($"/proc/{child.Id}/smaps_rollup").First(s => s.StartsWith("Rss:", StringComparison.Ordinal));
            rss = 1024L * long.Parse(line.AsSpan(4, line.Length - 7));
        }
        Console.Error.WriteLine($"RESIDENT,{rss},{child.PeakWorkingSet64}");
    }

    internal Snapshot ManagedSample()
    {
        child.StandardInput.WriteLine("sample");
        return System.Text.Json.JsonSerializer.Deserialize<Snapshot>(child.StandardOutput.ReadLine()
            ?? throw new IOException("Lost server"))!;
    }

    public void Dispose()
    {
        try
        {
            child.StandardInput.Close();
            if (!child.WaitForExit(10000)) { child.Kill(); child.WaitForExit(); throw new TimeoutException("Peer shutdown"); }
            if (child.ExitCode != 0) throw new IOException($"Peer exited with {child.ExitCode}");
        }
        finally { child.Dispose(); }
    }

    public static void Measure(string name, string work, int workers, int seconds, int warm, int run,
        bool network = false, bool shards = false)
    {
        if (seconds < 1 || warm < 1 || workers < 1 || run < 1) throw new ArgumentOutOfRangeException();
        if (network && (work is not ("http" or "redis") ||
            (!SharedOnly(name) && name is not ("match-aot" or "match-aot-speed-wheel" or "match-rill" or "match-cpp" or "match-tokio"))))
            throw new ArgumentException("The network comparison requires matched HTTP or Redis servers");
        bool resident = work is "resident" or "resident-timed";
        int idleMs = work == "resident-timed" ? 300000 : 0;
        if (resident && !SharedOnly(name) && name is not ("aot" or "aot-small" or "aot-reuse" or "aot-reference" or "match-aot" or "match-aot-small" or "match-aot-reuse"
            or "match-aot-speed-wheel" or "match-rill" or "match-tokio" or "match-cpp" or "heap" or "wheel"))
            throw new ArgumentException("This memory control requires a peer with idle deadline support");
        int[]? replicas = null;
        if (shards)
        {
            if (!(network || resident) || workers < 2 || (work == "http" ? 8 : work == "redis" ? 24 : 4096) % workers != 0)
                throw new ArgumentException("Use equally sized groups of HTTP, Redis or resident clients");
            replicas = ThreadPlacement.Read("RILL_REPLICA_CPUS", workers)
                ?? throw new ArgumentException("Specify one CPU per process in RILL_REPLICA_CPUS");
        }
        using var peer = new RuntimeHosts(name, resident || work == "idle" ? "ws" : work == "mixed" ? "http" : work,
            workers, idleMs, 4096, replicas);
        if (work == "mixed")
        {
            var due = new Histogram();
            var service = new Histogram();
            int bulkClients = int.Parse(Environment.GetEnvironmentVariable("RILL_BULK_CLIENTS") ?? "8");
            var bulk = Load.Saturated(peer, "http", seconds, warm, due, service, bulkClients);
            if (due.Count != 1000L * seconds || service.Count != due.Count || bulk.Least <= 0)
                throw new IOException("Incomplete mixed workload");
            double cpuTime = (bulk.After.Cpu - bulk.Before.Cpu) / 1e7;
            Console.WriteLine(string.Join(",", name, run, workers, bulk.Seconds, bulk.Latency.Count,
                bulk.Latency.Count * Objects.Size * 8e-9 / bulk.Seconds, cpuTime, bulk.Latency.P(990),
                due.Count, service.P(990), due.P(990), due.P(999), due.Max, due.Missed,
                bulk.Least, bulk.Most, bulk.After.Rss / MiB));
            return;
        }
        if (work == "idle" || resident)
        {
            Idle(peer, name, workers, run, resident, idleMs);
            return;
        }
        using var meter = network ? new NetworkProbe(peer, workers, replicas) : null;
        var r = work == "ws" ? Load.State(peer, seconds, warm) : Load.Saturated(peer, work, seconds, warm, measure: meter);
        var h = r.Latency;
        long ops = h.Count * r.Batch;
        double rate = ops / r.Seconds, cpu = (r.After.Cpu - r.Before.Cpu) / 1e7;
        if (r.Least < 1 || cpu <= 0 || r.After.Rss <= 0) throw new IOException("Missing CPU, RSS or samples");
        string row = string.Join(",", name, run, work, workers, r.Clients, warm, r.Seconds, ops,
            rate, rate * r.BodyBytes * 8e-9, cpu, cpu / r.Seconds, cpu * 1e6 / ops, h.P(500), h.P(990),
            h.P(999), h.Max, h.Missed, r.Before.Rss / MiB, r.After.Rss / MiB, r.After.High / MiB, r.Least, r.Most);
        Console.WriteLine(row + meter?.Columns(r.Seconds, ops));
    }

    static void Idle(RuntimeHosts peer, string name, int workers, int run, bool resident, int idleMs)
    {
        var clients = new List<Peer>();
        try
        {
            double baseline = 0;
            foreach (var target in new[] { 1, 1024, 4096 })
            {
                while (clients.Count < target)
                {
                    var client = new Peer(peer.PortFor(clients.Count));
                    clients.Add(client);
                    client.Upgrade();
                    client.Update(clients.Count);
                    client.Verify();
                }
                Thread.Sleep(500);
                var point = peer.Sample();
                if (target == 1) baseline = point.Rss;
                if (resident)
                    ResidentMemory.Print(name, run, workers, target, idleMs, peer.Pids, point.Rss);
                else Console.WriteLine(string.Join(",", name, run, workers, target, point.Rss / MiB, (point.Rss - baseline) / MiB));
                if (resident && target == 4096 && Environment.GetEnvironmentVariable("RILL_WS_IDLE_PROBE") == "1")
                {
                    Console.Error.WriteLine($"IDLE {string.Join(',', peer.Pids)}");
                    Thread.Sleep(5000);
                }
            }
            foreach (var client in clients) { client.Update(-1); client.Verify(); client.Goodbye(); }
        }
        finally { foreach (var client in clients) client.Dispose(); }
    }
}
