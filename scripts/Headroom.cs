#:property PublishAot=false
#:property UseSharedCompilation=false
// Linux. Does the WebSocket sender have CPU to spare at 315K/s when the
// server keeps two CPUs and the senders get more? Build the driver, the wire
// library and the speed-optimized AOT server first. The launcher never builds.
//   run <new output directory> [--smoke]    report <directory> [--require-headroom]
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const string Engine = "match-aot-speed-wheel";
const int Rate = 315000, Seconds = 4, Warm = 4, Rounds = 4, WorkNs = 1000, Updates = Rate * Seconds;
const string LaneHeader = "sender_count,mode,run,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us," +
    "scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,work_ns";
string[] modes = ["plain", "loaded"];
switch (args)
{
    case ["run", var target, .. var rest] when rest is [] or ["--smoke"]:
        await Run(Path.GetFullPath(target), rest.Length == 1);
        break;
    case ["report", var source, .. var rest] when rest is [] or ["--require-headroom"]:
        if (!Report(Path.GetFullPath(source)) && rest.Length == 1) return 1;
        break;
    default:
        throw new ArgumentException("Expected run <output> [--smoke] or report <directory> [--require-headroom]");
}
return 0;

static string Hash(string path)
{
    using var file = File.OpenRead(path);
    return Convert.ToHexStringLower(SHA256.HashData(file));
}

static async Task<string> Command(string program, params string[] arguments)
{
    var start = new ProcessStartInfo(program) { RedirectStandardOutput = true };
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    using var process = Process.Start(start)!;
    string text = await process.StandardOutput.ReadToEndAsync();
    await process.WaitForExitAsync();
    if (process.ExitCode != 0) throw new IOException(program + " failed");
    return text.TrimEnd();
}

static int[] Mask(string task)
{
    foreach (string line in File.ReadLines(task + "/status"))
    {
        if (!line.StartsWith("Cpus_allowed_list:")) continue;
        var cpus = new List<int>();
        foreach (string range in line[(line.IndexOf(':') + 1)..].Trim().Split(','))
        {
            string[] parts = range.Split('-');
            for (int cpu = int.Parse(parts[0]); cpu <= int.Parse(parts[^1]); ++cpu) cpus.Add(cpu);
        }
        return [.. cpus];
    }
    throw new InvalidDataException("Missing CPU mask in " + task);
}

// Every thread must stay inside its process mask. Each named sender or worker
// must be pinned to its own CPU. Returns one CPU per named thread.
static int[] Pins(int pid, int[] cpus, string prefix)
{
    int[] found = new int[cpus.Length];
    Array.Fill(found, -1);
    foreach (string task in Directory.EnumerateDirectories($"/proc/{pid}/task"))
    {
        try
        {
            int[] allowed = Mask(task);
            if (allowed.Except(cpus).Any()) throw new InvalidDataException($"Thread outside mask in {pid}");
            string name = File.ReadAllText(task + "/comm").Trim();
            if (!name.StartsWith(prefix + " ") || !int.TryParse(name[(prefix.Length + 1)..], out int lane)) continue;
            if (lane >= cpus.Length || allowed is not [var cpu] || cpu != cpus[lane])
                throw new InvalidDataException("Unexpected mask on " + name);
            found[lane] = cpu;
        }
        catch (IOException) when (!Directory.Exists(task)) { } // a short-lived runtime helper exited
    }
    if (found.Contains(-1)) throw new IOException($"Missing pinned {prefix} thread");
    return found;
}

