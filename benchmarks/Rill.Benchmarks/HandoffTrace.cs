#if RILL_HANDOFFS
// Diagnostic client only. One pinned lane, no writes to disk during the run.
// Linux x64/arm64 Stopwatch and perf --clockid mono both use CLOCK_MONOTONIC.
sealed class HandoffTrace(int rate, int seconds)
{
    // A full group visits 16 different connections. At most one is idle.
    // Bound storage even if this lane were to claim the entire offer.
    readonly record struct Group(long Due, long Dispatch, long Sent, long Verified);
    readonly Group[] entries = new Group[checked(rate * seconds / 15 + 1)];
    int count;

    internal void Add(long due, long dispatch, long sent, long verified)
    {
        if (due <= 0 || due > dispatch || dispatch > sent || sent > verified ||
            (count > 0 && (entries[count - 1].Verified > dispatch || entries[count - 1].Due >= due)))
            throw new InvalidOperationException("Invalid FIFO timeline");
        entries[count++] = new(due, dispatch, sent, verified);
    }

    internal void Report(long start, long cutoff, long updates)
    {
        if (count == 0 || updates > count * 16L || updates <= (count - 1) * 15L)
            throw new InvalidOperationException("Incomplete FIFO timeline");
        Console.Error.WriteLine($"TIMELINE,{start},{cutoff},{updates},{count}");
        foreach (var g in entries.AsSpan(0, count))
            Console.Error.WriteLine($"GROUP,{g.Due},{g.Dispatch},{g.Sent},{g.Verified}");
    }
}
#endif
