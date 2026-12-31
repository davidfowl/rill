using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace RaceDetector;

record Race(string Address, int Pid, Access Current, Access Previous);
record LockCycle(bool Stuck, int Pid, LockStep[] Steps);
record LockStep(int Thread, string ThreadName, Frame[] Holds, Frame[] Asks, bool Back);
record Access(bool Write, int Thread, string ThreadName, string Member, Frame[] Frames);
record Frame(string Module, int Token, int Offset, string Name, bool Framework);

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(Race)), JsonSerializable(typeof(LockCycle))]
sealed partial class ReportJson : JsonSerializerContext;

/// <summary>Follows the files that the detector writes, one for each process, and prints each race once.</summary>
sealed partial class Reports
{
    readonly string folder;
    readonly StreamWriter? json;
    readonly List<Regex> suppressions = [];
    readonly Dictionary<string, FileStream> files = [];
    readonly Dictionary<string, StringBuilder> partial = [];
    readonly HashSet<string> seen = []; // the same race in several processes
    readonly Symbols symbols = new();

    public int Count { get; private set; }
    public int Deadlocks { get; private set; }
    public bool Stuck { get; private set; }
    public int Suppressed { get; private set; }
    public bool Started => files.Count > 0;

    public Reports(string folder, string? suppressionFile, string? jsonFile)
    {
        this.folder = folder;
        if (jsonFile is not null) json = new StreamWriter(jsonFile) { AutoFlush = true };
        if (suppressionFile is null) return;
        foreach (string line in File.ReadLines(suppressionFile))
        {
            string pattern = line.Split('#')[0].Trim();
            if (pattern.Length > 0) suppressions.Add(new Regex("^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$"));
        }
    }

    public void Read()
    {
        foreach (string path in Directory.EnumerateFiles(folder))
        {
            if (!files.TryGetValue(path, out var file))
            {
                files[path] = file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                partial[path] = new StringBuilder();
            }
            using var reader = new StreamReader(file, Encoding.UTF8, leaveOpen: true);
            var text = partial[path].Append(reader.ReadToEnd());
            string all = text.ToString();
            int end = all.LastIndexOf('\n') + 1;
            if (end == 0) continue;
            text.Remove(0, end);
            foreach (string line in all[..end].Split('\n', StringSplitOptions.RemoveEmptyEntries)) Print(line);
        }
    }

    void Print(string line)
    {
        if (line[0] == '#') // --verbose
        {
            Console.Error.WriteLine($"race: {line[1..]}");
            return;
        }
        json?.WriteLine(line);
        if (line.StartsWith("{\"stuck\""))
        {
            Print(JsonSerializer.Deserialize(line, ReportJson.Default.LockCycle)!);
            return;
        }
        var race = JsonSerializer.Deserialize(line, ReportJson.Default.Race)!;
        string now = Describe(race.Current, "", out string first), before = Describe(race.Previous, "Previous ", out string second);
        if (!seen.Add(string.CompareOrdinal(first, second) < 0 ? first + second : second + first)) return;
        if (IsSuppressed(race.Current.Frames.Concat(race.Previous.Frames))) return;
        Count++;
        Console.Error.Write($"==================\nWARNING: DATA RACE\n{now}\n{before}==================\n");
    }

    bool IsSuppressed(IEnumerable<Frame> frames)
    {
        if (!frames.Any(f => suppressions.Any(s => s.IsMatch(f.Name) || s.IsMatch(Pretty(f.Name))))) return false;
        Suppressed++;
        return true;
    }

    void Print(LockCycle cycle)
    {
        var text = new StringBuilder("==================\n");
        text.Append(cycle.Stuck ? "DEADLOCK: these threads are waiting for each other\n"
            : "WARNING: POSSIBLE DEADLOCK: threads take the same locks in different orders\n");
        var places = new List<string>();
        for (int i = 0; i < cycle.Steps.Length; i++)
        {
            var step = cycle.Steps[i];
            string name = step.ThreadName.Length > 0 ? $" ({step.ThreadName})" : "";
            text.Append($"Thread {step.Thread}{name} took lock {(char)('A' + i)}:\n");
            string holds = Append(text, step.Holds);
            string next = $"lock {(char)('A' + (i + 1) % cycle.Steps.Length)}";
            text.Append(step.Back ? $"and calls Monitor.Wait on {next}, which it needs back to go on:\n"
                : cycle.Stuck ? $"and is waiting for {next}:\n" : $"and then {next}:\n");
            places.Add(holds + " " + Append(text, step.Asks));
            if (i + 1 < cycle.Steps.Length) text.Append('\n');
        }
        text.Append("==================\n");
        string key = string.Join(", ", places.Order());
        // The order of the locks is usually reported just before the threads get stuck.
        bool first = seen.Add(key);
        if (!first && !cycle.Stuck || cycle.Stuck && !seen.Add("stuck " + key)) return;
        if (IsSuppressed(cycle.Steps.SelectMany(s => s.Holds.Concat(s.Asks)))) return;
        if (first) Deadlocks++;
        Stuck |= cycle.Stuck;
        Console.Error.Write(text);
    }

    string Describe(Access access, string prefix, out string where)
    {
        var text = new StringBuilder();
        string kind = access.Write ? "write" : "read";
        text.Append(prefix.Length > 0 ? prefix + kind : char.ToUpperInvariant(kind[0]) + kind[1..]);
        if (access.Member.Length > 0) text.Append($" of {Pretty(access.Member)}");
        text.Append($" by thread {access.Thread}");
        if (access.ThreadName.Length > 0) text.Append($" ({access.ThreadName})");
        text.Append(":\n");
        where = Append(text, access.Frames);
        return text.ToString();
    }

    // Returns the first place that isn't in the framework.
    string Append(StringBuilder text, Frame[] frames)
    {
        string where = "";
        foreach (var frame in frames)
        {
            string? line = symbols.Line(frame);
            text.Append($"  {Pretty(frame.Name)}{(line is null ? "" : $"\n      {line}")}\n");
            if (where.Length == 0 && !frame.Framework) where = line ?? $"{frame.Name}+{frame.Offset}";
        }
        return where;
    }

    // Undoes the names the compiler makes up for lambdas and async methods.
    internal static string Pretty(string name)
    {
        name = Closure().Replace(name, "");
        name = StateMachine().Replace(name, ".$1");
        name = name.Replace("<Main>$", "Main");
        name = Lambda().Replace(name, "$1 (lambda)");
        name = LocalFunction().Replace(name, "$1.$2");
        name = Hoisted().Replace(name, "$1");
        return name.Replace('+', '.');
    }

    [GeneratedRegex(@"\+<>c(__DisplayClass[0-9_]+)?(`\d+)?")] private static partial Regex Closure();
    [GeneratedRegex(@"\+<((?:<[^>]+>)?[^<>]+)>d(__[0-9]+)?(`\d+)?(\.MoveNext)?")] private static partial Regex StateMachine();
    [GeneratedRegex(@"<([^>]+)>b__[0-9_]+")] private static partial Regex Lambda();
    [GeneratedRegex(@"<([^>]+)>g__([^|]+)\|[0-9_]+")] private static partial Regex LocalFunction();
    [GeneratedRegex(@"<([^>]+)>5__[0-9]+")] private static partial Regex Hoisted();
}