async Task Run(string output, bool smoke)
{
    if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
    if (Directory.Exists(output)) throw new IOException("Use a fresh result directory");
    string driver = Path.GetFullPath("benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll");
    string[] binary = [driver, Path.Combine(Path.GetDirectoryName(driver)!, "Rill.dll"), "artifacts/peers/librill_wire.so",
        "artifacts/peers/http.bin", "artifacts/peers/redis.bin", "artifacts/peers/aot-speed/RillAot", "scripts/Headroom.cs"];
    var hashes = binary.Select(Hash).ToArray();
    // The blind control gives the first two allowed CPUs to the senders and the
    // next two to the server. Keep both and add senders on the remaining CPUs.
    int[] cpus = Mask("/proc/self");
    if (cpus.Length < 4) throw new InvalidOperationException("Need at least four allowed logical CPUs");
    int[] server = cpus[2..4], lanes = [.. cpus[..2], .. cpus[4..]];
    int[] counts = [.. new[] { 2, 3, 4 }.Where(n => n <= lanes.Length)];
    if (counts.Length == 1 && !smoke)
        throw new InvalidOperationException("Extra senders need more than four CPUs. Pass --smoke to try two senders only.");
    Directory.CreateDirectory(output);
    void Write(string file, string value) => File.AppendAllText(Path.Combine(output, file), value + "\n");
    Write("manifest.txt", $"revision={await Command("git", "rev-parse", "HEAD")} study=headroom315 smoke={(smoke ? 1 : 0)}");
    Write("manifest.txt", $"server={string.Join(',', server)} senders={string.Join(',', lanes[..counts[^1]])} counts={string.Join('+', counts)}");
    Write("manifest.txt", $"gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle policy=SCHED_OTHER");
    Write("manifest.txt", $"rate={Rate} warm={Warm} seconds={Seconds} rounds={Rounds} window=16 refill=16 pacing=pooled-sleep slack_ns=1 loaded_ns={WorkNs}");
    Write("manifest.txt", await Command("uname", "-srmo"));
    foreach (string line in (await Command("env", "LC_ALL=C", "lscpu")).Split('\n'))
        if (line.StartsWith("Model name:") || line.StartsWith("Thread(s) per core:") || line.StartsWith("Hypervisor vendor:"))
            Write("manifest.txt", line.TrimEnd());
    Write("manifest.txt", await Command("lscpu", "-e=CPU,CORE,SOCKET,CACHE"));
    if (File.Exists("/sys/fs/cgroup/cpu.max")) Write("manifest.txt", File.ReadAllText("/sys/fs/cgroup/cpu.max").Trim());
    Write("manifest.txt", await Command("dotnet", "--version"));
    for (int i = 0; i < binary.Length; ++i) Write("manifest.txt", $"{hashes[i]}  {Path.GetRelativePath(".", binary[i])}");
    Write("pressure.csv", "sender_count,mode," + await Command("dotnet", driver, "pressure", "header"));
    Write("lanes.csv", LaneHeader);
    Write("placement.csv", "sender_count,mode,run,side,lane,cpu");

    // Alternate direction between rounds and rotate the starting cell every second round.
    var cells = counts.SelectMany(n => modes.Select(mode => (n, mode))).ToArray();
    for (int run = 1; run <= Rounds; ++run)
        for (int i = 0; i < cells.Length; ++i)
        {
            int position = (i + (run - 1) / 2) % cells.Length;
            var (senders, mode) = cells[run % 2 == 0 ? cells.Length - 1 - position : position];
            await Trial(senders, mode, run);
        }
    if (!binary.Select(Hash).SequenceEqual(hashes)) throw new IOException("A measured file changed");
    foreach (string file in new[] { "pressure.csv", "lanes.csv", "placement.csv" })
        Write("manifest.txt", $"{Hash(Path.Combine(output, file))}  {file}");

    async Task Trial(int senders, string mode, int run)
    {
        string id = $"{senders},{mode},{run}", client = string.Join(',', lanes[..senders]);
        Console.WriteLine("Trial " + id);
        var start = new ProcessStartInfo("chrt") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in new[] { "--other", "0", "taskset", "-c", client, "dotnet", driver, "pressure", Engine, "4096",
            Seconds.ToString(), Warm.ToString(), run.ToString(), "2", senders.ToString(), "16", "16", "buffer", Rate.ToString(), "pooled-sleep" })
            start.ArgumentList.Add(argument);
        var env = start.Environment;
        foreach (string name in env.Keys.Where(k => k.StartsWith("RILL_") || k is "DOTNET_PROCESSOR_COUNT" or
            "DOTNET_gcServer" or "COMPlus_gcServer" or "WIRE_TIMESTAMPS").ToArray()) env.Remove(name);
        env["RILL_GC"] = "server";
        env["RILL_GC_REPORT"] = env["RILL_AOT_FINISH_BATCH"] = env["RILL_WS_PACED_WARMUP"] = "1";
        env["RILL_WS_LANES"] = env["RILL_WS_TIMER_SLACK_NS"] = "1";
        env["RILL_GROUP_SLOTS"] = "0";
        env["RILL_WS_IDLE_MS"] = "3000";
        env["RILL_WS_ORDER"] = "shuffle";
        env["RILL_WS_COMPLETIONS"] = "fifo";
        env["RILL_WS_SENDER_CPUS"] = client;
        env["RILL_SERVER_CPUS"] = env["RILL_WS_WORKER_CPUS"] = string.Join(',', server);
        if (mode == "loaded") env["RILL_WS_CLIENT_WORK_NS"] = WorkNs.ToString();
        using var p = Process.Start(start)!;
        var log = new List<string>();
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (log) log.Add(e.Data); };
        p.BeginErrorReadLine();
        var rows = p.StandardOutput.ReadToEndAsync();
        string[] Log() { lock (log) return [.. log]; }
        try
        {
            // Senders report their timer slack after pinning and before warm-up.
            long begin = Stopwatch.GetTimestamp();
            while (Log().Count(l => l.StartsWith("SLACK,")) != senders)
            {
                if (p.HasExited || Stopwatch.GetElapsedTime(begin).TotalSeconds > 60) throw new IOException("Warm-up did not start");
                await Task.Delay(25);
            }
            int child = int.Parse(await Command("pgrep", "-P", p.Id.ToString(), "-x", "RillAot"));
            int[] sendPins = Pins(p.Id, lanes[..senders], "Generator"), workPins = Pins(child, server, "Rill");
            if (Log().Any(l => l.StartsWith("MEASURE "))) throw new IOException("Observation overlapped measurement");
            for (int lane = 0; lane < senders; ++lane) Write("placement.csv", $"{id},client,{lane},{sendPins[lane]}");
            for (int lane = 0; lane < 2; ++lane) Write("placement.csv", $"{id},server,{lane},{workPins[lane]}");
            await p.WaitForExitAsync();
            p.WaitForExit(); // flush the redirected error stream
            string[] lines = Log();
            if (p.ExitCode != 0) throw new IOException("Trial failed");
            foreach (string expected in new[] { $"PRIMED,{Rate / 8}", "RillAot GC=server processors=2",
                "RillAot finish=True timers=HierarchicalWheel" })
                if (!lines.Contains(expected)) throw new IOException("Missing " + expected);
            var work = lines.Where(l => l.StartsWith("WORK,")).Select(l => l.Split(',')).ToDictionary(f => f[1], f => f[4]);
            var lane_ = lines.Where(l => l.StartsWith("LANE,")).ToArray();
            if (lane_.Length != senders || work.Count != (mode == "loaded" ? senders : 0)) throw new IOException("Lane counters");
            foreach (string line in lane_)
                Write("lanes.csv", $"{id},{line[5..]},{work.GetValueOrDefault(line.Split(',')[1], "0")}");
            Write("pressure.csv", $"{senders},{mode},{(await rows).Trim()}");
        }
        catch
        {
            if (!p.HasExited) p.Kill(true);
            Console.Error.WriteLine(string.Join('\n', Log()));
            throw;
        }
    }
}

