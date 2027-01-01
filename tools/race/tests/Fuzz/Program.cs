// Random programs that take locks, with the right answer worked out on the side.
//
//   Fuzz turns <seed>      the threads run one after the other, so they can't get stuck
//   Fuzz together <seed>   they run at the same time, and may
//   Fuzz async <seed>      async methods with semaphores, see Async.cs
//
// FUZZ_WITHOUT turns kinds of locking off, to see which one a difference comes from: any of
// "forever" (TryEnter without a limit), "wait" (Monitor.Wait), "try", "modern" (Lock),
// "semaphore" (both kinds), "mutex", "collect", "throw", "interrupt" and "hash".
//
// The last line says what the detector should have reported: "clean", "possible" or "stuck".
// It comes from a record of what each thread did, by a search that is written to be obvious
// and shares nothing with the detector. fuzz.sh compares the two.
using System.Runtime.CompilerServices;

int seed = int.Parse(args[1]);
bool together = args[0] == "together";
bool trace = args.Length > 2;
if (args[0] == "async")
{
    string end = AsyncPrograms.Run(seed, trace);
    Console.WriteLine(end);
    Console.Out.Flush();
    Environment.Exit(0);
}
var random = new Random(seed);

int lockCount = random.Next(2, 7), scripts = random.Next(2, 7);
_ = new byte[random.Next(5000)];
var locks = new Gate[lockCount];
for (int i = 0; i < lockCount; i++)
{
    var kind = random.Next(8) switch { 0 or 1 => Kind.Modern, 2 => Kind.Slim, 3 => Kind.Semaphore, 4 => Kind.Mutex, _ => Kind.Monitor };
    bool has = kind switch { Kind.Modern => Gate.Has("modern"), Kind.Slim or Kind.Semaphore => Gate.Has("semaphore"), _ => Gate.Has("mutex") };
    locks[i] = new Gate(i, has ? kind : Kind.Monitor);
    if (random.Next(4) == 0 && Gate.Has("hash")) locks[i].GetHashCodes(); // stored where the lock's state would go
    if (random.Next(3) == 0) _ = new byte[random.Next(3000)]; // garbage between them, so that they move
}

// Most programs keep to one order with now and then a mistake. Others are chaos.
double mistakes = random.Next(together ? 5 : 3) switch { 0 => 0, 1 => 0.1, 2 => 1, _ => 0 };
bool gate = random.Next(4) == 0; // some threads take lock 0 around everything
var actors = new Actor[scripts];
for (int i = 0; i < scripts; i++) actors[i] = new Actor(locks, new Random(seed * 1000 + i), mistakes, gate && random.Next(5) != 0, together) { Trace = trace };

if (!together)
{
    bool pool = random.Next(3) == 0; // the same thread may then run several
    foreach (var actor in actors)
    {
        if (pool) Task.Run(actor.Run).Wait();
        else
        {
            var thread = new Thread(actor.Run);
            thread.Start();
            thread.Join();
        }
        if (random.Next(4) == 0) Actor.Collect();
    }
}
else
{
    var threads = actors.Select(a => new Thread(a.Run) { IsBackground = true }).ToArray();
    foreach (var t in threads) t.Start();
    long last = -1;
    int still = 0;
    while (threads.Any(t => t.IsAlive))
    {
        Thread.Sleep(50);
        if (random.Next(10) == 0) Actor.Collect();
        long now = actors.Sum(a => Volatile.Read(ref a.Steps));
        still = now == last ? still + 1 : 0;
        last = now;
        // Nothing has moved for 3 s. Every wait below that isn't for a lock is shorter.
        if (still < 60) continue;
        Console.WriteLine("stuck");
        Console.Out.Flush();
        Environment.Exit(0);
    }
    foreach (var t in threads) t.Join(); // IsAlive orders nothing
}
Console.WriteLine(Oracle.CanDeadlock(actors.SelectMany(a => a.Asked).ToList()) ? "possible" : "clean");

