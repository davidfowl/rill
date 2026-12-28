#:property PublishAot=false
#:property UseSharedCompilation=false
// Linux. Run the compiled file after building both source trees, the matched
// peers, Placement.cs and BlindOrder.cs. The launcher never runs a build.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

if (!OperatingSystem.IsLinux() || args is not [var stage, var output])
    throw new ArgumentException("Expected <trees> <new output directory> on Linux");
stage = Path.GetFullPath(stage);
output = Path.GetFullPath(output);
if (Directory.Exists(output)) throw new IOException("Use a fresh result directory");
Directory.CreateDirectory(output);
var driver = Path.GetFullPath("benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll");
var placement = Path.Combine(stage, "tools/Placement.dll");
string[] cpus = (await Command("dotnet", placement, "cpus", "4")).Split(',');
if (cpus.Distinct().Count() != 4) throw new InvalidOperationException("Need four allowed logical CPUs");
string client = string.Join(',', cpus[..2]), server = string.Join(',', cpus[2..]);
const string Rill = "match-aot-speed-wheel";
string[] profiles = ["control", "borrow", "tokio", "cpp"];
string[] modes = ["low", "high", "http", "low-loaded", "rolling", "redis", "high-loaded", "idle"];
string[] binary = [driver, Path.Combine(Path.GetDirectoryName(driver)!, "Rill.dll"),
    "artifacts/peers/cpp-matched", "artifacts/peers/rust/release/tokio-matched", "artifacts/peers/librill_wire.so",
    "artifacts/peers/http.bin", "artifacts/peers/redis.bin",
    "scripts/ReceiveStudy.cs", "scripts/Placement.cs", "scripts/BlindOrder.cs", "benchmarks/peers/BorrowInput.patch"];
foreach (string name in profiles[..2])
{
    string peers = Path.Combine(stage, name, "artifacts/peers");
    foreach (var input in binary[4..7])
        if (Hash(input) != Hash(Path.Combine(peers, Path.GetFileName(input)))) throw new IOException(input);
    binary = [.. binary, Path.Combine(peers, "aot-speed/RillAot")];
}
var hashes = binary.Select(Hash).ToArray();
if (hashes[^1] == hashes[^2]) throw new IOException("Identical server binaries");
var key = await Command("dotnet", Path.Combine(stage, "tools/BlindOrder.dll"));
var commitment = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key + "\n")));
Write("manifest.txt", $"revision={await Command("git", "rev-parse", "HEAD")} client={client} server={server}");
Write("manifest.txt", "gc=server aot=speed wheel=1 finish=1 reuse=1 policy=SCHED_OTHER warm=2 seconds=4 rounds=4");
Write("manifest.txt", $"assignment_sha256={commitment}");
Write("manifest.txt", await Command("uname", "-srmo"));
Write("manifest.txt", await Command("lscpu", "-e=CPU,CORE,SOCKET,CACHE"));
foreach (string line in (await Command("env", "LC_ALL=C", "lscpu")).Split('\n'))
    if (line.StartsWith("Model name:") || line.StartsWith("Thread(s) per core:")) Write("manifest.txt", line.TrimEnd());
if (File.Exists("/sys/fs/cgroup/cpu.max")) Write("manifest.txt", File.ReadAllText("/sys/fs/cgroup/cpu.max").Trim());
Write("manifest.txt", await Command("dotnet", "--version"));
for (int i = 0; i < binary.Length; ++i)
    Write("manifest.txt", $"{hashes[i]}  {Path.GetRelativePath(i >= binary.Length - 2 ? stage : ".", binary[i])}");
foreach (string table in new[] { "pressure", "network", "resident" })
    Write(table + ".csv", "profile,mode," + await Command("dotnet", driver, table, "header"));
Write("placement.csv", "profile,mode,run,client0,client1,server0,server1,pins_per_side");
Write("tcp.csv", "profile,mode,run,sockets,updates,sent,received,resent,requests,replies,segments_out,segments_in,retransmits,window_us,buffer_us");
Write("lanes.csv", "profile,mode,run,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,slack_ns,extra_ns,work_ns");

// One launch command, one control binary, no A/B labels in either process.
for (int run = 1; run <= 16; ++run) await Trial("blind", "high", run);
Write("manifest.txt", Hash(Path.Combine(output, "pressure.csv")) + "  blind pressure prefix");
Write("key.txt", key);
// A balanced four-period order. Each server follows each other server once
// within a workload across the four rounds.
int[] sequence = [0, 1, 3, 2];
for (int run = 1; run <= 4; ++run)
    for (int i = 0; i < modes.Length; ++i)
    {
        int j = (i + 3 * (run - 1)) % modes.Length;
        foreach (int offset in sequence) await Trial(profiles[(offset + run - 1 + j) % 4], modes[j], run);
    }
if (!binary.Select(Hash).SequenceEqual(hashes)) throw new IOException("A measured file changed");
foreach (string file in Directory.GetFiles(output, "*.csv").Order())
    Write("manifest.txt", $"{Hash(file)}  {Path.GetFileName(file)}");

void Write(string file, string value) => File.AppendAllText(Path.Combine(output, file), value + "\n");
static string Hash(string path)
{
    using var file = File.OpenRead(path);
    return Convert.ToHexStringLower(SHA256.HashData(file));
}

