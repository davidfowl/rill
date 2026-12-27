#if RILL_TIMING
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rill;

// Diagnostic builds only. Linux thread CPU includes user and kernel execution.
// One randomly selected call in 64 pays for the clocks. No payload is recorded.
internal static class CallTiming
{
    internal enum Kind { Send, Receive, PollNow, PollWait, ClockPair }
    internal readonly record struct Stamp(long Wall, long Cpu);
    static volatile bool enabled;
    [ThreadStatic] static uint random;
    [ThreadStatic] static Samples[]? local;
    static readonly List<(string Thread, Samples[] Calls)> All = [];

    [StructLayout(LayoutKind.Sequential)]
    struct Timespec { public long Seconds, Nanoseconds; }

    [DllImport("libc")]
    static extern int clock_gettime(int id, out Timespec value);

    static long Cpu()
    {
        if (clock_gettime(3, out var ts) != 0) throw new InvalidOperationException("CLOCK_THREAD_CPUTIME_ID unavailable");
        return ts.Seconds * 1_000_000_000 + ts.Nanoseconds;
    }

    sealed class Samples
    {
        public long Count, Wall, Cpu;
        public void Add(long cpu, long wall) { Count++; Cpu += cpu; Wall += wall; }
    }

    internal static void Start()
    {
        if (!OperatingSystem.IsLinux() || Stopwatch.Frequency != 1_000_000_000)
            throw new PlatformNotSupportedException();
        enabled = true;
    }

    internal static void Stop() => enabled = false;

    static void Register()
    {
        random = (uint)Environment.CurrentManagedThreadId;
        local = new Samples[5];
        for (int i = 0; i < local.Length; i++) local[i] = new Samples();
        lock (All) All.Add((Thread.CurrentThread.Name ?? "main", local));
    }

    internal static Stamp Begin()
    {
        if (local == null) Register();
        uint x = random;
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        random = x;
        if ((x & 63) != 0 || !enabled) return default;
        return new(Stopwatch.GetTimestamp(), Cpu());
    }

    internal static void End(Stamp start, Kind kind)
    {
        if (start.Wall == 0) return;
        long cpu = Cpu(), wall = Stopwatch.GetTimestamp();
        // Each thread writes its own totals. The report is generated after join.
        if (!enabled) return;
        local![(int)kind].Add(cpu - start.Cpu, wall - start.Wall);
        long before = Stopwatch.GetTimestamp(), c = Cpu();
        local[(int)Kind.ClockPair].Add(Cpu() - c, Stopwatch.GetTimestamp() - before);
    }

    internal static void Report(string side)
    {
        foreach (var (thread, calls) in All)
            foreach (var kind in Enum.GetValues<Kind>())
            {
                var sample = calls[(int)kind];
                if (sample.Count != 0)
                    Console.Error.WriteLine($"CLOCK,{side},{thread},{kind},{sample.Count},{sample.Cpu},{sample.Wall}");
            }
    }
}
#endif
