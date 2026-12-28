#:property PublishAot=false
#:property UseSharedCompilation=false
// Offline validator for one Windows runner. Comparisons never pair across hosts.
using System.Globalization;
using System.Text;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is not [var dir]) throw new ArgumentException("Expected one runner directory");
string[] manifest = File.ReadAllLines(Path.Combine(dir, "manifest.txt"));
string source = manifest[0].Split(' ')[0].Split('=')[1];
Check(source.Length == 40 && source.All(char.IsAsciiHexDigit) &&
    manifest[0].Contains("server_gc=1 tiered=0") && manifest.Length == 7 &&
    manifest.TakeLast(2).All(hash => hash.Length == 64 && hash.All(char.IsAsciiHexDigit)), "manifest");
var report = new StringBuilder();
void Line(string line = "") => report.Append(line).Append('\n');
static void Check(bool valid, string what)
{
    if (!valid) throw new InvalidDataException(what);
}
static double Median(IEnumerable<double> values)
{
    var a = values.Order().ToArray();
    return (a[(a.Length - 1) / 2] + a[a.Length / 2]) / 2;
}

IEnumerable<Row> Read(string name, string header, int expected)
{
    var lines = File.ReadAllLines(Path.Combine(dir, name + ".csv"));
    Check(lines.Length == expected + 1 && lines[0] == header, name);
    var labels = header.Split(',');
    for (int i = 1; i < lines.Length; ++i)
    {
        var fields = lines[i].Split(',');
        Check(fields.Length == labels.Length, $"{name} row {i}");
        var row = new Row(labels.Zip(fields).ToDictionary());
        foreach (var key in labels)
            if (key is not ("work" or "policy" or "client" or "server"))
                Check(double.IsFinite(row[key]) && row[key] >= 0, $"{name} row {i} {key}");
        yield return row;
    }
}

const int Frames = 65536, Page = 4096;
const string EchoHeader = "run,server,client,sockets,batch,frames,seconds,worker_ms,client_ms,p50_us,p99_us,p999_us," +
    "server_completions,server_batches,server_waits,server_notifications,server_registered_B,server_turns," +
    "client_completions,client_batches,client_waits,client_notifications,client_registered_B,server_rss_B,worker_alloc_B,client_alloc_B";
var echoes = Read("echo", EchoHeader, 144).ToArray();
string[] engines = ["iocp", "posted", "rio"];
string[] clients = ["iocp", "rio"];
(int Connections, int Batch)[] sizes = [(1, 16), (16, 16), (64, 1), (64, 16)];
int[] order = [0, 1, 5, 2, 4, 3];
int next = 0;
for (int run = 1; run <= 6; run++)
    for (int j = 0; j < sizes.Length; j++)
    {
        int index = (j + run - 1) % sizes.Length;
        var (count, batch) = sizes[index];
        foreach (int p in order)
        {
            int id = (p + run - 1 + index) % 6;
            var r = echoes[next++];
            Check(r["run"] == run && r.Server == engines[id / 2] && r.Client == clients[id % 2] &&
                r["sockets"] == count && r["batch"] == batch && r["frames"] == Frames && r["seconds"] > 0 &&
                r["p50_us"] <= r["p99_us"] && r["p99_us"] <= r["p999_us"] && r["server_rss_B"] > 0,
                $"echo identity or latency row {next}");
            foreach (var side in new[] { "server", "client" })
            {
                bool rio = r.Fields[side] == "rio";
                double completions = r[side + "_completions"], batches = r[side + "_batches"];
                double registered = r[side + "_registered_B"];
                Check(completions >= (side == "server" && r.Server == "iocp" ? Frames : 2 * Frames) &&
                    batches > 0 && batches <= completions && completions <= batches * batch &&
                    (rio ? registered % Page == 0 && registered >= 2 * Page && registered <= Page * (count + 1)
                         : registered == 0 && r[side + "_notifications"] == 0), $"echo {side} row {next}");
                if (side == "client" && rio) Check(registered == Page * (count + 1), "client registrations");
            }
        }
    }

Line("# Windows registered I/O comparison");
Line();
Line($"[Source](https://github.com/davidfowl/rill/commit/{source}) · [Host and binary hashes](manifest.txt) · [Raw echo samples](echo.csv)");
Line();
Line($"Each row summarizes six trials. All {echoes.Length * Frames:N0} measured 64-byte echoes were verified. " +
    "CPU is µs per echo on the issuing threads. Latency is the median of each run’s p99 in µs. " +
    "RSS is the child process working set at the end. Registered KiB counts ranges passed to Winsock.");
