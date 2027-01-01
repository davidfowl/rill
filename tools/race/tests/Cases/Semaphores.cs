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

    static async Task Use(SemaphoreSlim s, Func<Task>? inside = null)
    {
        await s.WaitAsync();
        try { if (inside is not null) await inside(); }
        finally { s.Release(); }
    }

    // An async method that calls another one that needs the semaphore it has.
    public static void StuckAsyncAgain()
    {
        var s = new SemaphoreSlim(1, 1);
        async Task Outer()
        {
            await Use(s);
            await Use(s, async () => { await Task.Delay(1); await Use(s); });
        }
        Outer().Wait();
    }

    // No thread is stuck, only the async methods.
    public static void StuckAsyncOrder()
    {
        SemaphoreSlim a = new(1, 1), b = new(1, 1);
        using var both = new Barrier(2);
        async Task Both(SemaphoreSlim first, SemaphoreSlim second)
        {
            await first.WaitAsync();
            await Task.Yield();
            both.SignalAndWait();
            await second.WaitAsync();
        }
        Task.WhenAll(Task.Run(() => Both(a, b)), Task.Run(() => Both(b, a))).Wait();
    }

    // The thread has the semaphore, and waits for a task that needs it.
    public static void StuckAsyncBlocked()
    {
        var s = new SemaphoreSlim(1, 1);
        s.Wait();
        Use(s).Wait();
    }

    // The async method needs a lock that is held by a thread that waits for its semaphore.
    public static void StuckAsyncAndLock()
    {
        object a = new();
        var s = new SemaphoreSlim(1, 1);
        using var both = new Barrier(2);
        async Task Async()
        {
            await s.WaitAsync();
            await Task.Yield();
            both.SignalAndWait();
            lock (a) { }
        }
        var task = Task.Run(Async);
        lock (a) { both.SignalAndWait(); s.Wait(); }
        task.Wait();
    }

    sealed class AsyncLock
    {
        readonly SemaphoreSlim s = new(1, 1);
        sealed class Releaser(SemaphoreSlim s) : IDisposable { public void Dispose() => s.Release(); }
        public async Task<IDisposable> Take(bool slowly = false)
        {
            await s.WaitAsync();
            if (slowly) await Task.Delay(20);
            return new Releaser(s);
        }
    }

    // The method that took the semaphore has ended, and its caller has it.
    public static void StuckAsyncLock()
    {
        var gate = new AsyncLock();
        async Task Inner() { using (await gate.Take()) await Task.Yield(); }
        async Task Outer(bool slowly) { using (await gate.Take(slowly)) { await Task.Delay(1); await Inner(); } }
        async Task All()
        {
            await Inner();
            await Outer(true);
        }
        All().Wait();
    }

    // It got the semaphore from someone else who released it, and not at once.
    public static void StuckAsyncQueued()
    {
        var s = new SemaphoreSlim(1, 1);
        async Task Twice() { await s.WaitAsync(); await Task.Yield(); await s.WaitAsync(); }
        Task first = Use(s, () => Task.Delay(50)), second = Twice();
        Task.WhenAll(first, second).Wait();
    }

    public static void AsyncUse()
    {
        SemaphoreSlim s = new(1, 1), t = new(1, 1);
        var gate = new AsyncLock();
        int count = 0;
        async Task Count(int n)
        {
            for (int i = 0; i < 100; i++)
            {
                await Use(s, async () =>
                {
                    if (i % 7 == n % 7) await Task.Yield();
                    await Use(t, async () => { count++; if (i % 5 == 0) await Task.Delay(1); });
                });
                using (await gate.Take(i % 20 == n)) { if (i % 3 == 0) await Task.Yield(); }
                if (await s.WaitAsync(0)) s.Release();
                if (await s.WaitAsync(1)) { await Task.Yield(); s.Release(); }
                using var cancel = new CancellationTokenSource(n % 2);
                try { await s.WaitAsync(cancel.Token); s.Release(); } catch (OperationCanceledException) { }
            }
        }
        Task.WhenAll(Enumerable.Range(0, 8).Select(n => Task.Run(() => Count(n)))).Wait();
        if (count != 800) throw new Exception($"{count}");
    }

    // One method takes it and another one releases it a while later. Each waits for the
    // other meanwhile, which looks like a circle if the first one still had it.
    public static void AsyncHandedOver()
    {
        var s = new SemaphoreSlim(1, 1);
        async Task Take() { for (int i = 0; i < 4; i++) { await s.WaitAsync(); await Task.Yield(); } }
        async Task Release() { for (int i = 0; i < 3; i++) { await Task.Delay(700); s.Release(); } }
        Task.WhenAll(Take(), Release()).Wait();
    }

    // Waits that end by themselves.
    public static void AsyncGivesUp()
    {
        var s = new SemaphoreSlim(1, 1);
        async Task Run()
        {
            await Use(s);
            await s.WaitAsync();
            await Task.Yield();
            if (await s.WaitAsync(1500)) throw new Exception();
            using var cancel = new CancellationTokenSource(1500);
            try { await s.WaitAsync(cancel.Token); throw new Exception(); } catch (OperationCanceledException) { }
            await Task.WhenAny(s.WaitAsync(), Task.Delay(1500));
            s.Release();
            s.Release();
        }
        Run().Wait();
    }
}
