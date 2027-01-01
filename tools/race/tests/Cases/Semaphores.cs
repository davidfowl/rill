/// <summary>A semaphore that one thread at a time can have is a lock if who takes it also releases it.</summary>
static class Semaphores
{
    public static void Order()
    {
        object a = new();
        var s = new SemaphoreSlim(1, 1);
        Deadlocks.InTurn(
            () => { s.Wait(); lock (a) { } s.Release(); },
            () => { lock (a) { s.Wait(); s.Release(); } });
    }

    // The second order is there before anything shows that the semaphore is a lock.
    public static void OrderKnownLate()
    {
        object a = new(), b = new();
        var s = new SemaphoreSlim(1);
        using ManualResetEventSlim took = new(), tried = new();
        Run.Together(
            () => { s.Wait(); lock (a) { } took.Set(); tried.Wait(); s.Release(); },
            () => { took.Wait(); lock (a) { tried.Set(); s.Wait(); s.Release(); } });
    }

    // It still has the semaphore after it tried to take it again.
    public static void OrderAfterTry()
    {
        object a = new();
        var s = new SemaphoreSlim(1, 1);
        Deadlocks.InTurn(
            () => { s.Wait(); if (s.Wait(0)) throw new Exception(); lock (a) { } s.Release(); },
            () => { lock (a) { s.Wait(); s.Release(); } });
    }

    public static void MutexOrder()
    {
        object a = new();
        using var m = new Mutex();
        Deadlocks.InTurn(
            () => { m.WaitOne(); lock (a) { } m.ReleaseMutex(); },
            () => { lock (a) { m.WaitOne(); m.ReleaseMutex(); } });
    }

    public static void Stuck()
    {
        object a = new();
        var s = new SemaphoreSlim(1, 1);
        using var both = new Barrier(2);
        Run.Together(() => { s.Wait(); both.SignalAndWait(); lock (a) { } }, () => { lock (a) { both.SignalAndWait(); s.Wait(); } });
    }

    public static void StuckHandle()
    {
        object a = new();
        using var s = new Semaphore(1, 1);
        using var both = new Barrier(2);
        Run.Together(() => { s.WaitOne(); both.SignalAndWait(); lock (a) { } }, () => { lock (a) { both.SignalAndWait(); s.WaitOne(); } });
    }

    // Unlike a lock, a semaphore can't be taken twice by the same thread.
    public static void StuckAgain()
    {
        var s = new SemaphoreSlim(1, 1);
        void Inner() { s.Wait(); s.Release(); }
        Inner();
        s.Wait();
        Inner();
    }

    public static void StuckTask()
    {
        var s = new SemaphoreSlim(1, 1);
        s.Wait();
        Task.Run(() => { s.Wait(); s.Release(); }).Wait();
    }

    public static void StuckMutex()
    {
        using Mutex a = new(), b = new();
        using var both = new Barrier(2);
        Run.Together(() => { a.WaitOne(); both.SignalAndWait(); b.WaitOne(); }, () => { b.WaitOne(); both.SignalAndWait(); a.WaitOne(); });
    }

    // Each thread releases what the other one waits for, and takes a while the first time.
    public static void Turns()
    {
        SemaphoreSlim mine = new(1), yours = new(0);
        object a = new();
        void Play(SemaphoreSlim wait, SemaphoreSlim release) => Run.Times(20, () =>
        {
            wait.Wait();
            lock (a) { }
            Thread.Sleep(100);
            release.Release();
        });
        Run.Together(() => Play(mine, yours), () => Play(yours, mine));
    }

    // Taken by one thread and released by another, over and over, in both orders with a lock.
    public static void HandedOver()
    {
        var s = new SemaphoreSlim(1);
        object a = new();
        Run.Times(50, () => Deadlocks.InTurn(
            () => { lock (a) s.Wait(); },
            () => { lock (a) { } s.Release(); }));
        Deadlocks.InTurn(() => { s.Wait(); lock (a) { } }, () => s.Release());
    }

    public static void Async()
    {
        var s = new SemaphoreSlim(1);
        int count = 0;
        async Task Count()
        {
            for (int i = 0; i < 200; i++)
            {
                await s.WaitAsync();
                try { count++; if (i % 10 == 0) await Task.Yield(); }
                finally { s.Release(); }
                s.Wait();
                count++;
                s.Release();
            }
        }
        Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(Count))).Wait();
        if (count != 3200) throw new Exception($"{count}");
    }

    public static void GivesUp()
    {
        object a = new();
        var s = new SemaphoreSlim(1);
        using var cancel = new CancellationTokenSource();
        Deadlocks.InTurn(
            () => { s.Wait(); lock (a) { } s.Release(); },
            () => { lock (a) if (s.Wait(10)) s.Release(); },
            () => { lock (a) { s.Wait(cancel.Token); s.Release(); } });
        s.Wait();
        s.Wait(1500);
        cancel.CancelAfter(1500);
        try { s.Wait(cancel.Token); } catch (OperationCanceledException) { }
    }

    // Two can have it at once, so having it twice or in another order is fine.
    public static void Two()
    {
        object a = new();
        var s = new SemaphoreSlim(2, 2);
        Deadlocks.InTurn(
            () => { s.Wait(); lock (a) { } s.Release(); },
            () => { lock (a) { s.Wait(); s.Wait(); s.Release(2); } });
    }

    public static void MutexAgain()
    {
        using var m = new Mutex();
        int count = 0;
        void Count() => Run.Times(500, () => { m.WaitOne(); m.WaitOne(); count++; m.ReleaseMutex(); m.ReleaseMutex(); });
        Run.Together(Count, Count, Count);
        if (count != 1500) throw new Exception($"{count}");
    }
}