/// <summary>A thread waited for a lock while it held others.</summary>
record Ask(int Thread, int Wanted, int[] Held);

static class Oracle
{
    // Is there a set of two to five asks by different threads, in some order, where each wants
    // a lock that the next one holds, and no lock is held by two of them?
    public static bool CanDeadlock(List<Ask> all)
    {
        var asks = all.DistinctBy(a => (a.Thread, a.Wanted, string.Join(",", a.Held.Order()))).ToList();
        return asks.Any(first => Extend([first]));

        bool Extend(List<Ask> chain)
        {
            if (chain.Count >= 2 && chain[0].Held.Contains(chain[^1].Wanted)) return true;
            if (chain.Count == 5) return false;
            return asks.Any(next => next.Held.Contains(chain[^1].Wanted)
                && chain.All(c => c.Thread != next.Thread && !c.Held.Intersect(next.Held).Any())
                && Extend([.. chain, next]));
        }
    }
}

enum Kind { Monitor, Modern, Slim, Semaphore, Mutex }

/// <summary>One lock, of any kind, and the many ways to take it.</summary>
sealed class Gate(int id, Kind kind)
{
    static readonly string without = Environment.GetEnvironmentVariable("FUZZ_WITHOUT") ?? "";
    public static bool Has(string what) => !without.Contains(what);
    readonly object monitor = new();
    readonly Lock modernLock = new();
    readonly SemaphoreSlim slim = new(1);
    readonly WaitHandle handle = kind == Kind.Mutex ? new Mutex() : new Semaphore(1, 1);
    readonly bool modern = kind == Kind.Modern;
    public int Id => id;
    public bool CanWait => kind == Kind.Monitor;
    public bool Again => kind is not (Kind.Slim or Kind.Semaphore); // a thread can take it twice
    public void GetHashCodes() => _ = monitor.GetHashCode() + modernLock.GetHashCode();

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Enter(int how)
    {
        if (kind == Kind.Slim)
        {
            if (how % 3 == 0) slim.Wait();
            else if (how % 3 == 1) slim.Wait(Timeout.Infinite);
            else slim.Wait(Timeout.InfiniteTimeSpan, default);
            return;
        }
        if (kind is Kind.Semaphore or Kind.Mutex)
        {
            if (how % 2 == 0) handle.WaitOne();
            else handle.WaitOne(Timeout.InfiniteTimeSpan);
            return;
        }
        if (modern)
        {
            if (how % 2 == 0) modernLock.Enter();
            else _ = modernLock.EnterScope(); // Exit ends it
            return;
        }
        bool taken = false;
        switch (how % (Has("forever") ? 4 : 2))
        {
            case 0: Monitor.Enter(monitor); break;
            case 1: Monitor.Enter(monitor, ref taken); break;
            case 2: Monitor.TryEnter(monitor, Timeout.Infinite); break; // waits like Enter
            default: Monitor.TryEnter(monitor, Timeout.Infinite, ref taken); break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool Try(int how)
    {
        if (kind == Kind.Slim) return how % 2 == 0 ? slim.Wait(0) : slim.Wait(1);
        if (kind is Kind.Semaphore or Kind.Mutex) return handle.WaitOne(how % 2);
        if (modern) return how % 3 == 0 ? modernLock.TryEnter(1) : how % 3 == 1 ? modernLock.TryEnter(TimeSpan.Zero) : modernLock.TryEnter();
        bool taken = false;
        switch (how % 4)
        {
            case 0: return Monitor.TryEnter(monitor);
            case 1: return Monitor.TryEnter(monitor, 1);
            case 2: Monitor.TryEnter(monitor, ref taken); return taken;
            default: Monitor.TryEnter(monitor, TimeSpan.FromMilliseconds(1), ref taken); return taken;
        }
    }

    public void Exit()
    {
        switch (kind)
        {
            case Kind.Monitor: Monitor.Exit(monitor); break;
            case Kind.Modern: modernLock.Exit(); break;
            case Kind.Slim: slim.Release(); break;
            case Kind.Mutex: ((Mutex)handle).ReleaseMutex(); break;
            default: ((Semaphore)handle).Release(); break;
        }
    }
    [MethodImpl(MethodImplOptions.NoInlining)] public void Wait() => Monitor.Wait(monitor, 1);
    public void Pulse() => Monitor.PulseAll(monitor);
}

/// <summary>Takes and leaves locks at random, and writes down what it waited for and held.</summary>
sealed class Actor(Gate[] gates, Random random, double mistakes, bool guarded, bool together)
{
    static int threads;
    [ThreadStatic] static int me; // unlike thread IDs, never reused
    readonly List<int> held = []; // one entry for each time it was taken
    public readonly List<Ask> Asked = [];
    public long Steps;
    public bool Trace;

    public void Run()
    {
        if (me == 0) me = Interlocked.Increment(ref threads);
        int rounds = together ? 30 : random.Next(1, 4);
        for (int i = 0; i < rounds; i++)
        {
            if (guarded) Take(0);
            try { Actions(random.Next(3, 15)); }
            catch (InvalidOperationException) { }
            while (held.Count > 0) Leave(held.Count - 1);
        }
    }

    void Actions(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Volatile.Write(ref Steps, Steps + 1);
            int what = random.Next(100);
            if (what < 50 && held.Count < 6) Take(Pick());
            else if (what < 60 && held.Count < 6) TryTake(random.Next(gates.Length));
            else if (what < 80 && held.Count > 0) Leave(random.Next(3) == 0 ? random.Next(held.Count) : held.Count - 1);
            else if (what < 86 && held.Count > 0) WaitFor(held[random.Next(held.Count)]);
            else if (what < 88) Collect();
            else if (what < 90 && Gate.Has("throw")) throw new InvalidOperationException();
            else if (together && what < 95) Thread.Sleep(random.Next(2));
        }
    }

    // Above all that it holds, unless it makes a mistake.
    int Pick()
    {
        int low = held.Count == 0 || random.NextDouble() < mistakes ? 0 : held.Max();
        return random.Next(low, gates.Length);
    }

    void Take(int id)
    {
        if (held.Contains(id) && !gates[id].Again) return;
        Asks(id);
        gates[id].Enter(random.Next(100));
        held.Add(id);
    }

    void TryTake(int id)
    {
        if (Gate.Has("try") && gates[id].Try(random.Next(100))) { held.Add(id); Say($"tried {id}"); }
    }

    void Leave(int at)
    {
        int id = held[at];
        held.RemoveAt(at);
        Say($"leaves {id}");
        gates[id].Exit();
    }

    // Lets go of one lock and then waits to get it back, still holding the others.
    void WaitFor(int id)
    {
        if (!gates[id].CanWait || !Gate.Has("wait")) return;
        if (id < held.Max() && random.NextDouble() >= mistakes) return; // it takes id again, after the others
        gates[id].Pulse();
        Say($"waits on {id}");
        var others = held.Where(h => h != id).Distinct().ToArray();
        if (others.Length > 0) Asked.Add(new(me, id, others));
        // Then Wait ends with an exception, and has the lock again.
        if (random.Next(4) == 0 && Gate.Has("interrupt")) Thread.CurrentThread.Interrupt();
        try { gates[id].Wait(); } catch (ThreadInterruptedException) { }
    }

    void Asks(int id)
    {
        Say($"wants {id}");
        if (held.Count > 0 && !held.Contains(id)) Asked.Add(new(me, id, held.Distinct().ToArray()));
    }

    void Say(string what) { if (Trace) Console.WriteLine($"  {me} [{string.Join(' ', held)}] {what}"); }

    public static void Collect()
    {
        if (!Gate.Has("collect")) return;
        var kept = new List<object>();
        for (int i = 0; i < 2_000; i++) { _ = new byte[100]; if (i % 10 == 0) kept.Add(new byte[50]); }
        GC.Collect(kept.Count % 2 == 0 ? 2 : 0, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.KeepAlive(kept);
    }
}