Line();
Line("| Sockets | Batch | Server | Client | K/s | Worker CPU | Client CPU | p99 | Server MiB | Server reg KiB | Client reg KiB |");
Line("|---:|---:|---|---|---:|---:|---:|---:|---:|---:|---:|");
foreach (var (n, batch) in sizes)
    foreach (string client in clients)
        foreach (string server in engines)
        {
            var rows = echoes.Where(r => r["sockets"] == n && r["batch"] == batch && r.Server == server && r.Client == client);
            double M(string key) => Median(rows.Select(r => r[key]));
            Line($"| {n} | {batch} | {server} | {client} | {Median(rows.Select(r => r.Rate))/1000:F1} | " +
                $"{M("worker_ms")*1000/Frames:F2} | {M("client_ms")*1000/Frames:F2} | {M("p99_us"):F1} | " +
                $"{M("server_rss_B")/1048576:F2} | {M("server_registered_B")/1024:F0} | {M("client_registered_B")/1024:F0} |");
        }

Line();
Line("## Matched changes");
Line();
Line("Each row changes only the indicated endpoint. Positive rate changes and negative CPU or latency changes favor RIO. " +
    "CPU combines the two measured threads. Each percentage is the median of six within-round ratios.");
Line();
Line("| Sockets | Batch | Change | Other endpoint | Rate Δ % | Higher rate /6 | CPU Δ % | p99 Δ % |");
Line("|---:|---:|---|---|---:|---:|---:|---:|");
foreach (var (n, batch) in sizes)
{
    var group = echoes.Where(r => r["sockets"] == n && r["batch"] == batch);
    foreach (string client in clients)
        foreach (string server in new[] { "iocp", "posted" })
            Pair("server " + server + " → rio", client, group.Where(r => r.Client == client && r.Server == server),
                group.Where(r => r.Client == client && r.Server == "rio"));
    foreach (string server in engines)
        Pair("client iocp → rio", server, group.Where(r => r.Server == server && r.Client == "iocp"),
            group.Where(r => r.Server == server && r.Client == "rio"));

    void Pair(string label, string other, IEnumerable<Row> control, IEnumerable<Row> candidate)
    {
        var pairs = control.Zip(candidate).ToArray();
        Check(pairs.Length == 6 && pairs.All(p => p.First["run"] == p.Second["run"]), "pair order");
        double Delta(Func<Row,double> metric) =>
            Median(pairs.Select(p => 100 * (metric(p.Second) / metric(p.First) - 1)));
        Line($"| {n} | {batch} | {label} | {other} | {Delta(r => r.Rate):F1} | " +
            $"{pairs.Count(p => p.Second.Rate > p.First.Rate)} | {Delta(r => r["worker_ms"] + r["client_ms"]):F1} | " +
            $"{Delta(r => r["p99_us"]):F1} |");
    }
}

Line();
Line("## Completion behavior");
Line();
Line("Medians at 64 sockets with a batch limit of 16. A wait is a port call, including immediate returns. " +
    "Completions/batch excludes empty polls. Allocation totals cover six measured intervals on each issuing thread.");
Line();
Line("| Server | Client | Server completions/batch | Client completions/batch | Server waits | Client waits | Server notify | Client notify | Worker alloc B | Client alloc B |");
Line("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|");
foreach (var g in echoes.Where(r => r["sockets"] == 64 && r["batch"] == 16).GroupBy(r => (r.Server, r.Client)))
{
    double B(string side) => Median(g.Select(r => r[side + "_completions"] / r[side + "_batches"]));
    double M(string k) => Median(g.Select(r => r[k]));
    Line($"| {g.Key.Server} | {g.Key.Client} | {B("server"):F2} | {B("client"):F2} | " +
        $"{M("server_waits"):F1} | {M("client_waits"):F1} | {M("server_notifications"):F1} | {M("client_notifications"):F1} | " +
        $"{g.Sum(r => r["worker_alloc_B"])} | {g.Sum(r => r["client_alloc_B"])} |");
}

