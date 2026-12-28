using System.Runtime.InteropServices;

// CLOCK_THREAD_CPUTIME_ID for a single 64-bit Linux client thread.
internal static class SenderCpu
{
    [StructLayout(LayoutKind.Sequential)]
    struct Timespec
    {
        public long Seconds, Nanoseconds;
    }

    [DllImport("libc", SetLastError = true)]
    static extern int clock_gettime(int clock, out Timespec value);

    internal static long Now()
    {
        if (clock_gettime(3, out var time) != 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        return time.Seconds * 1_000_000_000 + time.Nanoseconds;
    }

    // Client capacity control. Measure scheduled thread CPU, excluding
    // descheduling. Count the clock reads and any overshoot as work too.
    internal static long Spend(long nanoseconds)
    {
        long start = Now(), elapsed;
        do
        {
            Thread.SpinWait(8);
            elapsed = Now() - start;
        } while (elapsed < nanoseconds);
        return elapsed;
    }
}