static async Task<string> Command(string program, params string[] args)
{
    var start = new ProcessStartInfo(program) { RedirectStandardOutput = true };
    foreach (var arg in args) start.ArgumentList.Add(arg);
    using var process = Process.Start(start)!;
    string text = await process.StandardOutput.ReadToEndAsync();
    await process.WaitForExitAsync();
    if (process.ExitCode != 0) throw new IOException(program + " failed");
    return text.TrimEnd();
}

async Task Trial(string profile, string mode, int run)
{
    string kind = mode switch { "idle" => "resident", "http" or "redis" => "network", _ => "pressure" };
    string engine = profile switch { "tokio" => "match-tokio", "cpp" => "match-cpp", _ => Rill };
    int rate = mode.StartsWith("high") ? 315000 : mode.StartsWith("low") ? 150000 : 0;
    string id = $"{profile},{mode},{run}";
    Console.WriteLine("Trial " + id);
    var start = new ProcessStartInfo("chrt")
    {
        WorkingDirectory = engine == Rill ? Path.Combine(stage, profile == "blind" ? "control" : profile) : Environment.CurrentDirectory,
        RedirectStandardOutput = true, RedirectStandardError = true
    };
    string[] workload = kind switch
    {
        "network" => ["network", engine, mode, "2", "4", "2", run.ToString()],
        "resident" => ["runtime", engine, "resident-timed", "2", "1", "1", run.ToString()],
        _ => ["pressure", engine, "4096", "4", "2", run.ToString(), "2", "2", "16", rate == 0 ? "1" : "16",
              "buffer", rate.ToString(), .. rate == 0 ? Array.Empty<string>() : new[] { "pooled-sleep" }]
    };
    foreach (var arg in new[] { "--other", "0", "taskset", "-c", client, "dotnet", driver }.Concat(workload))
        start.ArgumentList.Add(arg);
    var env = start.Environment;
    foreach (string name in env.Keys.Where(k=>k.StartsWith("RILL_") || k is "DOTNET_PROCESSOR_COUNT" or
        "DOTNET_gcServer" or "COMPlus_gcServer" or "WIRE_TIMESTAMPS").ToArray()) env.Remove(name);
    env["RILL_SERVER_CPUS"] = server;
    env["RILL_GC"] = "server";
    env["RILL_GC_REPORT"] = env["RILL_AOT_FINISH_BATCH"] = "1";
    env["RILL_GROUP_SLOTS"] = "0";
    if (kind == "pressure")
    {
        env["RILL_WS_SENDER_CPUS"] = client;
        env["RILL_WS_WORKER_CPUS"] = server;
        env["RILL_WS_ORDER"] = "paired";
        env["RILL_WS_COMPLETIONS"] = "fifo";
        env["RILL_WS_IDLE_MS"] = "3000";
        env["RILL_WS_TCPINFO"] = "1";
        if (rate > 0)
            env["RILL_WS_PACED_WARMUP"] = env["RILL_WS_TIMER_SLACK_NS"] = env["RILL_WS_LANES"] = "1";
        if (mode.EndsWith("-loaded")) env["RILL_WS_CLIENT_WORK_NS"] = "1000";
    }
    using var p = Process.Start(start)!;
    var outputTask = p.StandardOutput.ReadToEndAsync();
    var logTask = p.StandardError.ReadToEndAsync();
    if (kind != "resident")
    {
        await Task.Delay(1000);
        if (!p.HasExited)
        {
            try
            {
                string row = await Command("dotnet", placement, "split", p.Id.ToString(), client, server,
                    kind == "pressure" ? "ws" : "network");
                Write("placement.csv", id + "," + row);
            }
            catch
            {
                await p.WaitForExitAsync();
                Console.Error.WriteLine(await logTask);
                throw;
            }
        }
    }
    await p.WaitForExitAsync();
    var log = (await logTask).TrimEnd().Split('\n');
    var rows = (await outputTask).TrimEnd().Split('\n');
    if (p.ExitCode != 0 || rows[0].Length == 0 || kind != "resident" && rows.Length != 1 ||
        engine == Rill && (!log.Contains("RillAot GC=server processors=2") ||
            !log.Contains("RillAot finish=True timers=HierarchicalWheel")))
        throw new IOException(id + "\n" + string.Join('\n', log));
    foreach (string row in rows) Write(kind + ".csv", $"{profile},{mode},{row}");
    if (kind != "pressure") return;
    Write("tcp.csv", id + "," + log.Single(s=>s.StartsWith("TCPINFO,"))[8..]);
    if (rate == 0) return;
    if (!log.Contains($"PRIMED,{rate/8}")) throw new IOException("Missing warmup");
    for (int lane = 0; lane < 2; ++lane)
    {
        string data = log.Single(s=>s.StartsWith($"LANE,{lane},"))[5..];
        string[]? work = log.SingleOrDefault(s=>s.StartsWith($"WORK,{lane},"))?.Split(',');
        string slack = log.Single(s=>s.StartsWith($"SLACK,{lane},")).Split(',')[3];
        Write("lanes.csv", $"{id},{data},{slack},{work?[3] ?? "0"},{work?[4] ?? "0"}");
    }
}
