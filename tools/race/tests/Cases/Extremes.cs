// Programs that do a lot of something, or end or unload code while it's in use.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

static class Extremes
{
    // The program ends while its background threads take locks and start threads.
    public static void ExitWhileBusy()
    {
        for (int i = 0; i < 4; i++)
        {
            new Thread(() =>
            {
                object a = new(), b = new();
                while (true) lock (a) lock (b) GC.KeepAlive(new object());
            }) { IsBackground = true }.Start();
            new Thread(() => { while (true) { var t = new Thread(() => { }) { IsBackground = true }; t.Start(); t.Join(); } }) { IsBackground = true }.Start();
        }
        Thread.Sleep(150);
    }

    // Two locks at a time of many, always the lower one first, as with accounts that have numbers.
    public static void ManyOrders()
    {
        var locks = Enumerable.Range(0, 400).Select(_ => new object()).ToArray();
        var time = Stopwatch.StartNew();
        Run.Together(Enumerable.Range(0, 8).Select(n => (Action)(() =>
        {
            var random = new Random(n);
            for (int i = 0; i < 5000; i++)
            {
                int a = random.Next(399), b = random.Next(a + 1, 400);
                lock (locks[a]) lock (locks[b]) { }
            }
        })).ToArray());
        if (time.Elapsed > TimeSpan.FromSeconds(30)) throw new Exception($"it took {time.Elapsed}");
    }

    // More than the detector can follow.
    public static void ManyThreads()
    {
        using var go = new ManualResetEventSlim();
        int started = 0, here = 0;
        var all = Enumerable.Range(0, 2100).Select(_ => new Thread(() => { Interlocked.Increment(ref here); go.Wait(); }, 128 * 1024)).ToArray();
        try { foreach (var t in all) { t.Start(); started++; } }
        catch (OutOfMemoryException) { }
        while (Volatile.Read(ref here) < started) Thread.Sleep(1);
        go.Set();
        foreach (var t in all.Take(started)) t.Join();
        // Not before they end, as the console may need a thread.
        if (started < all.Length) Console.WriteLine($"only {started} threads, as this system allows no more");
    }

    sealed class Collectible() : AssemblyLoadContext(isCollectible: true);

    // Runs a static method of this class in a copy of this assembly, and unloads that.
    static void InCopy(string method, params object[] arguments)
    {
        WeakReference context = Load(method, arguments);
        for (int i = 0; context.IsAlive && i < 100; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        if (context.IsAlive) throw new Exception("the copy is still there");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Load(string method, object[] arguments)
    {
        var context = new Collectible();
        context.LoadFromAssemblyPath(typeof(Extremes).Assembly.Location).GetType(nameof(Extremes))!.GetMethod(method)!.Invoke(null, arguments);
        context.Unload();
        return new WeakReference(context);
    }

    public static void RaceInCopy()
    {
        var box = new Box();
        Run.Together(() => Run.Times(1000, () => box.Value++), () => Run.Times(1000, () => box.Value++));
    }

    public static void OrderInCopy(object a, object b) => Deadlocks.InTurn(() => { lock (a) lock (b) { } });

    // Races in code that is gone right after, many times so that the report gets in the way.
    public static void RacesInUnloaded() => Run.Times(40, () => InCopy(nameof(RaceInCopy)));

    // One of the orders was in code that is long gone.
    public static void OrderInUnloaded()
    {
        object a = new(), b = new();
        InCopy(nameof(OrderInCopy), a, b);
        Run.Times(5, () => InCopy(nameof(OrderInCopy), new object(), new object())); // code at the same place
        Deadlocks.InTurn(() => { lock (b) lock (a) { } });
    }
}
