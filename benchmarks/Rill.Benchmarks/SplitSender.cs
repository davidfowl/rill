using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Lab;
using static System.Diagnostics.Stopwatch;

// Capacity diagnostic for a single writer and verifier on separate Linux CPUs.
// There is one FIFO slot per outstanding update. Only the verifier reads, and
// the writer cannot revisit a session until verification releases its slot.
internal sealed class SplitSender : IDisposable
{
    readonly record struct Slot(int Id, long Target, long Started, long Returned);

    [StructLayout(LayoutKind.Sequential)]
    struct Timespec
    {
        public long Seconds, Nanoseconds;
    }

    [DllImport("libc", SetLastError = true)]
    static extern int clock_gettime(int clock, out Timespec value);

    static long Cpu()
    {
        if (clock_gettime(3, out var time) != 0) // CLOCK_THREAD_CPUTIME_ID
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        return time.Seconds * 1_000_000_000 + time.Nanoseconds;
    }

    readonly List<Peer> peers;
    readonly int[] counts;
    readonly Slot[] ring;
    readonly byte[] masks = new byte[8192];
    readonly Thread reader;
    readonly AutoResetEvent start = new(false), done = new(false);
    readonly Histogram returned = new(), afterWrite = new(), write = new();
    readonly Histogram elapsed, scheduled, dispatch;
    long deadline, readerCpu, writerCpu, creditWait, longestWait, writeTicks;
    int limit, published, consumed, waits, peak, posted;
    volatile bool stopping;
    Exception? failure;
    internal long Starts, Verified, Late, BeforeSend, AfterSend;

    internal SplitSender(List<Peer> peers, int[] counts, int window, int cpu,
        Histogram elapsed, Histogram scheduled, Histogram dispatch)
    {
        this.peers = peers;
        this.counts = counts;
        this.elapsed = elapsed;
        this.scheduled = scheduled;
        this.dispatch = dispatch;
        ring = new Slot[window];
        reader = new Thread(() => Read(cpu)) { Name = "WebSocket verifier" };
        reader.Start();
        done.WaitOne();
        if (failure != null)
        {
            Dispose();
            throw new IOException("Cannot start verifier", failure);
        }
    }

    void Read(int cpu)
    {
        try
        {
            ThreadPlacement.Pin(cpu);
            Cpu();
            done.Set();
            while (true)
            {
                start.WaitOne();
                if (stopping) return;
                long begin = Cpu();
                for (int i = 0; i < limit; i++)
                {
                    // Acquire the slot and the expected state written by Peer.Update.
                    while (Volatile.Read(ref published) == i)
                    {
                        if (stopping) return;
                        Thread.SpinWait(1);
                    }
                    var item = ring[i % ring.Length];
                    peers[item.Id].Verify();
                    long now = GetTimestamp();
                    Volatile.Write(ref consumed, i + 1);
                    counts[item.Id]++;
                    elapsed.Add(now - item.Started);
                    scheduled.Add(now - item.Target);
                    afterWrite.Add(now - item.Returned);
                    if (now < deadline) Verified++;
                    if (now - item.Target >= 500_000)
                    {
                        Late++;
                        BeforeSend += item.Started - item.Target;
                        AfterSend += now - item.Started;
                    }
                }
                readerCpu = Cpu() - begin;
                done.Set();
            }
        }
        catch (Exception ex)
        {
            Volatile.Write(ref failure, ex);
            done.Set();
        }
    }

    internal void Reset()
    {
        returned.Reset();
        afterWrite.Reset();
        write.Reset();
    }

    // Same connection order and continuous sequence numbers through warm-up,
    // primer and measurement. Only the last phase contributes to the report.
    internal int Drive(int offset, long from, long stop, int updates, int rate, int group)
    {
        deadline = stop;
        limit = updates;
        published = consumed = waits = peak = posted = 0;
        Starts = Verified = Late = BeforeSend = AfterSend = creditWait = longestWait = writeTicks = 0;
        int mask = masks.Length;
        long begin = Cpu();
        start.Set();
        for (int i = 0; i < limit; i++)
        {
            long target = from + (long)i * Frequency / rate;
            ArrivalBatch.Wait(target, false);
            int depth = i - Volatile.Read(ref consumed);
            if (depth == ring.Length)
            {
                waits++;
                long since = GetTimestamp();
                do
                {
                    if (Volatile.Read(ref failure) != null) throw new IOException("Verifier failed", failure);
                    Thread.SpinWait(1);
                    depth = i - Volatile.Read(ref consumed);
                } while (depth == ring.Length);
                long delay = GetTimestamp() - since;
                creditWait += delay;
                longestWait = Math.Max(longestWait, delay);
            }
            peak = Math.Max(peak, depth + 1);
            if (offset % 1024 == 0) offset++;
            int id = offset;
            if (++offset == peers.Count) offset = 0;
            long stamp = GetTimestamp();
            if (mask == masks.Length)
            {
                RandomNumberGenerator.Fill(masks);
                mask = 0;
            }
            peers[id].Update(id % 17 - 8, masks.AsSpan(mask, 4));
            mask += 4;
            long end = GetTimestamp();
            ring[i % ring.Length] = new(id, target, stamp, end);
            // Publication can be delayed to reduce wake-ups. Never defer
            // dispatch or reset the arrival clock to form a group.
            if ((i + 1) % group == 0 || i + 1 == limit) Volatile.Write(ref published, i + 1);
            if (stamp < deadline) Starts++;
            if (end < deadline) posted++;
            dispatch.Add(stamp - target);
            returned.Add(end - target);
            write.Add(end - stamp);
            writeTicks += end - stamp;
        }
        writerCpu = Cpu() - begin;
        done.WaitOne();
        if (failure != null) throw new IOException("Verifier failed", failure);
        if (consumed != limit || returned.Count != limit || afterWrite.Count != limit || write.Count != limit ||
            Verified > posted || posted > Starts || Starts - Verified > ring.Length || peak > ring.Length)
            throw new IOException("Split sender accounting mismatch");
        return offset;
    }

    internal void Report() => Console.Error.WriteLine(string.Join(",", "SPLIT", limit, posted,
        returned.P(990), afterWrite.P(990), peak, waits, creditWait, longestWait, writerCpu, readerCpu,
        writeTicks, write.P(990), write.Max, limit - returned.Bins.Take(500).Sum()));

    public void Dispose()
    {
        stopping = true;
        start.Set();
        reader.Join();
        start.Dispose();
        done.Dispose();
    }
}
