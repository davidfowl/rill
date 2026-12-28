using System.Runtime.CompilerServices;

namespace Rill;

// Diagnostic only. At every checkpoint charge the bytes since the previous
// checkpoint. Nested checkpoints split a call into disjoint regions.
internal enum Region { Poll, Buffer, Receive, Send, Protocol, Timer, ScheduleGate, DueGate, Other, Count }

internal struct WorkerMeter
{
    [InlineArray((int)Region.Count)]
    struct Counts { long value; }

    [ThreadStatic] static WorkerMeter current;
    internal long Bytes;
    Counts totals;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Mark(Region end)
    {
        long now = GC.GetAllocatedBytesForCurrentThread();
        current.totals[(int)end] += now - current.Bytes;
        current.Bytes = now;
    }

    internal static WorkerMeter Snapshot()
    {
        Mark(Region.Other);
        return current;
    }

    // Only the control thread formats data. A line must account exactly for
    // the original worker measurement, including allocations outside callbacks.
    internal void Report(string work, int run, int index, int rounds, int id, WorkerMeter first, long bytes)
    {
        long sum = 0;
        var values = new long[(int)Region.Count];
        for (int i = 0; i < values.Length; i++)
        {
            long delta = totals[i] - first.totals[i];
            if (delta < 0) throw new InvalidOperationException("Counter moved backwards");
            sum += values[i] = delta;
        }
        if (sum != bytes) throw new InvalidOperationException("Unattributed bytes");
        Console.Error.WriteLine($"REGIONS,{work},{run},{index},{rounds},{id},{bytes},{string.Join(',', values)}");
    }

    internal long DueBytes => totals[(int)Region.DueGate];
}
