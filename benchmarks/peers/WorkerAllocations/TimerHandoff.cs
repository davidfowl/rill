using Rill;

// Diagnostic only. Add publishes a due callback before waking the worker
// while still holding the timer gate. Vary the time it takes Wake to return.
// Each fresh index has storage before either thread starts measuring.
internal sealed class TimerHandoff : Poller
{
    const int Trials = 2048;
    const int Warmup = 32;
    static readonly Action Callback = static () => { };
    readonly long[] bytes = new long[Trials], enter = new long[Trials];
    readonly int delay;
    readonly bool reuse;
    Timers target = null!;
    int request, started, done;
    Exception? error;

    TimerHandoff(int delay, bool reuse) => (this.delay, this.reuse) = (delay, reuse);

    internal static void Run()
    {
        // Account for any cost shifted from contention to construction.
        for (int i = 0; i < Warmup; i++) GC.KeepAlive(new Timers());
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Trials; i++) GC.KeepAlive(new Timers());
        long setup = GC.GetAllocatedBytesForCurrentThread() - start;
        Console.Error.WriteLine($"construct_B,{Trials},{setup}");
        Console.WriteLine("reuse,hold_spins,total_B,enter_B,count");
        foreach (var reuse in new[] { false, true })
            foreach (int delay in new[] { -1, 0, 16, 128, 1024 })
                new TimerHandoff(delay, reuse).Measure();
    }

    void Measure()
    {
        var worker = new Thread(Take) { IsBackground = true };
        worker.Start();
        var timer = new Timers();
        for (int i = 1; i <= Trials + Warmup; i++)
        {
            if (!reuse) timer = new Timers();
            // Pay for storage on the control thread. No timer remains due.
            if (!timer.Add(1, Callback, null).Cancel()) throw new InvalidOperationException();
            target = timer;
            timer.Add(1, Callback, delay < 0 ? null : this);
            if (delay < 0) Volatile.Write(ref request, i); // Uncontended reference.
            while (Volatile.Read(ref done) < i) Thread.SpinWait(4);
            if (error != null) throw new InvalidOperationException("Callback handoff failed", error);
        }
        worker.Join();
        foreach (var g in bytes.Zip(enter).GroupBy(pair => pair).OrderBy(g => g.Key))
            Console.WriteLine($"{(reuse ? 1 : 0)},{delay},{g.Key.First},{g.Key.Second},{g.Count()}");
    }

    internal override void Wake()
    {
        int i = request + 1;
        Volatile.Write(ref request, i);
        while (Volatile.Read(ref started) < i) Thread.SpinWait(4);
        if (delay > 0) Thread.SpinWait(delay);
    }

    void Take()
    {
        try
        {
            for (int i = 1; i <= Trials + Warmup; i++)
            {
                while (Volatile.Read(ref request) < i) Thread.SpinWait(4);
                WorkerMeter before = WorkerMeter.Snapshot();
                Volatile.Write(ref started, i);
                Action? callback = target.TakeDue(1);
                WorkerMeter after = WorkerMeter.Snapshot();
                if (callback != Callback || target.Next != long.MaxValue) throw new InvalidOperationException();
                int j = i - Warmup - 1;
                if (j >= 0)
                {
                    bytes[j] = after.Bytes - before.Bytes;
                    enter[j] = after.DueBytes - before.DueBytes;
                }
                Volatile.Write(ref done, i);
            }
        }
        catch (Exception ex)
        {
            error = ex;
            Volatile.Write(ref started, int.MaxValue);
            Volatile.Write(ref done, int.MaxValue);
        }
    }

    internal override void Arm(nint fd, bool write, bool first, long key) => throw new NotSupportedException();
    internal override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch) => throw new NotSupportedException();
    public override void Dispose() { }
}