Line();
Line("## Idle TCP");
Line();
Line("One sample per server. All 4,096 receive requests were pending at the snapshot. Working set includes runtime startup.");
Line();
Line("| Server | Initial MiB | 4,096 idle MiB | Registered KiB |");
Line("|---|---:|---:|---:|");
foreach (string engine in clients)
{
    var idle = Read($"idle-{engine}", "server,sockets,initial_rss_B,server_rss_B,registered_B", 1).Single();
    Check(idle.Server == engine && idle["sockets"] == 4096 && idle["registered_B"] == (engine == "rio" ? 4096 * 64 : 0) &&
        idle["initial_rss_B"] > 0 && idle["server_rss_B"] > 0, "idle measurement");
    Line($"| [{engine}](idle-{engine}.csv) | {idle["initial_rss_B"]/1048576:F2} | {idle["server_rss_B"]/1048576:F2} | " +
        $"{idle["registered_B"]/1024} |");
}

const string AppHeader = "run,work,policy,workers,clients,seconds,operations,ops_s,body_gbps,p50_us,p99_us,p999_us," +
    "max_us,miss_50ms,cpu_s,cpu_cores,cpu_us_op,alloc_B_op,gen0,rss_ready_MiB,rss_end_MiB,rss_high_MiB,heap_end_MiB," +
    "turns,polls,rearms,steals,blocked,rx_bytes,tx_bytes,slowest_client_ops,fastest_client_ops";
var apps = new List<(string Engine, string Work, Row Row)>();
foreach (string engine in clients)
    for (int pair = 1; pair <= 4; pair++)
    {
        var rows = Read($"app-{pair}-{engine}", AppHeader, 3).ToArray();
        foreach (var (row, work) in rows.Zip(new[] { "redis", "http", "ws" }))
        {
            var (peers, rx, tx) = work switch
            {
                "redis" => (24, 22, 71),
                "http" => (8, 41, 1048660),
                _ => (1024, 22, 18)
            };
            var ops = row["operations"];
            Check(row.Fields["work"] == work && row.Fields["policy"] == "Balanced" && row["workers"] == 2 &&
                row["clients"] == peers && row["slowest_client_ops"] > 0 && ops > 0 && row["seconds"] >= (work == "ws" ? 4 : 3) &&
                (work != "ws" || ops == 4 * 20 * 128) && (work != "redis" || ops % 16 == 0) &&
                row["rx_bytes"] == rx * ops && row["tx_bytes"] == tx * ops &&
                Math.Abs(row["ops_s"] - ops / row["seconds"]) < 0.001, $"{engine} {pair} {work} accounting");
            apps.Add((engine, work, row));
        }
    }
Line();
Line("## Applications");
Line();
Line("Four runs per row with a fixed client. CPU and allocation are for the server process per operation. " +
    "Redis p99 covers a pipeline of 16 GETs, HTTP one 1 MiB body and WebSocket one update from its scheduled tick. " +
    "HTTP reports body goodput. Gen 0 is the sum of collections in measured intervals.");
Line();
Line("| Work | Server | Ops/s | Gbit/s | CPU µs | p99 µs | Alloc B | Gen 0 | End MiB |");
Line("|---|---|---:|---:|---:|---:|---:|---:|---:|");
foreach (var work in new[] { "redis", "http", "ws" })
    foreach (var engine in clients)
    {
        var rows = apps.Where(a => a.Work == work && a.Engine == engine).Select(a => a.Row);
        double M(string key) => Median(rows.Select(r => r[key]));
        Line($"| {work} | {engine} | {M("ops_s"):F0} | {M("body_gbps"):F4} | {M("cpu_us_op"):F3} | {M("p99_us"):F1} | " +
            $"{M("alloc_B_op"):F4} | {rows.Sum(r => r["gen0"])} | {M("rss_end_MiB"):F2} |");
    }

