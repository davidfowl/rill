#:property PublishAot=false
#:property UseSharedCompilation=false
// Join a FIFO client lane to Linux scheduler events on the same monotonic clock.
using System.Text.RegularExpressions;

const string Header = "profile,side,phase,groups,late_first,elapsed_ns,running_ns,runnable_ns," +
    "sleeping_ns,unknown_ns,sleep_switches,preemptions,wakeups";
switch (args)
{
    case ["header"]:
        Console.WriteLine(Header);
        break;
    case ["check"]:
        Check();
        break;
    case [var profile, var log, var client, var worker, ..] when args.Length is 4 or 5:
        Summarize(profile, Timeline(File.ReadLines(log)), int.Parse(client), int.Parse(worker),
            args.Length == 5 ? File.ReadLines(args[4]) : null, Console.Out);
        break;
    default:
        throw new ArgumentException("Expected header, check, or <profile> <log> <client> <worker> [trace]");
}

static List<Group> Timeline(IEnumerable<string> lines)
{
    List<Group> groups = [];
    long[]? meta = null;
    long? updates = null;
    foreach (string line in lines)
    {
        if (line.StartsWith("TIMELINE,"))
        {
            if (meta != null) throw new InvalidDataException("Duplicate timeline");
            meta = line.Split(',').Skip(1).Select(long.Parse).ToArray();
        }
        else if (line.StartsWith("LANE,0,")) updates = long.Parse(line.Split(',')[2]);
        else if (line.StartsWith("GROUP,"))
        {
            if (line.Split(',').Skip(1).Select(long.Parse).ToArray() is not [var due, var dispatch, var sent, var end] ||
                due > dispatch || dispatch > sent || sent > end ||
                (groups.Count != 0 && (groups[^1].End > dispatch || groups[^1].Due >= due)))
                throw new InvalidDataException("Invalid FIFO group");
            groups.Add(new(due, dispatch, sent, end));
        }
    }
    if (meta is not [var start, var cutoff, var expected, var count] || count == 0 || groups.Count != count ||
        updates != expected || groups[0].Due < start || groups[^1].Due >= cutoff)
        throw new InvalidDataException("Incomplete FIFO timeline");
    return groups;
}

static void ReadEvents(IEnumerable<string> lines, Dictionary<int, List<Change>> tasks)
{
    // perf script --ns -F time,event,trace. Never use task names for matching.
    var stamp = new Regex(@"(\d+)\.(\d{9}):\s+sched:sched_(switch|wakeup):\s+(.*)");
    var full = new Regex(@"prev_pid=(\d+).*prev_state=(\S+).*next_pid=(\d+)");
    var compact = new Regex(@":(\d+)\s+\[\d+\]\s+(\S+)\s+==>.*:(\d+)\s+\[\d+\]");
    var wake = new Regex(@"(?:\bpid=|:)(\d+)(?=\s+\[\d+\]|\s+prio=|$)");
    long previous = 0;
    foreach (string line in lines)
    {
        if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
        var match = stamp.Match(line);
        if (!match.Success) throw new InvalidDataException("Unknown perf time or event format");
        long now = checked(long.Parse(match.Groups[1].Value) * 1_000_000_000 + long.Parse(match.Groups[2].Value));
        if (now < previous) throw new InvalidDataException("Scheduler events out of order");
        previous = now;
        string fields = match.Groups[4].Value;
        if (match.Groups[3].Value == "switch")
        {
            var sw = full.Match(fields);
            if (!sw.Success) sw = compact.Match(fields);
            if (!sw.Success) throw new InvalidDataException("Unknown switch format");
            Add(sw.Groups[1], sw.Groups[2].Value.StartsWith('R') ? ActionKind.Preempt : ActionKind.Sleep);
            Add(sw.Groups[3], ActionKind.Run);
        }
        else
        {
            var w = wake.Match(fields);
            if (!w.Success) throw new InvalidDataException("Unknown wakeup format");
            Add(w.Groups[1], ActionKind.Wake);
        }

        void Add(System.Text.RegularExpressions.Group id, ActionKind action)
        {
            if (tasks.TryGetValue(int.Parse(id.Value), out var task)) task.Add(new(now, action));
        }
    }
}

static void Summarize(string profile, List<Group> groups, int client, int worker, IEnumerable<string>? trace, TextWriter output)
{
    Dictionary<int, List<Change>> tasks = new() { { client, [] }, { worker, [] } };
    long begin = groups[0].End, end = groups[^1].End;
    if (trace != null)
    {
        ReadEvents(trace, tasks);
        foreach (var events in tasks.Values)
        {
            if (events.Count < 2) throw new InvalidDataException("Missing target switches");
            begin = Math.Max(begin, events[0].Time);
            end = Math.Min(end, events[^1].Time);
        }
    }
    foreach (var (tid, side) in new[] { (client, "client"), (worker, "server") })
    {
        int cursor = 0, count = 0, late = 0;
        Totals pace = new(), send = new(), verify = new();
        for (int i = 1; i < groups.Count; i++)
        {
            long prior = groups[i - 1].End;
            var g = groups[i];
            if (prior < begin || g.End > end) continue;
            count++;
            if (g.Dispatch - g.Due >= 500_000) late++;
            pace.Add(prior, g.Dispatch, tasks[tid], ref cursor);
            send.Add(g.Dispatch, g.Sent, tasks[tid], ref cursor);
            verify.Add(g.Sent, g.End, tasks[tid], ref cursor);
        }
        if (count == 0) throw new InvalidDataException("No complete groups on the common monotonic clock");
        foreach (var (phase, totals) in new[] { ("pace", pace), ("send", send), ("verify", verify) })
            output.WriteLine($"{profile},{side},{phase},{count},{late},{totals}");
    }
}

