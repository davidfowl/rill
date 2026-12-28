using System.Runtime.InteropServices;
using static System.Diagnostics.Stopwatch;

// Client-only pacing control. Release each FIFO refill when its last arrival
// is due. Every update keeps its individual target and cost.
internal static class ArrivalBatch
{
    // A reply out of order can stay outstanding for a full rotation.
    // Reserve only the prefix that can actually be sent, before advancing
    // the shared arrival counter. Active credits exclude silent sessions.
    internal static int ReadySlots(ReadOnlySpan<long> pending, int start, int offset, int free, bool silent)
    {
        int count = 0, slot = offset - start;
        for (int i = 0; i < pending.Length && count < free; i++)
        {
            if (pending[slot] != 0) break;
            if (!silent || (start + slot) % 1024 != 0) count++;
            if (++slot == pending.Length) slot = 0;
        }
        return count;
    }

    // The direct client drains the entire group before refilling. Move
    // just the last position to the front. The socket and both clocks
    // travel together, including in a short final group or at lane wrap.
    internal static (int Socket, int Slot) TailFirst(int start, int end, int next, int count, int index)
    {
        int slot = index == 0 ? count - 1 : index - 1;
        int socket = next - count + slot;
        if (socket < start) socket += end - start;
        return (socket, slot);
    }

    internal static int ActiveSlots(int start, int end, int offset, int window)
    {
        // Every 1024th socket is silent. The window spans at most one wrap.
        static int SilentBefore(int index) => (index + 1023) / 1024;
        int after = offset + window;
        int silent = SilentBefore(Math.Min(end, after)) - SilentBefore(offset);
        if (after > end) silent += SilentBefore(start + (after - end)) - SilentBefore(start);
        return window - silent;
    }

    internal static long Last(long ordinal, long limit, int stride, int capacity) =>
        ordinal + Math.Min((limit - ordinal - 1) / stride, capacity - 1) * stride;

    // lastClaimed starts at -1. Claim actual sends only. The caller stops
    // at limit even when the final reservation extends beyond it.
    internal static long Claim(ref long lastClaimed, int size) =>
        Interlocked.Add(ref lastClaimed, size) - size + 1;

    // Spend extra credits only when enough unclaimed arrivals are already
    // due to fill every sender's window. Count actual updates in this
    // reservation, even when a silent slot falls inside the larger window.
    // Losing a race falls back to one normal refill. Never spin for a burst.
    internal static long TryClaimBacklog(ref long lastClaimed, long limit, long elapsed, int rate,
        int senders, int window, int active)
    {
        long previous = Volatile.Read(ref lastClaimed);
        long threshold = previous + (long)senders * window;
        if (threshold >= limit || elapsed < (long)((Int128)threshold * Frequency / rate)) return -1;
        return Interlocked.CompareExchange(ref lastClaimed, previous + active, previous) == previous
            ? previous + 1 : -1;
    }

    // Leave future work unclaimed while asleep. A different sender can
    // acquire this range if it wakes first. On losing the race, reserve
    // once instead of contending again. A sender that keeps waking last
    // would otherwise starve its active connections until their timers fire.
    internal static long ClaimDue(ref long lastClaimed, int size, long limit, long origin, int rate, ref long reservations)
    {
        long previous = Volatile.Read(ref lastClaimed);
        long first = previous + 1;
        if (first >= limit) return limit;
        long last = Last(first, limit, 1, size);
        Wait(origin + (long)(((Int128)last * Frequency) / rate), true);
        if (Interlocked.CompareExchange(ref lastClaimed, last, previous) == previous)
            return first;

        first = Claim(ref lastClaimed, size);
        if (first >= limit) return limit;
        reservations++;
        last = Last(first, limit, 1, size);
        Wait(origin + (long)(((Int128)last * Frequency) / rate), true);
        return first;
    }

    [StructLayout(LayoutKind.Sequential)]
    readonly struct Timespec(long seconds, long nanoseconds)
    {
        internal readonly long Seconds = seconds;
        internal readonly long Nanoseconds = nanoseconds;
    }

    [DllImport("libc", SetLastError = true)]
    static extern int nanosleep(in Timespec request, nint remaining);

    // Diagnostic on a dedicated Linux sender thread only. The server and
    // other client threads retain their inherited timer slack.
    [DllImport("libc", SetLastError = true)]
    static extern int prctl(int option, nuint arg2, nuint arg3, nuint arg4, nuint arg5);

    internal static int SetTimerSlack(int ns)
    {
        const int PR_SET_TIMERSLACK = 29, PR_GET_TIMERSLACK = 30;
        int prior = Read();
        if (prctl(PR_SET_TIMERSLACK, (nuint)ns, 0, 0, 0) != 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        if (Read() != ns) throw new IOException("Unexpected sender timer slack");
        return prior;

        static int Read()
        {
            int result = prctl(PR_GET_TIMERSLACK, 0, 0, 0, 0);
            if (result < 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
            return result;
        }
    }

    internal static void Wait(long release, bool sleep)
    {
        long left;
        while ((left = release - GetTimestamp()) > 0)
        {
            if (!sleep) { Thread.SpinWait(1); continue; }
            // 64-bit Linux Stopwatch ticks are ns. Use relative time so the
            // clocks need no common epoch. Recheck on interruption or wake.
            if (nanosleep(new(left / Frequency, left % Frequency), 0) != 0)
            {
                int error = Marshal.GetLastPInvokeError();
                if (error != 4) throw new System.ComponentModel.Win32Exception(error); // EINTR
            }
        }
    }
}
