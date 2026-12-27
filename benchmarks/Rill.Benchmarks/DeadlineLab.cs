using Rill;
using static System.Diagnostics.Stopwatch;

static class DeadlineLab
{
    static void Check(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Incorrect deadline workload");
    }

    // The same synthetic clock and access pattern as the C++ timer_set trial.
    // One session per 1024 stops refreshing. Every other deadline moves forward.
    public static void Measure(string engine, int n, int rounds, int run)
    {
        Check(n >= 1024 && n % 1024 == 0 && rounds > 0 && (long)n * rounds < int.MaxValue);
        var index = engine switch
        {
            "heap" => TimerIndex.Heap,
            "eager" or "locked" or "wheel" => TimerIndex.HierarchicalWheel,
            _ => throw new ArgumentException(nameof(engine))
        };
        var heads = new int[n];
        var timers = new Timers(index, 0, engine != "eager", ownerOnly: engine == "wheel");
        long start = 300 * Frequency, step = Frequency / 1_000_000;
        for (int i = 0; i < n; i++) timers.Schedule(ref heads[i], i + 1, start + i * step, 1);
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long before = GetTimestamp();
        for (int r = 1; r <= rounds; ++r)
            for (int i = 0; i < n; i++)
                if (i % 1024 != 0) timers.Schedule(ref heads[i], i + 1, start + (r * n + i) * step, 1);
        long after = GetTimestamp();
        long during = GC.GetAllocatedBytesForCurrentThread() - allocated;
        int count = 0;
        long until = start + (n - 1) * step;
        while (timers.Next <= until)
        {
            timers.TakeDue(until, out long tag);
            if (tag == 0) continue;
            Check(tag == count * 1024 + 1 && timers.TryClaim(ref heads[(int)tag - 1], out int id) && id == 1);
            count++;
        }
        long drained = GetTimestamp();
        for (int i = 0; i < n; i++)
            if (heads[i] != 0) Check(timers.CancelBound(ref heads[i], 1));
        long done = GetTimestamp();
        Check(count == n / 1024 && timers.Next == long.MaxValue);
        int ops = (n - count) * rounds;
        double ns = 1e9 / Frequency;
        if (run != 0) Console.WriteLine(string.Join(",", engine, run, n, ops, count,
            (after - before) * ns / ops, (drained - after) * ns / 1000,
            (done - drained) * ns / (n - count), during, Timers.EntryBytes));
    }
}
