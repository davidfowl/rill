#if RILL_RX_CLOCK
#if !RILL_ARRIVALS
#error Build the receiver probe with the shared parser clock (RILL_ARRIVALS).
#endif
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Lab;

// Socket timestamps use CLOCK_REALTIME. Stopwatch uses CLOCK_MONOTONIC on
// Linux. Preserve the uncertainty of converting between them on every read.
[StructLayout(LayoutKind.Sequential)]
internal struct ReceiveClock
{
    long stamp, before, wall, after;
    internal long Reads;
    internal readonly long Earliest => stamp - UpperOffset;
    internal readonly long Latest => stamp - LowerOffset;
    internal readonly long LowerOffset => wall - after;
    internal readonly long UpperOffset => wall - before;

    [DllImport("rill_rx")] static extern int enable_clock(int fd);
    [DllImport("rill_rx")] static extern int hold_reply(int fd);
    [DllImport("rill_rx")] static extern int receive_clock(int fd, ref byte first, int size, int chunk, out ReceiveClock sample);

    const int ReplyBytes = 18;
    static void Check(int error)
    {
        if (error != 0) throw new Win32Exception(error);
    }

    internal static void Enable(Peer peer) => Check(enable_clock(checked((int)peer.Fd)));

    internal static ReceiveClock Verify(Peer peer, int chunk = ReplyBytes)
    {
        Span<byte> response = stackalloc byte[ReplyBytes];
        Check(receive_clock(checked((int)peer.Fd), ref response[0], response.Length, chunk, out var sample));
        peer.CheckState(response);
        if (sample.after < sample.before || sample.stamp <= 0 || sample.stamp > sample.wall)
            throw new IOException("Invalid receive clock sample");
        return sample;
    }

    internal static void CheckSetup(Peer peer)
    {
        Check(hold_reply(checked((int)peer.Fd)));
        long entry = Stopwatch.GetTimestamp();
        var sample = Verify(peer, 7);
        if (sample.Reads < 3 || entry - sample.Latest < 1_000_000)
            throw new IOException("Missing receive delay or partial read");
        Console.Error.WriteLine($"RXCHECK,{sample.Reads},{entry - sample.Latest}");
    }
}

internal sealed class ReplyStages
{
    const long Budget = 500_000;
    readonly Histogram toSocket = new(), fromSocket = new();
    long totalWidth, maxWidth;
    long available, later, uncertain, split;
    long receivedLate, verifiedLate, ambiguousLate, lowerBound = long.MinValue, upperBound = long.MaxValue;

    internal void Observe(in ReceiveClock sample, long target, long parsed, long entered, long verified)
    {
        long low = Math.Max(parsed, sample.Earliest), high = Math.Min(verified, sample.Latest);
        if (low > high || entered > verified || sample.Reads <= 0)
            throw new IOException($"Socket stamp outside parser and verification clocks ({low - high} ns)");
        // One fixed real-minus-monotonic offset must fit ALL brackets. A
        // clock step could make ordered timestamps appear to run backwards.
        lowerBound = Math.Max(lowerBound, sample.LowerOffset);
        upperBound = Math.Min(upperBound, sample.UpperOffset);
        long width = sample.Latest - sample.Earliest;
        totalWidth += width;
        maxWidth = Math.Max(maxWidth, width);
        if (sample.Reads > 1) split++;
        if (high <= entered) available++;
        else if (low > entered) later++;
        else uncertain++;
        // Report upper bounds for the two intervals independently.
        toSocket.Add(high - parsed);
        fromSocket.Add(verified - low);
        if (verified - target < Budget || parsed - target >= Budget) return;
        if (low - target >= Budget) receivedLate++;
        else if (high - target < Budget) verifiedLate++;
        else ambiguousLate++;
    }

    internal void Reset()
    {
        toSocket.Reset();
        fromSocket.Reset();
        totalWidth = maxWidth = 0;
        available = later = uncertain = split = receivedLate = verifiedLate = ambiguousLate = 0;
        lowerBound = long.MinValue;
        upperBound = long.MaxValue;
    }

    internal void Merge(ReplyStages other)
    {
        toSocket.Merge(other.toSocket);
        fromSocket.Merge(other.fromSocket);
        totalWidth += other.totalWidth;
        maxWidth = Math.Max(maxWidth, other.maxWidth);
        available += other.available;
        later += other.later;
        uncertain += other.uncertain;
        split += other.split;
        receivedLate += other.receivedLate;
        verifiedLate += other.verifiedLate;
        ambiguousLate += other.ambiguousLate;
        lowerBound = Math.Max(lowerBound, other.lowerBound);
        upperBound = Math.Min(upperBound, other.upperBound);
    }

    internal void Report(long count, long afterParser)
    {
        if (lowerBound > upperBound)
            throw new IOException($"Inconsistent clock offsets by {lowerBound - upperBound} ns");
        if (available + later + uncertain != count || toSocket.Count != count || fromSocket.Count != count ||
            receivedLate + verifiedLate + ambiguousLate != afterParser)
            throw new IOException("Incomplete receive clock counters");
        Console.Error.WriteLine(string.Join(",", "RX", count, split, available, later, uncertain,
            toSocket.P(990), fromSocket.P(990), receivedLate, verifiedLate, ambiguousLate,
            totalWidth, maxWidth, upperBound - lowerBound));
    }
}
#endif
