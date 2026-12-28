#:property PublishAot=false
#:property UseSharedCompilation=false
// Linux only. Inspect the actual task masks, including noncontiguous CPU lists.
// The benchmark launchers build this file once before starting any timed process.
using System.Diagnostics;
using System.Globalization;

if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("Linux /proc is required");
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
switch (args)
{
    case ["cpus", var count] when int.Parse(count) is 1 or 4:
        Console.WriteLine(string.Join(',', Mask("/proc/self").Take(int.Parse(count))));
        break;
    case ["check", var pid, var list, var profile, var mode]:
        Placement(int.Parse(pid), list, profile, mode);
        break;
    case ["split", var pid, var client, var server, var mode]:
        Split(int.Parse(pid), client, server, mode);
        break;
    case ["disjoint", var client, var send, var server, var work, var senders, var workers]:
        Verify(int.Parse(client), send, "Generator", int.Parse(senders), "RILL_WS_SENDER_CPUS");
        Verify(int.Parse(server), work, "Rill", int.Parse(workers), "RILL_WS_WORKER_CPUS");
        break;
    case ["slices", var parent, var log, var run, var ns]:
        Slices(int.Parse(parent), log, int.Parse(run), long.Parse(ns));
        break;
    default:
        throw new ArgumentException("Expected cpus, check, split, disjoint or slices");
}

static string Field(string path, string name)
{
    foreach (string line in File.ReadLines(path))
    {
        int colon = line.IndexOf(':');
        if (colon >= 0 && line[..colon].Trim() == name) return line[(colon + 1)..].Trim();
    }
    throw new InvalidDataException($"Missing {name} in {path}");
}

static IEnumerable<int> Mask(string task)
{
    foreach (string range in Field(task + "/status", "Cpus_allowed_list").Split(','))
    {
        string[] parts = range.Split('-');
        int first = int.Parse(parts[0]), last = int.Parse(parts[^1]);
        foreach (int cpu in Enumerable.Range(first, last - first + 1)) yield return cpu;
    }
}

static int? Child(int parent, string? executable = null)
{
    // The kernel need not expose /proc/<pid>/task/<tid>/children.
    var start = new ProcessStartInfo("pgrep") { RedirectStandardOutput = true };
    start.ArgumentList.Add("-P");
    start.ArgumentList.Add(parent.ToString());
    if (executable != null)
    {
        start.ArgumentList.Add("-x");
        start.ArgumentList.Add(executable);
    }
    using var child = Process.Start(start)!;
    string result = child.StandardOutput.ReadToEnd();
    child.WaitForExit();
    return child.ExitCode switch
    {
        0 => int.Parse(result), // Fails if the target has multiple children.
        1 => null,
        _ => throw new IOException("Could not identify the benchmark child")
    };
}

static IEnumerable<string> Tasks(int pid) => Directory.EnumerateDirectories($"/proc/{pid}/task");
static string Name(string task) => File.ReadAllText(task + "/comm").Trim();
static int Policy(string task) => int.Parse(Field(task + "/sched", "policy"));

static int? Pinned(int pid, int[] cpus, int policy, int perCpu, int? helpers = null)
{
    int[] counts = new int[cpus.Length];
    int first = 0;
    foreach (string task in Tasks(pid))
    {
        try
        {
            // Server GC heap threads can have the same mask as a worker.
            int[] allowed = Mask(task).Take(2).ToArray();
            if (allowed.Length != 1 || Name(task).StartsWith(".NET ", StringComparison.Ordinal))
            {
                if (helpers.HasValue && Policy(task) != helpers.Value)
                    throw new InvalidDataException("Unexpected Linux scheduling class on server helper");
                continue;
            }
            int lane = Array.IndexOf(cpus, allowed[0]);
            if (lane < 0 || Policy(task) != policy)
                throw new InvalidDataException($"Unexpected placement on CPU {allowed[0]}");
            counts[lane]++;
            if (lane == 0) first = int.Parse(Path.GetFileName(task));
        }
        catch (IOException) when (!Directory.Exists(task)) { } // A short-lived runtime helper exited.
    }
    return counts.All(n => n == perCpu) ? first : null;
}

