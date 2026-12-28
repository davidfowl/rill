using System.Runtime.CompilerServices;

namespace Rill;

// Diagnostic only. At every checkpoint charge the bytes since the previous
// checkpoint. Nested checkpoints split a call into disjoint regions.
internal enum Region { Poll, Buffer, Receive, Send, Protocol, Timer, ScheduleGate, DueGate, Other, Manager, Count }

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
        // Inspect the control thread's view of the shared CoreCLR cache
        // only AFTER an allocation in the isolated type check. Private
        // runtime details may change. Zero means no table was observed.
        int length = values[(int)Region.Manager] == 0 ? 0 : CastTableLength();
        Console.Error.WriteLine($"REGIONS,{work},{run},{index},{rounds},{id},{bytes},{string.Join(',', values)},{length}");
    }

    static int CastTableLength()
    {
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var helpers = typeof(object).Assembly.GetType("System.Runtime.CompilerServices.CastHelpers");
        return (helpers?.GetField("s_table", flags)?.GetValue(null) as int[])?.Length ?? 0;
    }

    internal long DueBytes => totals[(int)Region.DueGate];
}
