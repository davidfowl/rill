using System.Diagnostics;
using static System.Diagnostics.Stopwatch;

// The normal client compiles out every call, including timestamp arguments.
// A trace covers a sender's wall time from go through the final reply. It
// includes time off CPU. Boundaries identify where delay appeared, not why.
internal struct SenderTrace
{
    internal enum Phase { Start, Pace, Send, Verify, Other, Accumulated }

    struct Sample
    {
        internal long Ticks, LongCount, LongTicks, MaxTicks, Onsets, Late, LongestRun;
    }

    static readonly long Threshold = (Frequency + 1999) / 2000;
    Sample[]? samples;
    long previous, longestGap, streak;
    Phase phase, longestPhase, onset;
#if RILL_SENDER_WAITS
    internal SenderGaps Gaps;
#endif

    [Conditional("RILL_SENDER_TRACE")]
    internal void Prepare()
    {
        // Reuse warm-up storage, clearing it before signalling ready.
        samples ??= new Sample[(int)Phase.Accumulated + 1];
        Array.Clear(samples);
        phase = Phase.Start;
        longestGap = streak = 0;
#if RILL_SENDER_WAITS
        Gaps.Reset();
#endif
    }

    [Conditional("RILL_SENDER_TRACE")]
    internal void Start(long origin)
    {
        previous = origin;
        Enter(Phase.Other, GetTimestamp());
    }

    [Conditional("RILL_SENDER_TRACE")]
    internal void Enter(Phase next, long now)
    {
        long elapsed = now - previous;
#if RILL_SENDER_WAITS
        Gaps.Observe(phase, now, elapsed);
#endif
        ref var s = ref samples![(int)phase];
        s.Ticks += elapsed;
        s.MaxTicks = Math.Max(s.MaxTicks, elapsed);
        if (elapsed >= Threshold)
        {
            s.LongCount++;
            s.LongTicks += elapsed;
        }
        if (elapsed > longestGap)
        {
            longestGap = elapsed;
            longestPhase = phase;
        }
        phase = next;
        previous = now;
    }

    [Conditional("RILL_SENDER_TRACE")]
    internal void Dispatch(long now, long target)
    {
        Enter(Phase.Send, now);
        if (target == 0 || now - target < Threshold) streak = 0;
        else
        {
            // Label a run of consecutive late starts by the longest single
            // interval preceding its first miss. Keep sub-threshold buildup
            // separate even when the whole dispatch gap exceeds 500 us.
            if (streak == 0)
            {
                onset = longestGap >= Threshold ? longestPhase : Phase.Accumulated;
                samples![(int)onset].Onsets++;
            }
            ref var s = ref samples![(int)onset];
            s.Late++;
            s.LongestRun = Math.Max(s.LongestRun, ++streak);
        }
        longestGap = 0;
    }

    [Conditional("RILL_SENDER_TRACE")]
    internal readonly void Report(int lane)
    {
#if RILL_SENDER_WAITS
        Gaps.Report(lane);
#endif
        for (int i = 0; i < samples!.Length; i++)
        {
            var s = samples[i];
            Console.Error.WriteLine(string.Join(",", "TRACE", lane, (Phase)i, Frequency, s.Ticks,
                s.LongCount, s.LongTicks, s.MaxTicks, s.Onsets, s.Late, s.LongestRun));
        }
    }
}
