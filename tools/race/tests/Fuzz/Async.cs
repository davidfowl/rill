// Async methods that take semaphores in random orders, and now and then block a thread.
// Everything else in them ends, so if nothing moves for a while, they wait for each other.
static class AsyncPrograms
{
    sealed class Releaser(SemaphoreSlim s) : IDisposable { public void Dispose() => s.Release(); }

    public static string Run(int seed, bool trace)
    {
        ThreadPool.SetMinThreads(32, 32);
        var random = new Random(seed);
        var all = Enumerable.Range(0, random.Next(2, 6)).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
        object monitor = new();
        double mistakes = random.Next(3) switch { 0 => 0, 1 => 0.1, _ => 0.6 };
        long steps = 0;
        // Each was released by who took it before anyone can wait for itself.
        foreach (var s in all) { s.Wait(); s.Release(); }

        var actors = Enumerable.Range(0, random.Next(1, 6)).Select(n =>
        {
            var own = new Random(seed * 1000 + n);
            return Task.Run(async () => { for (int i = 0; i < 15; i++) await Level(n, own, []); });
        }).ToArray();

        long last = -1;
        int still = 0;
        while (!Task.WaitAll(actors, 50))
        {
            if (random.Next(10) == 0) Actor.Collect();
            long now = Interlocked.Read(ref steps);
            still = now == last ? still + 1 : 0;
            last = now;
            if (still >= 60) return "stuck";
        }
        return "clean";

        void Say(int n, string what) { if (trace) Console.WriteLine($"  {n}: {what}"); }

        async Task Pause(Random r)
        {
            switch (r.Next(6))
            {
                case 0: await Task.Yield(); break;
                case 1: await Task.Delay(1); break;
                case 2: await Task.Run(() => { }).ConfigureAwait(false); break;
            }
        }

        async Task<IDisposable> Take(SemaphoreSlim s, Random r)
        {
            if (r.Next(3) == 0) await Pause(r);
            await s.WaitAsync().ConfigureAwait(false);
            if (r.Next(3) == 0) await Pause(r);
            return new Releaser(s);
        }

        async ValueTask<bool> TryTake(SemaphoreSlim s, Random r)
        {
            if (r.Next(2) == 0) return await s.WaitAsync(r.Next(2));
            using var cancel = new CancellationTokenSource(r.Next(2));
            try { await s.WaitAsync(cancel.Token); return true; }
            catch (OperationCanceledException) { return false; }
        }

        // Takes one more than it has, does something, and lets go of it.
        async Task Level(int n, Random r, int[] held)
        {
            Interlocked.Increment(ref steps);
            await Pause(r);
            if (held.Length == all.Length || r.Next(4) == 0) return;
            bool mistake = r.NextDouble() < mistakes;
            int low = held.Length == 0 || mistake ? 0 : held.Max() + 1;
            if (low >= all.Length) return;
            int id = r.Next(low, all.Length);
            if (held.Contains(id) && r.Next(4) != 0) return; // it would wait for itself
            int[] now = [.. held, id];
            SemaphoreSlim s = all[id];
            int how = r.Next(8);
            Say(n, $"[{string.Join(' ', held)}] wants {id} ({how})");
            switch (how)
            {
                case 0: // the thread keeps it, and nothing is awaited meanwhile
                    s.Wait();
                    if (r.Next(2) == 0) lock (monitor) { }
                    s.Release();
                    break;
                case 1:
                    if (!await TryTake(s, r)) break;
                    try { await Level(n, r, now); } finally { s.Release(); }
                    break;
                case 2 or 3:
                    using (await Take(s, r)) await Level(n, r, now);
                    break;
                case 4:
                    using (Take(s, r).Result) Level(n, r, now).Wait();
                    break;
                default:
                    await s.WaitAsync();
                    try
                    {
                        await Level(n, r, now);
                        if (r.Next(3) == 0) throw new InvalidOperationException();
                    }
                    catch (InvalidOperationException) { }
                    finally { s.Release(); }
                    break;
            }
            Say(n, $"[{string.Join(' ', held)}] is done with {id}");
            if (r.Next(2) == 0) await Level(n, r, held);
        }
    }
}
