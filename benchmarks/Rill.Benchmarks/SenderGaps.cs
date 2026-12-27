#if RILL_SENDER_WAITS
#if !RILL_SENDER_TRACE
#error RILL_SENDER_WAITS also needs RILL_SENDER_TRACE
#endif
using System.Buffers.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Linux diagnostic only. Sample at phase boundaries at most once per
// 100 us plus the end of any long phase. The counter interval brackets
// the gap. Include the bracket width so its extra time stays visible.
internal sealed class SenderGaps : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    unsafe struct Usage
    {
        public long UserSeconds, UserMicros, SystemSeconds, SystemMicros;
        public fixed long Other[12];
        public long Voluntary, Involuntary;
    }

    [DllImport("libc", SetLastError = true)]
    static extern int getrusage(int who, out Usage usage);

    [StructLayout(LayoutKind.Sequential)]
    struct Timespec
    {
        public long Seconds, Nanoseconds;
    }

    [DllImport("libc", SetLastError = true)]
    static extern int clock_gettime(int clock, out Timespec time);

    readonly record struct Snapshot(long Time, long CpuNs, long RunnableNs, long Voluntary, long Involuntary);
    struct Totals
    {
        internal long Count, Length, Bracket, CpuNs, RunnableNs, Voluntary, Involuntary, WithVoluntary, WithInvoluntary;
    }

    readonly SafeFileHandle sched;
    readonly Totals[] totals = new Totals[(int)SenderTrace.Phase.Accumulated];
    Snapshot last;
    long boundary;

    internal SenderGaps()
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64)
            || Stopwatch.Frequency != 1_000_000_000)
            throw new PlatformNotSupportedException("Requires 64-bit Linux with nanosecond ticks");
        // Open from the generator, never from its control thread.
        sched = File.OpenHandle("/proc/thread-self/schedstat");
    }

    public void Dispose() => sched.Dispose();

    Snapshot Capture()
    {
        Span<byte> data = stackalloc byte[128];
        long start = Stopwatch.GetTimestamp();
        int n = RandomAccess.Read(sched, data, 0);
        int offset = data[..n].IndexOf((byte)' ') + 1;
        if (offset == 0 || !Utf8Parser.TryParse(data[offset..n], out long wait, out int used) ||
            offset + used >= n || data[offset + used] != ' ')
            throw new IOException("Expected Linux per-thread run queue time");
        if (getrusage(1, out Usage u) != 0) // RUSAGE_THREAD
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        // getrusage can charge a whole accounting tick at once. Read the
        // thread clock for elapsed CPU and use rusage only for switches.
        if (clock_gettime(3, out Timespec time) != 0) // CLOCK_THREAD_CPUTIME_ID
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        long cpu = time.Seconds * 1_000_000_000 + time.Nanoseconds;
        return new(start, cpu, wait, u.Voluntary, u.Involuntary);
    }

    internal void Reset()
    {
        Array.Clear(totals);
        boundary = 0;
    }

    internal void Observe(SenderTrace.Phase phase, long now, long elapsed)
    {
        // There is no per-thread baseline before the measurement barrier.
        if (now - boundary < 100_000) return;
        Snapshot s = Capture();
        if (elapsed >= 500_000 && boundary != 0)
        {
            long end = Stopwatch.GetTimestamp();
            ref Totals t = ref totals[(int)phase];
            t.Count++;
            t.Length += elapsed;
            t.Bracket += end - Math.Min(last.Time, now - elapsed);
            t.CpuNs += s.CpuNs - last.CpuNs;
            t.RunnableNs += s.RunnableNs - last.RunnableNs;
            t.Voluntary += s.Voluntary - last.Voluntary;
            t.Involuntary += s.Involuntary - last.Involuntary;
            if (s.Voluntary != last.Voluntary) t.WithVoluntary++;
            if (s.Involuntary != last.Involuntary) t.WithInvoluntary++;
        }
        last = s;
        boundary = now;
    }

    internal void Report(int lane)
    {
        for (int i = 1; i < totals.Length; i++)
        {
            ref Totals t = ref totals[i];
            Console.Error.WriteLine(string.Join(",", "GAP", lane, (SenderTrace.Phase)i, t.Count, t.Length,
                t.Bracket, t.CpuNs, t.RunnableNs, t.Voluntary, t.Involuntary, t.WithVoluntary, t.WithInvoluntary));
        }
    }
}
#endif