// Optional follow-up. Older runner directories have no size trials.
int sized = 0;
if (File.Exists(Path.Combine(dir, "size-1-iocp.csv")))
{
    (string Name, int Receive, int Bulk, int Warm)[] shapes = [("iocp", 0, 0, 0), ("r64", 64, 0, 0), ("r512", 512, 0, 0),
        ("b64k", 64, 65536, 0), ("r512-b64k", 512, 65536, 0), ("r512-b64k-warm", 512, 65536, 128)];
    var trials = new List<(string Shape, string Work, Row Row)>();
    foreach (var shape in shapes)
        for (int round = 1; round <= 4; round++)
        {
            bool rio = shape.Name != "iocp";
            var rows = Read($"size-{round}-{shape.Name}", AppHeader + (rio ? ",registered_B" : ""), 3).ToArray();
            foreach (var (row, work) in rows.Zip(new[] { "redis", "http", "ws" }))
            {
                var (peers, rx, tx) = work switch { "redis" => (24, 22, 71), "http" => (8, 41, 1048660), _ => (1024, 22, 18) };
                var ops = row["operations"];
                Check(row.Fields["work"] == work && row.Fields["policy"] == "Balanced" && row["workers"] == 2 &&
                    row["clients"] == peers && row["slowest_client_ops"] > 0 && ops > 0 && row["seconds"] >= (work == "ws" ? 4 : 3) &&
                    (work != "ws" || ops == 4 * 20 * 128) && (work != "redis" || ops % 16 == 0) &&
                    row["rx_bytes"] == rx * ops && row["tx_bytes"] == tx * ops &&
                    Math.Abs(row["ops_s"] - ops / row["seconds"]) < 0.001, $"size {shape.Name} {round} {work} accounting");
                if (rio)
                {
                    // Every socket holds one receive range and each of two workers rounds
                    // up to a page. A socket can also keep one send registration of each
                    // kind. Allow 64 sockets beyond the measured clients for setup.
                    double held = row["registered_B"], reads = Math.Ceiling(peers * shape.Receive / (double)Page) * Page;
                    int most = peers + 64;
                    Check(held % Page == 0 && held >= reads + 2.0 * shape.Warm * Page &&
                        held <= (Math.Ceiling(most * shape.Receive / (double)Page) + 2) * Page +
                            (2.0 * shape.Warm + most) * Page + (double)most * shape.Bulk,
                        $"size {shape.Name} {round} {work} registrations");
                }
                trials.Add((shape.Name, work, row));
                sized++;
            }
        }
    Line();
    Line("## Receive and send sizes");
    Line();
    Line("Medians of four rounds with a fixed client. The server order rotates and reverses between rounds. " +
        "A shape names the bytes each socket's receive holds, the size of registrations rented for output above one page " +
        "and the send pages each worker registers at startup. Turns, CPU and allocation are per operation. " +
        "Registered KiB is the high-water total across both workers after the measured interval.");
    Line();
    Line("| Work | Server | Receive B | Bulk send B | Warm sends | Ops/s | Gbit/s | CPU µs | p99 µs | Turns | Alloc B | Gen 0 | Registered KiB | End MiB |");
    Line("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
    foreach (var work in new[] { "redis", "http", "ws" })
        foreach (var shape in shapes)
        {
            var rows = trials.Where(a => a.Work == work && a.Shape == shape.Name).Select(a => a.Row).ToArray();
            double M(string key) => Median(rows.Select(r => r[key]));
            bool rio = shape.Name != "iocp";
            Line($"| {work} | {(rio ? "rio" : "iocp")} | {(rio ? shape.Receive : "—")} | {(rio ? shape.Bulk : "—")} | {(rio ? shape.Warm : "—")} | " +
                $"{M("ops_s"):F0} | {M("body_gbps"):F4} | {M("cpu_us_op"):F3} | {M("p99_us"):F1} | " +
                $"{Median(rows.Select(r => r["turns"] / r["operations"])):F2} | {M("alloc_B_op"):F4} | {rows.Sum(r => r["gen0"])} | " +
                $"{(rio ? (M("registered_B") / 1024).ToString("F0") : "0")} | {M("rss_end_MiB"):F2} |");
        }
    Line();
    Line("### Idle TCP by receive size");
    Line();
    Line("One sample per size with all 4,096 receives pending.");
    Line();
    Line("| Receive B | Initial MiB | 4,096 idle MiB | Registered KiB |");
    Line("|---:|---:|---:|---:|");
    foreach (int size in new[] { 512, 4096 })
    {
        var idle = Read($"idle-rio-{size}", "server,sockets,initial_rss_B,server_rss_B,registered_B", 1).Single();
        Check(idle.Server == "rio" && idle["sockets"] == 4096 && idle["registered_B"] == 4096 * size &&
            idle["initial_rss_B"] > 0 && idle["server_rss_B"] > 0, "idle size measurement");
        Line($"| [{size}](idle-rio-{size}.csv) | {idle["initial_rss_B"]/1048576:F2} | {idle["server_rss_B"]/1048576:F2} | " +
            $"{idle["registered_B"]/1024} |");
    }
}
File.WriteAllText(Path.Combine(dir, "summary.md"), report.ToString());
Console.WriteLine($"Verified {echoes.Length} echo trials, {apps.Count} application trials, {sized} size trials and two idle snapshots in {dir}");

record Row(Dictionary<string,string> Fields)
{
    public double this[string name] => double.Parse(Fields[name]);
    public string Server => Fields["server"];
    public string Client => Fields["client"];
    public double Rate => this["frames"] / this["seconds"];
}