static void Check()
{
    // A preemption becomes runnable immediately. A blocked thread sleeps until wakeup.
    string[] trace = [
        "1.000000000: sched:sched_switch: prev_pid=0 prev_state=S ==> next_pid=10",
        "1.000000010: sched:sched_switch: Generator 0:10 [120] R+ ==> Rill 0:11 [120]",
        "1.000000020: sched:sched_switch: Rill 0:11 [120] S ==> Generator 0:10 [120]",
        "1.000000025: sched:sched_wakeup: comm=Rill 0 pid=11 prio=120 target_cpu=000",
        "1.000000030: sched:sched_switch: prev_pid=10 prev_state=S ==> next_pid=11",
        "1.000000055: sched:sched_wakeup: Generator 0:10 [120] target_cpu=000",
        "1.000000075: sched:sched_switch: prev_pid=11 prev_state=S ==> next_pid=10",
        "1.000000095: sched:sched_wakeup: comm=Rill 0 pid=11 prio=120 target_cpu=000",
        "1.000000100: sched:sched_switch: prev_pid=10 prev_state=S ==> next_pid=11"
    ];
    var groups = Timeline(["TIMELINE,0,1100000000,32,2", "LANE,0,32", "GROUP,0,0,0,1000000010",
        "GROUP,999000000,1000000020,1000000030,1000000090"]);
    using var output = new StringWriter();
    Summarize("test", groups, 10, 11, trace, output);
    string[] rows = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    if (rows.Length != 6 || rows[0] != "test,client,pace,1,1,10,0,10,0,0,0,0,0" ||
        rows[1] != "test,client,send,1,1,10,10,0,0,0,1,0,0" ||
        rows[2] != "test,client,verify,1,1,60,15,20,25,0,0,0,1" ||
        rows[5] != "test,server,verify,1,1,60,45,0,15,0,1,0,0")
        throw new InvalidDataException("Incorrect phase accounting");
    int cursor = 0;
    Totals missing = new();
    missing.Add(5, 20, [new(0, ActionKind.Sleep), new(15, ActionKind.Run), new(25, ActionKind.Preempt)], ref cursor);
    if (missing.ToString() != "15,5,0,0,10,0,0,0") throw new InvalidDataException("Missing wakeup");
    Totals disabled = new();
    disabled.Add(15, 23, [], ref cursor);
    if (disabled.ToString() != "8,0,0,0,8,0,0,0") throw new InvalidDataException("Missing trace");
    Reject(() => ReadEvents(trace.Reverse(), []));
    Reject(() => Timeline(["TIMELINE,0,90,16,1", "LANE,0,16", "GROUP,0,20,30,10"]));
    Console.WriteLine("FIFO clocks, wakeups, preemption and missing scheduler events passed");

    static void Reject(Action test)
    {
        try { test(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Invalid timeline accepted");
    }
}

readonly record struct Group(long Due, long Dispatch, long Sent, long End);
readonly record struct Change(long Time, ActionKind Action);
enum ActionKind { Sleep, Run, Wake, Preempt }

sealed class Totals
{
    long elapsed, running, ready, sleeping, unknown, sleeps, preemptions, wakeups;

    // Sweep the thread's transitions once, splitting intervals across group
    // boundaries. Assign an event exactly at a boundary to the ending phase.
    public void Add(long begin, long end, List<Change> events, ref int cursor)
    {
        elapsed += end - begin;
        if (events.Count == 0) unknown += end - begin;
        while (cursor + 1 < events.Count)
        {
            var a = events[cursor];
            var b = events[cursor + 1];
            if (a.Time >= end) break;
            long ns = Math.Max(0, Math.Min(b.Time, end) - Math.Max(a.Time, begin));
            switch (a.Action, b.Action)
            {
                case (ActionKind.Sleep, ActionKind.Wake): sleeping += ns; break;
                case (ActionKind.Wake or ActionKind.Preempt, ActionKind.Run): ready += ns; break;
                case (ActionKind.Run, ActionKind.Sleep or ActionKind.Preempt): running += ns; break;
                // A wake on a different CPU can leave the sleep/ready split unknown.
                default: unknown += ns; break;
            }
            if (b.Time > end) break;
            if (b.Time > begin)
            {
                if (b.Action == ActionKind.Sleep) sleeps++;
                if (b.Action == ActionKind.Preempt) preemptions++;
                if (b.Action == ActionKind.Wake) wakeups++;
            }
            cursor++;
        }
    }

    public override string ToString()
    {
        if (elapsed != running + ready + sleeping + unknown) throw new InvalidDataException("Incomplete trace");
        return $"{elapsed},{running},{ready},{sleeping},{unknown},{sleeps},{preemptions},{wakeups}";
    }
}