static void Placement(int parent, string list, string profile, string mode)
{
    const int Normal = 0, Batch = 3;
    int[] cpus = list.Split(',').Select(int.Parse).ToArray();
    if (cpus.Length != 4 || cpus.Distinct().Count() != 4) throw new ArgumentException("Expected four CPUs");
    if (profile.Split('-') is not [var server, var client] ||
        server is not ("workers" or "batch" or "other") || client is not ("batch" or "other"))
        throw new ArgumentException("Unknown policy");
    int worker = server == "other" ? Normal : Batch, sender = client == "other" ? Normal : Batch;
    int main = server == "workers" ? Normal : worker;
    int count = mode switch { "http" => 2, "redis" => 6, "low" or "high" or "high-loaded" => 1,
        _ => throw new ArgumentException("Unknown workload") };
    long start = Stopwatch.GetTimestamp();
    do
    {
        if (Child(parent) is int child && Pinned(child, cpus, worker, 1, main) is int loop &&
            Pinned(parent, cpus, sender, count) is int generator)
        {
            Console.WriteLine($"{child} {loop} {generator} {worker} {sender} 4 {4 * count} {main}");
            return;
        }
        Thread.Sleep(50);
    } while (Stopwatch.GetElapsedTime(start).TotalSeconds < 5);
    throw new TimeoutException("Missing pinned workers or clients");
}

// The split study confines both processes, then pins the two WS lanes within each mask.
static void Split(int parent, string client, string server, string mode)
{
    int[] senders = client.Split(',').Select(int.Parse).ToArray();
    int[] workers = server.Split(',').Select(int.Parse).ToArray();
    if (senders.Length != 2 || workers.Length != 2 || senders.Union(workers).Count() != 4)
        throw new ArgumentException("Expected two disjoint CPU pairs");
    int child = Child(parent) ?? throw new IOException("Missing server");
    foreach (var (pid, cpus) in new[] { (parent, senders), (child, workers) })
    {
        if (!Mask($"/proc/{pid}").SequenceEqual(cpus.Order()) || Policy($"/proc/{pid}") != 0)
            throw new InvalidDataException($"Unexpected process mask or scheduling policy for {pid}");
        if (mode == "ws" && Pinned(pid, cpus, 0, 1, 0) == null)
            throw new InvalidDataException($"Missing pinned threads for {pid}");
    }
    Console.WriteLine($"{client},{server},{(mode == "ws" ? 2 : 0)}");
}

static void Verify(int pid, string mask, string prefix, int count, string variable)
{
    int[] cpus = mask.Split(',').Select(int.Parse).ToArray();
    string? pins = Environment.GetEnvironmentVariable(variable);
    bool pinned = !string.IsNullOrEmpty(pins);
    if ((pinned && (pins != mask || cpus.Length != count)) || !Mask($"/proc/{pid}").SequenceEqual(cpus.Order()))
        throw new InvalidDataException("Unexpected process mask");
    var missing = Enumerable.Range(0, count).ToDictionary(i => $"{prefix} {i}");
    foreach (string task in Tasks(pid))
    {
        try
        {
            string name = Name(task);
            if (!missing.TryGetValue(name, out int index)) continue;
            if (!Mask(task).SequenceEqual(pinned ? [cpus[index]] : cpus.Order().ToArray()))
                throw new InvalidDataException($"Unexpected mask on {name}");
            missing.Remove(name);
        }
        catch (IOException) when (!Directory.Exists(task)) { }
    }
    if (missing.Count != 0) throw new IOException("Missing " + string.Join(", ", missing.Keys));
}

static void Slices(int parent, string log, int run, long requested)
{
    long start = Stopwatch.GetTimestamp();
    while (!File.Exists(log) || File.ReadLines(log).Count(l => l.StartsWith("SLACK,")) != 4)
    {
        if (Stopwatch.GetElapsedTime(start).TotalSeconds >= 5) throw new TimeoutException("Warm-up did not start");
        Thread.Sleep(25);
    }
    int child = Child(parent, "RillAot") ?? throw new IOException("Missing RillAot");
    foreach (var (pid, prefix) in new[] { (parent, "Generator"), (child, "Rill") })
    {
        var missing = Enumerable.Range(0, 4).ToDictionary(i => $"{prefix} {i}");
        foreach (string task in Tasks(pid))
        {
            string name = Name(task);
            if (!missing.Remove(name, out int lane)) continue;
            long slice = long.Parse(Field(task + "/sched", "se.slice"));
            if (!Mask(task).SequenceEqual([lane]) || Policy(task) != 3 || (requested != 0 && requested != slice))
                throw new InvalidDataException($"Unexpected placement or slice on {name}");
            Console.WriteLine($"{run},{name},{lane},3,{slice}");
        }
        if (missing.Count != 0) throw new IOException("Missing pinned threads");
    }
    if (File.ReadAllText(log).Contains("MEASURE ")) throw new IOException("Observation overlapped measurement");
}