// Validate the archived records, then write summary.md. True when some sender
// count delivered 99% of the offer in every plain and loaded trial.
bool Report(string dir)
{
    string[] manifest = File.ReadAllLines(Path.Combine(dir, "manifest.txt"));
    Check(manifest[0].StartsWith("revision=") && manifest[0].Contains(" study=headroom315 smoke="), "manifest");
    bool smoke = manifest[0].EndsWith("smoke=1");
    var layout = manifest[1].Split(' ').Select(f => f.Split('=')).ToDictionary(f => f[0], f => f[1]);
    int[] server = [.. layout["server"].Split(',').Select(int.Parse)], lanes = [.. layout["senders"].Split(',').Select(int.Parse)];
    int[] counts = [.. layout["counts"].Split('+').Select(int.Parse)];
    Check(server.Length == 2 && server.Concat(lanes).Distinct().Count() == 2 + lanes.Length && counts[^1] == lanes.Length &&
        counts[0] == 2 && (smoke || counts.Length > 1), "layout");
    Check(manifest[3] == $"rate={Rate} warm={Warm} seconds={Seconds} rounds={Rounds} window=16 refill=16 pacing=pooled-sleep slack_ns=1 loaded_ns={WorkNs}", "settings");
    foreach (string file in new[] { "pressure.csv", "lanes.csv", "placement.csv" })
        Check(manifest.Contains($"{Hash(Path.Combine(dir, file))}  {file}"), file + " hash");

    var trials = Table("pressure.csv");
    var laneRows = Table("lanes.csv");
    var pins = Table("placement.csv");
    Check(trials.Count == counts.Length * modes.Length * Rounds, "trial count");
    Check(File.ReadLines(Path.Combine(dir, "lanes.csv")).First() == LaneHeader, "lane header");
    double N(Dictionary<string, string> row, string column) => double.Parse(row[column]);
    foreach (var t in trials)
    {
        int senders = (int)N(t, "sender_count");
        string id = $"{t["sender_count"]},{t["mode"]},{t["run"]}";
        Check(t["engine"] == Engine && N(t, "rate") == Rate && N(t, "updates") == Updates && N(t, "clients") == 4096 &&
            N(t, "expired") == 4 && N(t, "workers") == 2 && N(t, "window") == 16 && N(t, "refill") == 16 &&
            t["pacing"] == "pooled-sleep" && t["completions"] == "fifo" && t["ordering"] == "shuffle" && t["masks"] == "buffer" &&
            counts.Contains(senders) && N(t, "senders") == senders && modes.Contains(t["mode"]) && N(t, "least") > 0, id + " configuration");
        Check(N(t, "verified_by_end") <= N(t, "dispatch_by_end") && N(t, "dispatch_by_end") <= Updates &&
            N(t, "dispatch_miss_500us") <= N(t, "scheduled_miss_500us") && N(t, "scheduled_miss_500us") <= Updates &&
            N(t, "scheduled_p99_us") >= Math.Max(N(t, "dispatch_p99_us"), N(t, "p99_us")), id + " counters");
        Check(trials.Count(o => o["sender_count"] == t["sender_count"] && o["mode"] == t["mode"] && o["run"] == t["run"]) == 1, id + " repeated");
        var mine = laneRows.Where(l => $"{l["sender_count"]},{l["mode"]},{l["run"]}" == id).ToArray();
        Check(mine.Length == senders && mine.Sum(l => N(l, "updates")) == Updates &&
            mine.Sum(l => N(l, "verified")) == N(t, "verified_by_end") && mine.Sum(l => N(l, "dispatched")) == N(t, "dispatch_by_end") &&
            mine.Sum(l => N(l, "scheduled_misses")) == N(t, "scheduled_miss_500us"), id + " lanes");
        foreach (var l in mine)
            Check(t["mode"] == "loaded" ? N(l, "work_ns") >= N(l, "updates") * WorkNs && N(l, "work_ns") <= N(l, "cpu_ns")
                : N(l, "work_ns") == 0, id + " work");
        // Sender i sat alone on its CPU and both workers on the server pair.
        var placed = pins.Where(l => $"{l["sender_count"]},{l["mode"]},{l["run"]}" == id).ToArray();
        Check(placed.Where(l => l["side"] == "client").Select(l => (int)N(l, "cpu")).SequenceEqual(lanes[..senders]) &&
            placed.Where(l => l["side"] == "server").Select(l => (int)N(l, "cpu")).SequenceEqual(server), id + " placement");
    }

    var text = new List<string>
    {
        "# WebSocket sender headroom at 315K/s", "",
        $"Two pinned Rill workers stay on CPUs {layout["server"]}. Each sender has its own CPU from {layout["senders"]}. " +
        $"Every cell is the median of {Rounds} fresh processes after {Warm} s of warm-up. Verified/s counts replies checked by the " +
        $"{Seconds} s cutoff. CPU, latency and late share include the drain. Loaded trials spend at least {WorkNs} ns of sender " +
        "thread CPU per update before dispatch. Late share is the fraction of arrivals verified at least 500 µs after they were due.", "",
        "| Senders | Mode | Trials ≥99% by cutoff | Verified/s | Server µs/update | Client µs/update | Client cores | Extra work ns/update | Dispatch p99 µs | Scheduled p99 µs | Late share % |",
        "|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|"
    };
    var spreads = new List<string>
    {
        "", "## Variation within each cell", "",
        "Range across the trials divided by their mean. Late share is the range in percentage points. " +
        "The pair budgets of the [blind control](../../../docs/repeatability.md) are 1%, 3%, 10% and 1 pp.", "",
        "| Senders | Mode | Verified % | Server CPU % | Scheduled p99 % | Late share pp |", "|---:|---|---:|---:|---:|---:|"
    };
    var qualified = new List<int>();
    foreach (int senders in counts)
    {
        bool every = true;
        foreach (string mode in modes)
        {
            var cell = trials.Where(t => (int)N(t, "sender_count") == senders && t["mode"] == mode).ToArray();
            Check(cell.Length == Rounds, "cell size");
            double[] Column(Func<Dictionary<string, string>, double> f) => [.. cell.Select(f)];
            double[] rate = Column(t => N(t, "verified_by_end") / Seconds), cpu = Column(t => N(t, "cpu_us_update"));
            double[] p99 = Column(t => N(t, "scheduled_p99_us")), late = Column(t => 100 * N(t, "scheduled_miss_500us") / Updates);
            var mine = laneRows.Where(l => (int)N(l, "sender_count") == senders && l["mode"] == mode);
            int delivered = cell.Count(t => N(t, "verified_by_end") * 100 >= 99.0 * Updates);
            every &= delivered == Rounds;
            text.Add($"| {senders} | {mode} | {delivered}/{Rounds} | {Median(rate):0.##} | {Median(cpu):0.000} | " +
                $"{Median(Column(t => N(t, "client_us_update"))):0.000} | {Median(Column(t => N(t, "client_cores"))):0.000} | " +
                $"{mine.Sum(l => N(l, "work_ns")) / (Updates * (double)Rounds):0.#} | {Median(Column(t => N(t, "dispatch_p99_us"))):0} | " +
                $"{Median(p99):0} | {Median(late):0.000} |");
            spreads.Add($"| {senders} | {mode} | {Spread(rate):0.000} | {Spread(cpu):0.000} | {Spread(p99):0.000} | {late.Max() - late.Min():0.000} |");
        }
        if (every) qualified.Add(senders);
    }
    text.AddRange(spreads);
    text.Add("");
    text.Add(qualified.Count == 0
        ? "No sender count delivered 99% of the offer in every plain and loaded trial. Client headroom is not established on this host."
        : $"With {string.Join(" and ", qualified)} senders every plain and loaded trial delivered at least 99% of the offer by cutoff. " +
          "Check the variation table before comparing server changes at that sender count.");
    if (smoke) text.Add("\nThis was a smoke run without extra sender CPUs. It exercises the launcher only.");
    File.WriteAllLines(Path.Combine(dir, "summary.md"), text);
    Console.WriteLine(string.Join('\n', text));
    return qualified.Count != 0;

    List<Dictionary<string, string>> Table(string file)
    {
        string[] lines = File.ReadAllLines(Path.Combine(dir, file));
        string[] header = lines[0].Split(',');
        return [.. lines.Skip(1).Select(line =>
        {
            string[] fields = line.Split(',');
            Check(fields.Length == header.Length, file + " columns");
            return header.Zip(fields).ToDictionary(f => f.First, f => f.Second);
        })];
    }
    static void Check(bool condition, string what) { if (!condition) throw new InvalidDataException("Invalid " + what); }
    static double Median(double[] values)
    {
        double[] sorted = [.. values.Order()];
        return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2;
    }
    static double Spread(double[] values) => 100 * (values.Max() - values.Min()) / values.Average();
}
