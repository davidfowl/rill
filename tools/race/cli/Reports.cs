using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace RaceDetector;

record Race(string Address, int Pid, Access Current, Access Previous);
record LockCycle(bool Stuck, int Pid, LockStep[] Steps);
record LockStep(int Thread, string ThreadName, Frame[] Holds, Frame[] Asks, bool Back, string Type, LockName? HoldsLock, LockName? AsksLock,
    string Runs = "", string Awaits = "", bool Indirect = false, bool Semaphore = false,
    Frame[]? Wanted = null, LockName? WantedLock = null); // where the task it waits for asks for the next lock // "task" or "thread" in place of a lock
record LockName(string Kind, string Name, bool Element, string Module, int Method, int Offset, int Local);
record Limit(string Missed);
record Access(bool Write, int Thread, string ThreadName, string Member, Frame[] Frames, bool Atomic = false);
record Frame(string Module, int Token, int Offset, string Name, bool Framework);

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(Race)), JsonSerializable(typeof(LockCycle)), JsonSerializable(typeof(Limit))]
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
        if (line.StartsWith("{\"missed\""))
        {
            string missed = JsonSerializer.Deserialize(line, ReportJson.Default.Limit)!.Missed;
            if (seen.Add(missed)) Console.Error.WriteLine($"race: something may be missed: {missed}.");
            return;
        }
        if (line.StartsWith("{\"stuck\""))
        {
            Print(JsonSerializer.Deserialize(line, ReportJson.Default.LockCycle)!);
            return;
        }
        var race = JsonSerializer.Deserialize(line, ReportJson.Default.Race)!;
        string now = Describe(race.Current, "", out string first), before = Describe(race.Previous, "Previous ", out string second);
        if (!seen.Add(string.CompareOrdinal(first, second) < 0 ? first + second : second + first)) return;
        if (IsSuppressed(race.Current.Frames.Concat(race.Previous.Frames).Select(f => f.Name))) return;
        Count++;
        Console.Error.Write($"==================\nWARNING: DATA RACE\n{now}\n{before}==================\n");
    }

    bool IsSuppressed(IEnumerable<string> names)
    {
        if (!names.Any(n => suppressions.Any(s => s.IsMatch(n) || s.IsMatch(Pretty(n))))) return false;
        Suppressed++;
        return true;
    }

    void Print(LockCycle cycle)
    {
        var text = new StringBuilder("==================\n");
        int async = cycle.Steps.Count(s => s.Thread == 0); // async methods that no thread runs
        string who = async == 0 ? "thread" : async == cycle.Steps.Length ? "async method" : "async method and thread";
        text.Append(cycle.Stuck ? $"DEADLOCK: these {who}s are waiting for each other\n"
            : "WARNING: POSSIBLE DEADLOCK: threads take the same locks in different orders\n");
        if (cycle.Steps.Length == 1) text = new($"==================\nDEADLOCK: this {who} is waiting for itself\n");
        var titles = new string[cycle.Steps.Length];
        for (int i = 0; i < titles.Length; i++)
        {
            // This step holds the lock that the one before asks for.
            var asker = cycle.Steps[(i + titles.Length - 1) % titles.Length];
            titles[i] = GlobalName(cycle.Steps[i].HoldsLock) ?? GlobalName(asker.AsksLock) ?? GlobalName(asker.WantedLock) ?? "";
            if (cycle.Steps[i].Runs.Length > 0) continue;
            string type = Pretty(cycle.Steps[i].Type);
            // A plain object, a Lock or a Type says nothing more about itself.
            bool plain = type is "" or "System.Object" or "System.Threading.Lock" or "System.RuntimeType" or "array";
            if (titles[i].Length > 0) text.Append($"  Lock {(char)('A' + i)} is {titles[i]}{(plain ? "" : $", of type {type}")}\n");
            else if (type.Length > 0) text.Append($"  Lock {(char)('A' + i)} is {(type == "array" ? "an array" : $"an object of type {type}")}\n");
        }
        text.Append('\n');
        var places = new List<string>();
        for (int i = 0; i < cycle.Steps.Length; i++)
        {
            var step = cycle.Steps[i];
            string name = step.ThreadName.Length > 0 ? $" ({step.ThreadName})" : "";
            text.Append(step.Thread == 0 ? "An async method " : $"Thread {step.Thread}{name} ");
            text.Append(step.Runs switch
            {
                "task" => step.Indirect ? $"runs a task that task {(char)('A' + i)} waits for\n" : $"runs task {(char)('A' + i)}\n",
                "thread" => "has to end first\n",
                _ => $"took lock {(char)('A' + i)}{Here(step.HoldsLock, titles[i])}:\n",
            });
            string holds = Append(text, step.Holds);
            int wanted = (i + 1) % cycle.Steps.Length;
            string next = $"lock {(char)('A' + wanted)}{Here(step.AsksLock, titles[wanted])}";
            if (step.Awaits == "task") next = $"task {(char)('A' + wanted)}";
            if (step.Awaits == "thread") next = $"thread {cycle.Steps[wanted].Thread} to end";
            int before = text.Length;
            text.Append(step.Back ? $"and calls Monitor.Wait on {next}, which it needs back to go on:\n"
                : cycle.Stuck ? $"and is waiting for {next}:\n" : $"and then {next}:\n");
            string asks = "";
            if (step.Thread == 0 && step.Asks.Length == 0 && step.Wanted is { Length: > 0 }) text.Length = before;
            else asks = Append(text, step.Asks);
            if (step.Wanted is { Length: > 0 })
            {
                text.Append($"{(text.Length == before ? "and awaits a task that, itself or through others," : "That task, or one that it needs,")} waits for lock {(char)('A' + wanted)}{Here(step.WantedLock, titles[wanted])}:\n");
                asks += " " + Append(text, step.Wanted);
            }
            places.Add(holds + " " + asks);
            if (i + 1 < cycle.Steps.Length) text.Append('\n');
        }
        if (cycle.Steps.Any(s => s.Semaphore))
            text.Append("\nThis is right if only the thread or async method that takes the semaphore releases it. No other has so far.\n");
        text.Append("==================\n");
        string key = string.Join(", ", places.Order());
        // The order of the locks is usually reported just before the threads get stuck.
        bool first = seen.Add(key);
        if (!first && !cycle.Stuck || cycle.Stuck && !seen.Add("stuck " + key)) return;
        if (IsSuppressed(cycle.Steps.SelectMany(s => s.Holds.Concat(s.Asks).Concat(s.Wanted ?? [])).Select(f => f.Name).Concat(titles))) return;
        if (first) Deadlocks++;
        Stuck |= cycle.Stuck;
        Console.Error.Write(text);
    }

    // What the lock is called everywhere: a field, a type, or what a property or method returned.
    static string? GlobalName(LockName? name)
    {
        if (name is null || name.Kind is not ("field" or "type" or "method") || IsVariable(name)) return null;
        string of = Pretty(name.Name);
        if (name.Kind == "type") of = $"typeof({of})";
        if (name.Kind == "method") of = of.Contains(".get_") ? of.Replace(".get_", ".") : of + "()";
        return name.Element ? $"an element of {of}" : of;
    }

    // A variable that a lambda or an async method uses is a field of a class the compiler makes.
    static bool IsVariable(LockName name) => name.Kind == "field" && (name.Name.Contains("+<>c__DisplayClass") || StateMachine().IsMatch(name.Name) || Hoisted().IsMatch(name.Name));

    // What it's called at one place, if that adds something.
    string Here(LockName? name, string title)
    {
        string? here = name is null ? null : name.Kind switch
        {
            "this" => "this",
            "parameter" => name.Name,
            "local" => symbols.Local(name),
            "field" when IsVariable(name) => Pretty(name.Name[(name.Name.LastIndexOf('.') + 1)..]),
            _ => GlobalName(name),
        };
        if (string.IsNullOrEmpty(here) || here == title) return "";
        return name!.Element && GlobalName(name) is null ? $" (an element of {here})" : $" ({here})";
    }

    string Describe(Access access, string prefix, out string where)
    {
        var text = new StringBuilder();
        string kind = access.Write ? "write" : access.Atomic ? "Interlocked update" : "read";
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
        string where = "", last = "";
        bool started = false;
        foreach (var frame in frames)
        {
            string? line = symbols.Line(frame);
            // How an async method starts says nothing, and after that comes its name once more.
            bool start = frame.Framework && StartsAsync().IsMatch(frame.Name);
            if (start || (started && line is null && Pretty(frame.Name) == last)) { started = start; continue; }
            last = Pretty(frame.Name);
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
    [GeneratedRegex(@"^System\.Runtime\.CompilerServices\.Async\w*Builder\w*(`\d+)?\.Start$")] private static partial Regex StartsAsync();
    [GeneratedRegex(@"<([^>]+)>b__[0-9_]+")] private static partial Regex Lambda();
    [GeneratedRegex(@"<([^>]+)>g__([^|]+)\|[0-9_]+")] private static partial Regex LocalFunction();
    [GeneratedRegex(@"<([^>]+)>5__[0-9]+")] private static partial Regex Hoisted();
}
