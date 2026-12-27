#if RILL_PACE_TIMELINE
using System.Runtime.CompilerServices;

// One writer per series. A boundary counts only events strictly before
// it. Fill missed boundaries with the last count after a long pause.
internal sealed class PaceTimeline(int seconds)
{
    const long Step = 250_000_000;
    readonly long[] counts = new long[checked(4 * seconds)];
    int index;
    long next;

    internal void Start(long origin)
    {
        index = 0;
        next = origin + Step;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Observe(long timestamp, long prior)
    {
        if (timestamp >= next) Advance(timestamp, prior);
    }

    void Advance(long timestamp, long prior)
    {
        while (index < counts.Length && timestamp >= next)
        {
            counts[index++] = prior;
            next += Step;
        }
        if (index == counts.Length) next = long.MaxValue;
    }

    internal void Report(string kind, int lane, long firstLag, long total)
    {
        Advance(long.MaxValue, total);
        if (counts[^1] != total || firstLag < 0) throw new IOException("Incomplete timeline");
        Console.Error.WriteLine($"PACE,{kind},{lane},{firstLag},{string.Join(',', counts)}");
    }
}
#endif
