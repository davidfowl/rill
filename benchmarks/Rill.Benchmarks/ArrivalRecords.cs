#if RILL_ARRIVALS
using System.Diagnostics;
using System.IO.MemoryMappedFiles;

// Diagnostic only. The shared protocol publishes a timestamp before sending
// the reply. The driver checks that reply before reusing this connection.
internal sealed class ArrivalRecords : IDisposable
{
    const int Stride = 64;
    readonly MemoryMappedViewAccessor view;
    readonly int count;

    internal ArrivalRecords(int count)
    {
        if (!OperatingSystem.IsLinux() || !Environment.Is64BitProcess ||
            Stopwatch.Frequency != 1_000_000_000 || count > 4096) throw new PlatformNotSupportedException();
        string path = Environment.GetEnvironmentVariable("RILL_ARRIVALS") ??
            throw new ArgumentException("Missing arrival file");
        if (new FileInfo(path).Length != count * Stride) throw new IOException("Wrong timestamp capacity");
        using var map = MemoryMappedFile.CreateFromFile(path, FileMode.Open, null, 0, MemoryMappedFileAccess.Read);
        view = map.CreateViewAccessor(0, count * Stride, MemoryMappedFileAccess.Read);
        this.count = count;
    }

    internal long Read(int id, long expected)
    {
        if ((uint)id >= (uint)count) throw new ArgumentOutOfRangeException(nameof(id));
        int offset = id * Stride;
        // Each 64-byte record starts with a naturally aligned sequence.
        // Read only after verifying the TCP reply. The sender cannot issue
        // the next update until this read returns. Keep the timestamp load
        // after the sequence check that pairs with the native release store.
        if (view.ReadInt64(offset) != expected) throw new IOException("Missing or stale arrival");
        Thread.MemoryBarrier();
        return view.ReadInt64(offset + sizeof(long));
    }

    public void Dispose() => view.Dispose();
}

internal sealed class ArrivalStages
{
    const long Budget = 500_000;
    readonly Histogram inbound = new(), outbound = new(), scheduled = new();
    long dispatchMiss, arrivalMiss, checkedMiss, lag, before, after;
#if RILL_RX_CLOCK
    internal readonly ReplyStages Replies = new();
#endif

    internal void Observe(long target, long started, long arrived, long verified)
    {
        if (arrived < started || verified < arrived) throw new IOException("Arrival outside client timestamps");
        inbound.Add(arrived - started);
        outbound.Add(verified - arrived);
        scheduled.Add(arrived - target);
        if (verified - target < Budget) return;
        checkedMiss++;
        if (started - target >= Budget) dispatchMiss++;
        if (arrived - target >= Budget) arrivalMiss++;
        lag += started - target;
        before += arrived - started;
        after += verified - arrived;
    }

    internal void Reset()
    {
#if RILL_RX_CLOCK
        Replies.Reset();
#endif
        inbound.Reset();
        outbound.Reset();
        scheduled.Reset();
        dispatchMiss = arrivalMiss = checkedMiss = lag = before = after = 0;
    }

    internal void Merge(ArrivalStages other)
    {
#if RILL_RX_CLOCK
        Replies.Merge(other.Replies);
#endif
        inbound.Merge(other.inbound);
        outbound.Merge(other.outbound);
        scheduled.Merge(other.scheduled);
        dispatchMiss += other.dispatchMiss;
        arrivalMiss += other.arrivalMiss;
        checkedMiss += other.checkedMiss;
        lag += other.lag;
        before += other.before;
        after += other.after;
    }

    internal void Report(long count, long late, long beforeSend, long afterSend)
    {
#if RILL_RX_CLOCK
        Replies.Report(count, checkedMiss - arrivalMiss);
#endif
        if (inbound.Count != count || checkedMiss != late || lag != beforeSend || before + after != afterSend)
            throw new IOException("Incomplete timing records");
        Console.Error.WriteLine(string.Join(",", "ARRIVAL", count, inbound.P(990), outbound.P(990),
            scheduled.P(990), dispatchMiss, arrivalMiss, checkedMiss, lag, before, after));
    }
}
#endif
