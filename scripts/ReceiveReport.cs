#:property PublishAot=false
#:property UseSharedCompilation=false
// Offline validator. Only the recorded, comma-free tables from ReceiveStudy.cs are accepted.
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["--replay", var replay])
{
    Replay(replay);
    return;
}
if (args is not [var dir]) throw new ArgumentException("Expected one result directory");
string FileIn(string name) => Path.Combine(dir, name);
var manifest = File.ReadAllLines(FileIn("manifest.txt"));
var source = Regex.Match(manifest[0], @"^revision=([a-f0-9]{40}) client=(\d+),(\d+) server=(\d+),(\d+)$");
Check(source.Success);
var cpus = source.Groups.Values.Skip(2).Select(g=>int.Parse(g.Value)).ToArray();
Check(cpus.Distinct().Count() == 4);
Check(manifest[1] == "gc=server aot=speed wheel=1 finish=1 reuse=1 policy=SCHED_OTHER warm=2 seconds=4 rounds=4");
string Binary(string name) => manifest.Single(l=>l.EndsWith("  " + name, StringComparison.Ordinal))[..64];
Check(Binary("control/artifacts/peers/aot-speed/RillAot") != Binary("borrow/artifacts/peers/aot-speed/RillAot"));

static string Digest(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
var key = File.ReadAllText(FileIn("key.txt"));
Check(manifest[2] == "assignment_sha256=" + Digest(key));
Check(Regex.IsMatch(key, @"^[0-9a-f]{32}\n[AB]{8}\n\z"));
string order = key.Split('\n')[1];
Check(order.Count(c=>c == 'A') == 4);
var ws = Load("pressure");
var net = Load("network");
var rss = Load("resident");
var masks = Load("placement");
var tcp = Load("tcp");
var lanes = Load("lanes");
Check(manifest.Contains(Digest(string.Join('\n', File.ReadLines(FileIn("pressure.csv")).Take(17)) + "\n") + "  blind pressure prefix"));

List<Row> Load(string name)
{
    string filename = name + ".csv";
    string text = File.ReadAllText(FileIn(filename));
    Check(manifest.Contains(Digest(text) + "  " + filename), filename);
    string[] lines = text.TrimEnd().Split('\n');
    string[] header = lines[0].Split(',');
    List<Row> rows = [];
    foreach (string line in lines.Skip(1))
    {
        string[] fields = line.Split(',');
        Check(fields.Length == header.Length, filename);
        rows.Add(new(header.Zip(fields).ToDictionary(p=>p.First, p=>p.Second)));
    }
    return rows;
}

// Check the order in each table, including the unchanged calibration pairs.
string[] profiles = ["control", "borrow", "tokio", "cpp"];
string[] modes = ["low", "high", "http", "low-loaded", "rolling", "redis", "high-loaded", "idle"];
List<(string Profile, string Mode, int Run)> plan = [];
for (int run = 1; run <= 16; run++) plan.Add(("blind", "high", run));
for (int run = 1; run <= 4; run++)
    for (int i = 0; i < modes.Length; i++)
    {
        int j = (i + 3 * (run - 1)) % modes.Length;
        foreach (int k in new[] { 0, 1, 3, 2 }) plan.Add((profiles[(run - 1 + j + k) % 4], modes[j], run));
    }
static bool Socket(string mode) => mode is not ("http" or "redis" or "idle");
static string Engine(string profile) => profile switch
{
    "tokio" => "match-tokio", "cpp" => "match-cpp", _ => "match-aot-speed-wheel"
};
var active = plan.Where(t=>t.Mode != "idle");
Check(masks.Select(x=>x.Id).SequenceEqual(active));
Check(ws.Select(x=>x.Id).SequenceEqual(plan.Where(t=>Socket(t.Mode))));
Check(net.Select(x=>x.Id).SequenceEqual(plan.Where(t=>t.Mode is "http" or "redis")));
Check(tcp.Select(x=>x.Id).SequenceEqual(ws.Select(x=>x.Id)));
Check(lanes.Select(x=>x.Id).SequenceEqual(ws.Where(t=>t.Mode != "rolling").SelectMany(t=>new[] {t.Id,t.Id})));
Check(rss.Select(x=>x.Id).SequenceEqual(plan.Where(t=>t.Mode == "idle").SelectMany(t=>Enumerable.Repeat(t,3))));
foreach (var row in masks)
{
    Check(new[] {row["client0"],row["client1"],row["server0"],row["server1"]}.SequenceEqual(cpus.Select(x=>(double)x)));
    Check(row["pins_per_side"] == (Socket(row.Mode) ? 2 : 0));
}
foreach (var row in rss.Concat(net))
{
    Check(row.Text("runtime") == Engine(row.Profile) && row["workers"] == 2);
    if (row.Mode == "idle")
    {
        Check(row["idle_ms"] == 300000 && row["rss_KiB"] >= row["pss_KiB"] &&
            row["pss_KiB"] >= row["private_KiB"] && row["private_KiB"] > 0);
        continue;
    }
    bool http = row.Mode == "http";
    Check(row.Text("work") == row.Mode && row["clients"] == (http ? 8 : 24) && row["seconds"] >= 4 && row["warm_s"] == 2);
    Check(row["operations"] > 0 && row["operations"] % (http ? 1 : 16) == 0 && row["p99_us"] > 0);
    Check(row["rss_end_MiB"] > 0 && row["slowest_client_ops"] > 0 && row["slowest_client_ops"] <= row["fastest_client_ops"]);
    Check(Near(row["ops_s"], row["operations"]/row["seconds"]));
    Check(Near(row["cpu_us_op"], row["cpu_s"]*1e6/row["operations"]));
    Check(Near(row["client_us_op"], row["client_cpu_s"]*1e6/row["operations"]));
    if (http) Check(Near(row["body_gbps"], row["ops_s"]*1048576*8e-9));
}
foreach (var group in rss.GroupBy(r=>r.Id))
    Check(group.Select(x=>x["connections"]).SequenceEqual([1,1024,4096]));

foreach (var (t,info) in ws.Zip(tcp))
{
    double n = t["updates"];
    Check(t.Text("engine") == Engine(t.Profile) && t["clients"] == 4096 && t["expired"] == 4 && t["idle_ms"] == 3000);
    Check(t["workers"] == 2 && t["senders"] == 2 && t["window"] == 16 && t.Text("ordering") == "paired");
    Check(t.Text("masks") == "buffer" && t.Text("completions") == "fifo");
    Check(t["least"] > 0 && t["least"]*4092 <= n && t["most"]*4092 >= n);
    Check(t["seconds"] >= 4 && t["p99_us"] > 0 && t["rss_after_MiB"] > 0 && Near(t["updates_s"],n/t["seconds"]));
    Check(Near(t["cpu_s"]*1e6/n,t.Cpu) && Near(t["client_cores"]*t["seconds"]*1e6/n,t.Client));
    Check(info["sockets"] == 4092 && info["updates"] == n && info["sent"] == 22*n && info["received"] == 18*n);
    if (t.Mode == "rolling")
    {
        Check(t["rate"] == 0 && t["refill"] == 1 && t.Text("pacing") == "unpaced");
        continue;
    }
    Check(t["rate"] == (t.Mode.StartsWith("high") ? 315000 : 150000) && n == t["rate"]*4);
    Check(t["refill"] == 16 && t.Text("pacing") == "pooled-sleep");
    Check(t["verified_by_end"] <= t["dispatch_by_end"] && t["dispatch_by_end"] <= n &&
        t["dispatch_by_end"] - t["verified_by_end"] <= 32);
    Check(t.P99 >= Math.Max(t["dispatch_p99_us"],t["p99_us"]));
    var pair = lanes.Where(l=>l.Id == t.Id).ToArray();
    Check(pair.Select(l=>l["lane"]).SequenceEqual([0,1]));
    foreach (var lane in pair)
    {
        double work = lane["work_ns"];
        Check(lane["updates"] > 0 && lane["cpu_ns"] > 0 && lane["slack_ns"] == 1 && work <= lane["cpu_ns"]);
        Check(lane["verified"] <= lane["dispatched"] && lane["dispatched"] <= lane["updates"] &&
            lane["dispatched"] - lane["verified"] <= 16);
        Check(lane["dispatch_misses"] <= lane["scheduled_misses"] && lane["scheduled_misses"] <= lane["updates"]);
        Check(lane["extra_ns"] == (t.Mode.EndsWith("-loaded") ? 1000 : 0));
        Check(lane["extra_ns"] == 0 ? work == 0 : work >= 1000*lane["updates"]);
    }
    Check(pair.Sum(l=>l["updates"]) == n && pair.Sum(l=>l["dispatched"]) == t["dispatch_by_end"] &&
        pair.Sum(l=>l["verified"]) == t["verified_by_end"] && pair.Sum(l=>l["dispatch_misses"]) == t["dispatch_miss_500us"] &&
        pair.Sum(l=>l["scheduled_misses"]) == t["scheduled_miss_500us"]);
    t.Busiest = pair.Max(l=>l["cpu_ns"])*1e-7/t["seconds"];
    t.Work = pair.Sum(l=>l["work_ns"])/n/1000;
}

// Decode only after checking the sealed prefix, assignment and raw measurements.
var md = new StringBuilder();
void Line(string text = "") => md.Append(text).Append('\n');
Line("# Worker receive storage on separate CPU pairs");
Line();
Line($"Source `{source.Groups[1].Value}`. Linux loopback. Client CPUs {cpus[0]} and {cpus[1]}, server CPUs {cpus[2]} and {cpus[3]}. " +
    "See the [host and hashes](manifest.txt), [warm-up checks](placement.csv) and [order key](key.txt). " +
    "Control transfers an array into the slot on each fresh read. Borrow keeps a fully consumed first read on the worker.");
Line();
Line("## Blind check at 315K/s");
Line();
Line("Each consecutive pair ran the same control binary. Relative differences use the pair mean. " +
    "The budgets are 1% for verified rate, 3% for server CPU, 10% for scheduled p99 and one percentage point for the late fraction.");
Line();
Line("| Pair | Order | Rate Δ % | CPU Δ % | Scheduled p99 Δ % | Late Δ pp | Within limits |");
Line("|---:|:---:|---:|---:|---:|---:|:---:|");
int stable = 0;
for (int i = 0; i < order.Length; ++i)
{
    var a = ws[2*i];
    var b = ws[2*i+1];
    double rate = Delta(a.Rate, b.Rate), cpu = Delta(a.Cpu,b.Cpu), p99 = Delta(a.P99,b.P99), late = Math.Abs(a.Late-b.Late);
    bool ok = rate <= 1 && cpu <= 3 && p99 <= 10 && late <= 1;
    if (ok) stable++;
    Line($"| {i+1} | {(order[i] == 'A' ? "AB" : "BA")} | {rate:F2} | {cpu:F2} | {p99:F2} | {late:F3} | {(ok ? "yes" : "no")} |");
}
int delivered = ws.Take(16).Count(t=>t.Rate >= .99*315);
Line();
Line($"{stable}/8 pairs met all budgets. {delivered}/16 trials verified at least 99% of the offer by cutoff. " +
    (stable == 8 && delivered == 16 ? "Calibration passed." : "**Calibration failed. Treat the comparisons as diagnostic.**"));

foreach (var mode in new[] { "high", "high-loaded", "low", "low-loaded", "rolling" })
{
    bool rolling = mode == "rolling";
    string offer = rolling ? "Continuous, refill one credit" : mode.StartsWith("high") ? "315K/s" : "150K/s";
    Line();
    Line("## " + offer + (mode.EndsWith("-loaded") ? " with extra client work" : ""));
    Line();
    Line("Medians of four processes with 4,096 WebSockets. " +
        (rolling ? "Latency starts at dispatch. No arrival schedule applies." :
        "Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. " +
        "Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. " +
        "A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial."));
    Line();
    Line("| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | " +
        (rolling ? "Dispatch to reply p99 µs |" : "Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |"));
    Line(rolling ? "|---|---:|---:|---:|---:|---:|---:|" : "|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
    foreach (var profile in profiles)
    {
        var rows = ws.Where(t=>t.Mode == mode && t.Profile == profile).ToArray();
        double M(Func<Row,double> f) => Median(rows,f);
        string pass = mode.StartsWith("high") ? rows.Count(t=>t.Rate > 300 && t.Cpu < 4.5 && t.P99 < 500).ToString() : "—";
        Line($"| {profile} | {M(t=>t.Rate):F3} | {M(t=>t["server_cores"]):F2} | {M(t=>t.Cpu):F3} | {M(t=>t.Kernel):F3} | {M(t=>t.Client):F3} | " +
            (rolling ? $"{M(t=>t["p99_us"]):F1} |" :
            $"{M(t=>t.Work):F3} | {M(t=>t.Busiest):F1} | {M(t=>t["dispatch_p99_us"]):F1} | {M(t=>t["p99_us"]):F1} | " +
            $"{M(t=>t.P99):F1} | {M(t=>t.Late):F4} | {pass} |"));
    }
}
Line();
Line("## Within-round comparisons");
Line();
Line("How often borrow used less server CPU, used less combined CPU, verified more updates or lowered p99. " +
    "Ties are excluded. P99 starts at intended arrival for paced trials and dispatch for continuous traffic.");
Line();
Line("| Workload | Server CPU /4 | Total CPU /4 | Rate /4 | p99 /4 |");
Line("|---|---:|---:|---:|---:|");
foreach (var mode in modes.Where(Socket))
{
    Row[] Series(string profile) => ws.Where(t=>t.Mode == mode && t.Profile == profile).ToArray();
    var pairs = Series("control").Zip(Series("borrow")).ToArray();
    int Lower(Func<Row,double> metric) => pairs.Count(p=>metric(p.Second) < metric(p.First));
    Line($"| {mode} | {Lower(t=>t.Cpu)} | {Lower(t=>t.Cpu+t.Client)} | {Lower(t=>-t.Rate)} | {Lower(t=>t.P99)} |");
}
Line();
Line("## HTTP, Redis and resident memory");
Line();
Line("Medians of four. Eight clients verify 1 MiB bodies. Twenty-four Redis clients each verify pipelines of 16 GETs. " +
    "Balance is the slowest client’s progress as a percentage of the fastest. The last two columns show server memory at 4,096 idle, timed WebSockets.");
Line();
Line("| Server | HTTP Gbit/s | Server µs/body | Client µs/body | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Balance % | RSS MiB | PSS MiB |");
Line("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
foreach (string profile in profiles)
{
    double N(string mode, Func<Row,double> f) => Median(net.Where(t=>t.Profile == profile && t.Mode == mode), f);
    double Idle(string field) => Median(rss.Where(t=>t.Profile == profile && t["connections"] == 4096), t=>t[field]/1024);
    static double Balance(Row r) => 100*r["slowest_client_ops"]/r["fastest_client_ops"];
    Line($"| {profile} | {N("http",t=>t["body_gbps"]):F2} | {N("http",t=>t["cpu_us_op"]):F2} | " +
        $"{N("http",t=>t["client_us_op"]):F2} | {N("http",Balance):F1} | {N("redis",t=>t["ops_s"])/1e6:F3} | " +
        $"{N("redis",t=>t["cpu_us_op"])*1000:F1} | {N("redis",t=>t["client_us_op"])*1000:F1} | " +
        $"{N("redis",Balance):F1} | {Idle("rss_KiB"):F2} | {Idle("pss_KiB"):F2} |");
}
Line();
Line("Raw [pressure](pressure.csv), [sender](lanes.csv), [TCP](tcp.csv), [HTTP and Redis](network.csv) and [memory](resident.csv) records.");
File.WriteAllText(FileIn("summary.md"), md.ToString());
Console.WriteLine($"Checked {plan.Count} trials in {dir}. Stable pairs {stable}/8. Delivery {delivered}/16.");

static void Replay(string path)
{
    string[] manifest = File.ReadAllLines(Path.Combine(path, "manifest.txt"));
    foreach (var name in new[] { "input.csv", "code.txt" })
        Check(manifest.Contains(Digest(File.ReadAllText(Path.Combine(path, name))) + "  " + name));
    string[] rows = File.ReadAllLines(Path.Combine(path, "input.csv"));
    Check(rows.Length == 145 && rows[0] == "runtime,profile,run,mode,turns,ns,allocated_B,checksum");
    Dictionary<(string Runtime,string Mode,string Profile),List<double>> samples = [];
    int index = 1;
    string[] runtimes = ["jit", "aot"], modes = ["Whole", "Split", "Compact"];
    foreach (string runtime in runtimes)
        for (int run = 1; run <= 12; ++run)
            foreach (string profile in run % 2 == 1 ? new[] { "control", "borrow" } : new[] { "borrow", "control" })
                foreach (string mode in modes)
                {
                    var row = rows[index++].Split(',');
                    Check(row.Length == 8 && row[0] == runtime && row[1] == profile &&
                        int.Parse(row[2]) == run && row[3] == mode);
                    long elapsed = long.Parse(row[5]);
                    const int Turns = 4096 * 256;
                    Check(elapsed > 0 && int.Parse(row[4]) == Turns && row[6] == "0" && long.Parse(row[7]) == Turns*255L);
                    var key = (runtime, mode, profile);
                    if (!samples.ContainsKey(key)) samples[key] = [];
                    samples[key].Add((double)elapsed/Turns);
                }
    var output = new StringBuilder();
    output.Append("# Input storage replay\n\n");
    output.Append("Median nanoseconds per visit across 12 fresh processes per build and runtime. " +
        "All 144 measured intervals passed the checksum and reported zero bytes allocated on the executing thread. " +
        "Each visit touches one of 4,096 shuffled slots. This isolates buffer handling without sockets, parsing, replies or timers.\n\n");
    output.Append("| Runtime | Input | Control ns | Borrow ns | Borrow lower /12 |\n|---|---|---:|---:|---:|\n");
    static double Mid(List<double> times) => times.Order().Skip(5).Take(2).Average();
    foreach (var runtime in runtimes)
        foreach (var mode in modes)
        {
            var a = samples[(runtime,mode,"control")];
            var b = samples[(runtime,mode,"borrow")];
            int lower = a.Zip(b).Count(p=>p.Second < p.First);
            output.Append($"| {runtime} | {mode} | {Mid(a):F2} | {Mid(b):F2} | {lower} |\n");
        }
    output.Append("\n[Samples](input.csv) · [Builds](manifest.txt) · [Static calls in the TCP servers](code.txt)\n");
    File.WriteAllText(Path.Combine(path,"summary.md"), output.ToString());
}

static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? label = null)
{
    if (!condition) throw new InvalidDataException(label);
}
static bool Near(double a, double b) => Math.Abs(a-b) <= 1e-6*Math.Max(1,Math.Abs(a));
static double Delta(double a, double b) => a == b ? 0 : 200*Math.Abs(a-b)/(a+b);
static double Median(IEnumerable<Row> rows, Func<Row,double> f)
{
    double[] sorted = rows.Select(f).Order().ToArray();
    Check(sorted.Length == 4);
    return (sorted[1] + sorted[2])/2;
}
sealed class Row(Dictionary<string,string> data)
{
    public string Text(string field) => data[field];
    public double this[string field] => double.Parse(data[field], CultureInfo.InvariantCulture);
    public string Mode => data["mode"];
    public string Profile => data["profile"];
    public (string Profile, string Mode, int Run) Id => (Profile,Mode,int.Parse(data["run"]));
    public double Cpu => this["cpu_us_update"];
    public double Client => this["client_us_update"];
    public double Kernel => Cpu - this["server_user_s"]*1e6/this["updates"];
    public double Rate => Mode == "rolling" ? this["updates_s"]/1000 : this["verified_by_end"]/4000;
    public double P99 => this[Mode == "rolling" ? "p99_us" : "scheduled_p99_us"];
    public double Late => 100*this["scheduled_miss_500us"]/this["updates"];
    public double Busiest { get; set; }
    public double Work { get; set; }
}
