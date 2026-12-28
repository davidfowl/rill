using System.Runtime.InteropServices;
using Rill;

// Diagnostic only. Set affinity from the thread itself, before warm-up.
// The requested CPU must already be in this thread's allowed mask.
internal static class ThreadPlacement
{
    const int Words = 16;
    const int Bytes = Words * sizeof(ulong);

    [DllImport("libc", SetLastError = true)]
    static extern int sched_getaffinity(int pid, nuint size, ref ulong mask);
    [DllImport("libc", SetLastError = true)]
    static extern int sched_setaffinity(int pid, nuint size, ref ulong mask);

    internal static int[]? Read(string variable, int threads)
    {
        if (Environment.GetEnvironmentVariable(variable) is not { } list) return null;
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        var cpus = new int[threads];
        int count = 0;
        foreach (var range in list.AsSpan().Split(','))
        {
            if (count == threads || !int.TryParse(list.AsSpan()[range], out int cpu) ||
                (uint)cpu >= 64 * Words || cpus.AsSpan(0, count).Contains(cpu))
                throw new ArgumentException($"Expected one distinct Linux CPU per thread in {variable}");
            cpus[count++] = cpu;
        }
        if (count != threads) throw new ArgumentException($"Expected {threads} CPUs in {variable}");
        return cpus;
    }

    static void Check(int result)
    {
        if (result < 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
    }

    internal static void Pin(int cpu)
    {
        if ((uint)cpu >= 64 * Words) throw new ArgumentOutOfRangeException(nameof(cpu));
        Span<ulong> mask = stackalloc ulong[Words];
        Check(sched_getaffinity(0, Bytes, ref mask[0]));
        ulong bit = 1UL << (cpu % 64);
        if ((mask[cpu / 64] & bit) == 0) throw new ArgumentException($"CPU {cpu} outside allowed mask");
        mask.Clear();
        mask[cpu / 64] = bit;
        Check(sched_setaffinity(0, Bytes, ref mask[0]));
        Check(sched_getaffinity(0, Bytes, ref mask[0]));
        for (int i = 0; i < Words; i++)
            if (mask[i] != (i == cpu / 64 ? bit : 0)) throw new IOException("Unexpected CPU assignment");
    }

    // On Linux the scheduler class is per thread. Change only the worker
    // executing the startup callback, before it receives any traffic.
    [DllImport("libc", SetLastError = true)]
    static extern int sched_setscheduler(int pid, int policy, in int priority);
    [DllImport("libc", SetLastError = true)]
    static extern int sched_getscheduler(int pid);

    static void SetBatch()
    {
        const int Batch = 3, Priority = 0; // Linux SCHED_BATCH requires zero static priority.
        Check(sched_setscheduler(0, Batch, Priority));
        int current = sched_getscheduler(0);
        Check(current);
        if (current != Batch) throw new IOException("Unexpected Linux worker scheduling class");
    }

    internal static void Workers(Func<long, Action, int, TimerToken> schedule, int workers, string work)
    {
        var cpus = Read(work == "ws" ? "RILL_WS_WORKER_CPUS" : "RILL_NET_CPUS", workers);
        bool batch = Environment.GetEnvironmentVariable("RILL_WORKER_SCHED") switch
        {
            null => false,
            "batch" when cpus != null => true,
            _ => throw new ArgumentException("RILL_WORKER_SCHED=batch needs pinned Linux workers")
        };
        if (cpus == null) return;
        for (int index = 0; index < workers; index++)
        {
            int cpu = cpus[index];
            // Startup is synchronous. Publish the result directly to the
            // control thread and keep task continuations out of the AOT host.
            bool ready = false;
            Exception? failure = null;
            schedule(0, () =>
            {
                try
                {
                    Pin(cpu);
                    if (batch) SetBatch();
                }
                catch (Exception ex) { failure = ex; }
                Volatile.Write(ref ready, true);
            }, index);
            if (!SpinWait.SpinUntil(() => Volatile.Read(ref ready), 10_000))
                throw new TimeoutException("Worker placement");
            if (failure != null) throw new InvalidOperationException("Worker placement failed", failure);
        }
    }
}
