using System.Runtime.InteropServices;
using Rill;

// Diagnostic only. Set affinity from the thread itself, before warm-up.
// The requested CPU must already be in this thread's allowed mask.
internal static unsafe class ThreadPlacement
{
    const int Words = 16;
    const int Bytes = Words * sizeof(ulong);

    [DllImport("libc", SetLastError = true)]
    static extern int sched_getaffinity(int pid, nuint size, ulong* mask);
    [DllImport("libc", SetLastError = true)]
    static extern int sched_setaffinity(int pid, nuint size, ulong* mask);

    internal static int[]? Read(string variable, int threads)
    {
        if (Environment.GetEnvironmentVariable(variable) is not { } list) return null;
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        var cpus = list.Split(',').Select(int.Parse).ToArray();
        if (cpus.Length != threads || cpus.Distinct().Count() != threads || cpus.Any(c => (uint)c >= 64 * Words))
            throw new ArgumentException($"Expected one distinct Linux CPU per thread in {variable}");
        return cpus;
    }

    static void Check(int result)
    {
        if (result < 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
    }

    internal static void Pin(int cpu)
    {
        if ((uint)cpu >= 64 * Words) throw new ArgumentOutOfRangeException(nameof(cpu));
        ulong* mask = stackalloc ulong[Words];
        Check(sched_getaffinity(0, Bytes, mask));
        ulong bit = 1UL << (cpu % 64);
        if ((mask[cpu / 64] & bit) == 0) throw new ArgumentException($"CPU {cpu} outside allowed mask");
        new Span<ulong>(mask, Words).Clear();
        mask[cpu / 64] = bit;
        Check(sched_setaffinity(0, Bytes, mask));
        Check(sched_getaffinity(0, Bytes, mask));
        for (int i = 0; i < Words; i++)
            if (mask[i] != (i == cpu / 64 ? bit : 0)) throw new IOException("Unexpected CPU assignment");
    }

    internal static void Workers(Func<long, Action, int, TimerToken> schedule, int workers)
    {
        var cpus = Read("RILL_WS_WORKER_CPUS", workers);
        if (cpus == null) return;
        for (int index = 0; index < workers; index++)
        {
            int cpu = cpus[index];
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            schedule(0, () =>
            {
                try { Pin(cpu); ready.SetResult(); }
                catch (Exception ex) { ready.SetException(ex); }
            }, index);
            ready.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        }
    }
}
