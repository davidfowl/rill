// Small programs with a race, or with something that looks like one and isn't.
// Usage: Cases <name>, or no argument to list them.
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Channels;

var cases = new Dictionary<string, Action>
{
    ["racy-field"] = Racy.Field,
    ["racy-static"] = Racy.Static,
    ["racy-array"] = Racy.Array,
    ["racy-struct"] = Racy.Struct,
    ["racy-list"] = Racy.List,
    ["racy-dictionary"] = Racy.Dictionary,
    ["racy-span"] = Racy.SpanCopy,
    ["racy-capture"] = Racy.Capture,
    ["racy-generic"] = Racy.Generic,
    ["racy-async"] = Racy.Async,
    ["racy-wrong-lock"] = Racy.WrongLock,
    ["racy-after-unlock"] = Racy.AfterUnlock,
    ["racy-pointer"] = Racy.Pointer,
    ["racy-publish"] = Racy.Publish,
    ["racy-stackalloc"] = Racy.StackAlloc,
    ["clean-lock"] = Clean.LockStatement,
    ["clean-lock-type"] = Clean.LockType,
    ["clean-monitor-wait"] = Clean.MonitorWait,
    ["clean-interlocked"] = Clean.InterlockedPublish,
    ["clean-volatile"] = Clean.VolatilePublish,
    ["clean-start-join"] = Clean.StartJoin,
    ["clean-tasks"] = Clean.Tasks,
    ["clean-await"] = Clean.Await,
    ["clean-parallel"] = Clean.ParallelFor,
    ["clean-channel"] = Clean.Channels,
    ["clean-concurrent"] = Clean.Concurrent,
    ["clean-semaphores"] = Clean.Semaphores,
    ["clean-events"] = Clean.Events,
    ["clean-registered-wait"] = Clean.RegisteredWait,
    ["clean-reader-writer"] = Clean.ReaderWriter,
    ["clean-lazy"] = Clean.LazyInit,
    ["clean-statics"] = Clean.StaticInit,
    ["clean-thread-static"] = Clean.ThreadStatics,
    ["clean-timer"] = Clean.Timers,
    ["clean-cancel"] = Clean.Cancel,
    ["clean-gc"] = Clean.Collections,
    ["clean-socket"] = Clean.Sockets,
    ["clean-poll"] = Clean.Poll,
    ["clean-value-task"] = Clean.ValueTaskSource,
    ["clean-shapes"] = Clean.Shapes,
    ["clean-shared-framework"] = Clean.SharedFramework,
    ["deadlock-order"] = Deadlocks.Order,
    ["deadlock-lock-type"] = Deadlocks.LockType,
    ["deadlock-three"] = Deadlocks.Three,
    ["deadlock-methods"] = Deadlocks.Methods,
    ["deadlock-after-gc"] = Deadlocks.AfterCollections,
    ["deadlock-inside-gc"] = Deadlocks.HeldInCollections,
    ["deadlock-exception"] = Deadlocks.AfterException,
    ["deadlock-try-taken"] = Deadlocks.TryTaken,
    ["deadlock-try-forever"] = Deadlocks.TryForever,
    ["deadlock-exception-in-method"] = Deadlocks.SynchronizedThrows,
    ["racy-interlocked"] = Racy.PlainWriteAndInterlocked,
    ["racy-reader-lock"] = Racy.WriteUnderReaderLock,
    ["racy-wait-any"] = Racy.WaitAnyOther,
    ["clean-many-joins"] = Clean.ManyJoins,
    ["clean-generated-lock"] = Clean.GeneratedLock,
    ["clean-hashtable"] = Clean.OneWriterHashtable,
    ["racy-hashtable"] = Racy.TwoWriterHashtable,
    ["clean-abandoned"] = Clean.Abandoned,
    ["clean-channel-pending"] = Clean.ChannelPending,
    ["clean-upgradeable"] = Clean.Upgradeable,
    ["clean-synchronized"] = Clean.Synchronized,
    ["clean-try-enter"] = Clean.TryEnter,
    ["deadlock-writer-locks"] = Deadlocks.WriterLocks,
    ["stuck-writer-locks"] = Deadlocks.StuckWriterLocks,
    ["clean-order-reader-locks"] = CleanOrder.ReaderLocks,
    ["deadlock-wait"] = Deadlocks.Wait,
    ["deadlock-interrupted"] = Deadlocks.Interrupted,
    ["deadlock-interrupted-wait"] = Deadlocks.InterruptedWait,
    ["deadlock-names"] = Names.Run,
    ["deadlock-after-waits"] = Limits.Waits,
    ["deadlock-after-dictionaries"] = Limits.Dictionaries,
    ["deadlock-limit-held"] = Limits.Held,
    ["deadlock-limit-orders"] = Limits.Orders,
    ["racy-limit-stacks"] = Limits.Stacks,
    ["stuck-try-forever"] = Deadlocks.StuckTryForever,
    ["stuck-task-wait"] = Deadlocks.StuckTaskWait,
    ["stuck-task-result"] = Deadlocks.StuckTaskResult,
    ["stuck-task-chain"] = Deadlocks.StuckTaskChain,
    ["stuck-task-all"] = Deadlocks.StuckTaskAll,
    ["stuck-task-when-all"] = Deadlocks.StuckTaskWhenAll,
    ["stuck-task-continue"] = Deadlocks.StuckTaskContinue,
    ["stuck-task-self"] = Deadlocks.StuckTaskSelf,
    ["stuck-task-moved"] = Deadlocks.StuckTaskMoved,
    ["stuck-join"] = Deadlocks.StuckJoin,
    ["clean-synchronized-loop"] = Clean.SynchronizedLoop,
    ["clean-object-pool"] = Clean.ObjectPool,
    ["racy-reference"] = Racy.Reference,
    ["racy-filter"] = Racy.Filter,
    ["clean-fill"] = Clean.Fill,
    ["racy-fill"] = Racy.Fill,
    ["racy-copy-block"] = Racy.CopyBlock,
    ["clean-task-gives-up"] = Clean.TaskGivesUp,
    ["clean-task-nested"] = Clean.TaskNested,
    ["stuck-wait"] = Deadlocks.StuckWait,
    ["stuck-two"] = Deadlocks.StuckTwo,
    ["stuck-three"] = Deadlocks.StuckThree,
    ["deadlock-semaphore"] = Semaphores.Order,
    ["deadlock-semaphore-late"] = Semaphores.OrderKnownLate,
    ["deadlock-semaphore-try"] = Semaphores.OrderAfterTry,
    ["deadlock-mutex"] = Semaphores.MutexOrder,
    ["stuck-semaphore"] = Semaphores.Stuck,
    ["stuck-semaphore-handle"] = Semaphores.StuckHandle,
    ["stuck-semaphore-again"] = Semaphores.StuckAgain,
    ["stuck-semaphore-task"] = Semaphores.StuckTask,
    ["stuck-async-again"] = Semaphores.StuckAsyncAgain,
    ["stuck-async-order"] = Semaphores.StuckAsyncOrder,
    ["stuck-async-blocked"] = Semaphores.StuckAsyncBlocked,
    ["stuck-async-and-lock"] = Semaphores.StuckAsyncAndLock,
    ["stuck-async-lock"] = Semaphores.StuckAsyncLock,
    ["stuck-async-queued"] = Semaphores.StuckAsyncQueued,
    ["clean-async-use"] = Semaphores.AsyncUse,
    ["clean-async-handed-over"] = Semaphores.AsyncHandedOver,
    ["clean-async-gives-up"] = Semaphores.AsyncGivesUp,
    ["stuck-mutex"] = Semaphores.StuckMutex,
    ["clean-semaphore-turns"] = Semaphores.Turns,
    ["clean-semaphore-handed-over"] = Semaphores.HandedOver,
    ["clean-semaphore-async"] = Semaphores.Async,
    ["clean-semaphore-gives-up"] = Semaphores.GivesUp,
    ["clean-semaphore-two"] = Semaphores.Two,
    ["clean-mutex"] = Semaphores.MutexAgain,
    ["clean-order-same"] = CleanOrder.Same,
    ["clean-order-gate"] = CleanOrder.Gate,
    ["clean-order-event"] = CleanOrder.Event,
    ["clean-order-contention"] = CleanOrder.Contention,
    ["clean-order-one-thread"] = CleanOrder.OneThread,
    ["clean-order-try"] = CleanOrder.Try,
    ["clean-order-again"] = CleanOrder.Again,
    ["clean-order-wait"] = CleanOrder.Wait,
    ["clean-order-gc"] = CleanOrder.Collections,
    ["clean-exit-while-busy"] = Extremes.ExitWhileBusy,
    ["clean-many-orders"] = Extremes.ManyOrders,
    ["clean-many-threads"] = Extremes.ManyThreads,
    ["racy-unloaded"] = Extremes.RacesInUnloaded,
    ["deadlock-unloaded"] = Extremes.OrderInUnloaded,
};

if (args.Length == 0)
{
    foreach (string name in cases.Keys) Console.WriteLine(name);
    return 0;
}
cases[args[0]]();
Console.WriteLine("done");
return 0;

static class Run
{
    // Both threads are inside their body at the same time.
    public static void Together(params Action[] bodies)
    {
        using var barrier = new Barrier(bodies.Length);
        var threads = bodies.Select(b => new Thread(() => { barrier.SignalAndWait(); b(); })).ToArray();
        foreach (var t in threads) t.Start();
        foreach (var t in threads) t.Join();
    }

    public static void Times(int n, Action body)
    {
        for (int i = 0; i < n; i++) body();
    }
}

class Box { public int Value; public string? Text; public Box? Next; }
struct Pair { public int A; public string? C; }
class Holder<T> { public T? Item; public Pair Pair; public T?[] Items = new T?[8]; }

// Every program here ends, except the stuck ones. It only could have hung.
static class Deadlocks
{
    internal static void InTurn(params Action[] bodies)
    {
        foreach (var body in bodies)
        {
            var thread = new Thread(() => body());
            thread.Start();
            thread.Join();
        }
    }

    internal static void Collect()
    {
        // Leaves gaps, so that what is kept moves.
        var kept = new List<object>();
        for (int i = 0; i < 20_000; i++) { _ = new byte[100]; if (i % 10 == 0) kept.Add(new byte[50]); }
        GC.Collect(0);
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.KeepAlive(kept);
    }

    public static void Order()
    {
        object a = new(), b = new();
        InTurn(() => { lock (a) lock (b) { } }, () => { lock (b) lock (a) { } });
    }

    public static void LockType()
    {
        object a = new();
        Lock b = new();
        InTurn(() => { lock (a) lock (b) { } }, () => { b.Enter(); Monitor.Enter(a); Monitor.Exit(a); b.Exit(); });
    }

    public static void Three()
    {
        object a = new(), b = new(), c = new();
        InTurn(() => { lock (a) lock (b) { } }, () => { lock (b) lock (c) { } }, () => { lock (c) lock (a) { } });
    }

    class Account
    {
        int money = 100;
        [MethodImpl(MethodImplOptions.Synchronized)] void Add(int n) => money += n;
        [MethodImpl(MethodImplOptions.Synchronized)] public void Send(Account to, int n) { money -= n; to.Add(n); }
    }

    public static void Methods()
    {
        Account a = new(), b = new();
        InTurn(() => a.Send(b, 1), () => b.Send(a, 1));
    }

    public static void AfterCollections()
    {
        _ = new byte[1000];
        object a = new(), b = new();
        InTurn(() => { lock (a) lock (b) { } }, Collect, () => { lock (b) lock (a) { } });
    }

    public static void HeldInCollections()
    {
        _ = new byte[1000];
        object a = new(), b = new();
        InTurn(() => { lock (a) { Collect(); lock (b) { } } }, () => { lock (b) { Collect(); lock (a) { } } });
    }

    public static void AfterException()
    {
        object a = new(), b = new();
        InTurn(() =>
        {
            try { Monitor.Enter(null!); } catch (ArgumentNullException) { }
            try { lock (b) throw new Exception(); } catch (Exception) { }
            lock (a) lock (b) { }
        }, () => { lock (b) lock (a) { } });
    }

    static void Write(ReaderWriterLockSlim gate, Action body)
    {
        gate.EnterWriteLock();
        body();
        gate.ExitWriteLock();
    }

    public static void WriterLocks()
    {
        using ReaderWriterLockSlim a = new(), b = new();
        InTurn(() =>
        {
            a.EnterUpgradeableReadLock();
            a.EnterWriteLock();
            a.ExitWriteLock();
            Write(b, () => { });
            a.ExitUpgradeableReadLock();
        }, () => Write(b, () => Write(a, () => { })));
    }

    public static void StuckWriterLocks()
    {
        ReaderWriterLockSlim a = new(), b = new();
        using var both = new Barrier(2);
        Run.Together(() => Write(a, () => { both.SignalAndWait(); Write(b, () => { }); }),
            () => Write(b, () => { both.SignalAndWait(); Write(a, () => { }); }));
    }

    class Thrower
    {
        public Thrower? Next;
        [MethodImpl(MethodImplOptions.Synchronized)] public int Throw(bool really) => really ? throw new InvalidOperationException() : 1;
        [MethodImpl(MethodImplOptions.Synchronized)] public int Both() { lock (Next!) return 2; }
    }

    // It lets go of the lock when it throws. So the only bad order is that of the two at the end.
    public static void SynchronizedThrows()
    {
        Thrower a = new(), b = new();
        a.Next = b;
        b.Next = a;
        InTurn(() =>
        {
            try { a.Throw(true); } catch (InvalidOperationException) { }
            if (a.Throw(false) + a.Both() != 3) throw new Exception("wrong result");
        }, () => b.Both());
    }

    // It gave up on no lock, so it holds one like any other.
    public static void TryTaken()
    {
        object a = new(), b = new();
        InTurn(() =>
        {
            bool taken = false;
            Monitor.TryEnter(a, ref taken);
            lock (b) { }
            Monitor.Exit(a);
        }, () => { lock (b) lock (a) { } });
    }

    // TryEnter without a limit never gives up, so it is no different from Enter.
    public static void TryForever()
    {
        object a = new();
        Lock b = new();
        InTurn(
            () => { lock (a) if (b.TryEnter(Timeout.InfiniteTimeSpan)) b.Exit(); },
            () => { lock (b) if (Monitor.TryEnter(a, Timeout.Infinite)) Monitor.Exit(a); });
    }

    // Both take a and then b. But Wait lets go of a, and wants it back while holding b.
    public static void Wait()
    {
        object a = new(), b = new();
        InTurn(() => { lock (a) lock (b) Monitor.Wait(a, 1); }, () => { lock (a) lock (b) { } });
    }

    // They can deadlock, and nearly do. But the first gives up, and only then holds b for long.
    public static void Interrupted()
    {
        object a = new(), b = new();
        using var taken = new ManualResetEventSlim();
        var first = new Thread(() =>
        {
            taken.Wait();
            lock (b)
            {
                try { lock (a) { } } catch (ThreadInterruptedException) { }
                Thread.Sleep(2500);
            }
        });
        first.Start();
        lock (a)
        {
            taken.Set();
            Thread.Sleep(300); // it waits for a by now
            first.Interrupt();
            lock (b) { }
        }
        first.Join();
    }

    // Wait has the lock again when it throws.
    public static void InterruptedWait()
    {
        object a = new(), b = new();
        InTurn(() =>
        {
            lock (a)
            {
                Thread.CurrentThread.Interrupt();
                try { Monitor.Wait(a); } catch (ThreadInterruptedException) { }
                lock (b) { }
            }
        }, () => { lock (b) lock (a) { } });
    }

    public static void StuckTryForever()
    {
        object a = new();
        Lock b = new();
        using var both = new Barrier(2);
        Run.Together(
            () => { lock (a) { both.SignalAndWait(); b.TryEnter(-1); } },
            () => { lock (b) { both.SignalAndWait(); Monitor.TryEnter(a, -1); } });
    }

    // The second has a, which the first needs to return from Wait, and wants b, which it kept.
    public static void StuckWait()
    {
        object a = new(), b = new();
        using var ready = new ManualResetEventSlim();
        Run.Together(
            () => { lock (a) lock (b) { ready.Set(); Monitor.Wait(a); } },
            () => { ready.Wait(); lock (a) { Monitor.Pulse(a); lock (b) { } } });
    }

    // Each holds a lock while it waits for a task that needs it.
    public static void StuckTaskWait()
    {
        object a = new();
        lock (a) Task.Run(() => { lock (a) { } }).Wait();
    }

    public static void StuckTaskResult()
    {
        object a = new();
        async Task<int> Get()
        {
            await Task.Delay(1);
            lock (a) return 1;
        }
        lock (a) _ = Get().Result;
    }

    // The task that needs it is far from the one that is waited for.
    public static void StuckTaskChain()
    {
        object a = new();
        async Task<int> Inner() { await Task.Yield(); lock (a) return 1; }
        async ValueTask<int> Middle() { await Task.Yield(); return await Inner().ConfigureAwait(false); }
        async Task<int> Outer() => await Middle() + 1;
        lock (a) Task.Run(Outer).GetAwaiter().GetResult();
    }

    public static void StuckTaskAll()
    {
        object a = new();
        lock (a) Task.WaitAll(Task.Delay(1), Task.Run(() => { lock (a) { } }), Task.Delay(1));
    }

    public static void StuckTaskWhenAll()
    {
        object a = new();
        async Task<int> Get(int i) { await Task.Delay(1); if (i == 1) lock (a) { } return i; }
        lock (a) Task.WhenAll(Get(0), Get(1), Get(2)).Wait();
    }

    public static void StuckTaskContinue()
    {
        object a = new();
        lock (a) Task.Run(() => { lock (a) { } }).ContinueWith(_ => { }).Wait();
    }

    // No lock at all.
    public static void StuckTaskSelf()
    {
        Task task = null!;
        using var ready = new ManualResetEventSlim();
        task = Task.Run(async () => { ready.Wait(); await Task.Yield(); task.Wait(); });
        ready.Set();
        task.Wait();
    }

    public static void StuckTaskMoved()
    {
        object a = new();
        using var waits = new ManualResetEventSlim();
        async Task Get() { await Task.Yield(); waits.Wait(); Collect(); lock (a) { } }
        _ = new byte[1000];
        var thread = new Thread(() => { lock (a) Task.Run(Get).Wait(); });
        thread.Start();
        Thread.Sleep(100);
        Collect();
        waits.Set();
        thread.Join();
    }

    public static void StuckJoin()
    {
        object a = new();
        var thread = new Thread(() => { lock (a) { } });
        lock (a) { thread.Start(); thread.Join(); }
    }

    public static void StuckTwo()
    {
        object a = new(), b = new();
        using var both = new Barrier(2);
        Run.Together(() => { lock (a) { both.SignalAndWait(); lock (b) { } } }, () => { lock (b) { both.SignalAndWait(); lock (a) { } } });
    }

    public static void StuckThree()
    {
        object a = new(), c = new();
        Lock b = new();
        using var all = new Barrier(3);
        Run.Together(
            () => { lock (a) { all.SignalAndWait(); lock (b) { } } },
            () => { lock (b) { all.SignalAndWait(); lock (c) { } } },
            () => { lock (c) { all.SignalAndWait(); lock (a) { } } });
    }
}

/// <summary>Each place where a lock can come from. run.sh checks what the report calls it.</summary>
class Names
{
    readonly object gate = new();
    static readonly Lock Modern = new();
    readonly object[] stripes = [new(), new()];
    object Root { [MethodImpl(MethodImplOptions.NoInlining)] get; } = new();

    static void Both(Action one, Action other) => Deadlocks.InTurn(one, other);

    public static void Run()
    {
        var n = new Names();
        Both(n.FieldThenStatic, n.StaticThenField);
        Both(n.ElementThenProperty, n.PropertyThenElement);
        Both(() => n.ThisThenParameter(n.stripes), () => ParameterThenOther(n.stripes, n));
        Both(TypeThenLocal, LocalThenType);
        Both(() => n.Either(true), () => n.Either(false));
        n.InAsync().Wait();
    }

    void FieldThenStatic() { lock (gate) lock (Modern) { } }
    void StaticThenField() { lock (Modern) lock (gate) { } }
    void ElementThenProperty() { lock (stripes[1]) lock (Root) { } }
    void PropertyThenElement() { lock (Root) lock (stripes[1]) { } }
    void ThisThenParameter(object[] wanted) { lock (this) lock (wanted) { } }
    static void ParameterThenOther(object[] first, Names second) { lock (first) lock (second) { } }
    static object Make() => shared ??= new List<int>();
    static object? shared;

    static void TypeThenLocal()
    {
        object mine = Make();
        for (int i = 0; i < 1; i++) lock (typeof(Names)) lock (mine) { }
    }
    static void LocalThenType()
    {
        object mine = Make();
        for (int i = 0; i < 1; i++) lock (mine) lock (typeof(Names)) { }
    }

    // It can't be told which one it is, so it must not be called by either name.
    void Either(bool first)
    {
        lock (first ? gate : stripes[0]) lock (first ? stripes[0] : gate) { }
    }

    async Task InAsync()
    {
        object kept = new(), other = new();
        await Task.Yield();
        Both(() => { lock (kept) lock (other) { } }, () => { lock (other) lock (kept) { } });
        lock (kept) { }
    }
}

/// <summary>More than there is room for. The detector has to say so.</summary>
static class Limits
{
    static readonly long[] Cells = new long[1 << 20]; // one each, or most accesses need no stack

    // Reports a pair before the limit too, so that the run ends like the other cases.
    public static void Held()
    {
        var locks = Enumerable.Range(0, 40).Select(_ => new object()).ToArray();
        Deadlocks.Order();
        foreach (var l in locks) Monitor.Enter(l);
        foreach (var l in locks) Monitor.Exit(l);
    }

    // One of these takes all of its locks, up to 1,024, each time it grows. That must not use up
    // the room for the program's own.
    public static void Dictionaries()
    {
        var all = new List<System.Collections.Concurrent.ConcurrentDictionary<int, int>>();
        for (int d = 0; d < 12; d++)
        {
            all.Add(new());
            Parallel.For(0, 20_000, i => all[^1][i] = i);
        }
        Deadlocks.Order();
        GC.KeepAlive(all);
    }

    // Waiting for a task takes a lock inside the framework and lets go of it.
    public static void Waits()
    {
        for (int i = 0; i < 60; i++) Task.Run(() => Thread.Sleep(5)).Wait();
        object outer = new(), a = new(), b = new();
        lock (outer) lock (a) lock (b) { }
        Deadlocks.InTurn(() => { lock (b) lock (a) { } });
    }

    public static void Orders()
    {
        var locks = Enumerable.Range(0, 760).Select(_ => new object()).ToArray();
        Deadlocks.Order();
        for (int i = 0; i < locks.Length; i++)
            for (int j = i + 1; j < locks.Length; j++)
                lock (locks[i]) lock (locks[j]) { }
    }

    public static void Stacks()
    {
        Racy.Field();
        for (int i = 0; i < 1 << 20; i++) Descend(i, 10, i);
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    static void Descend(int path, int depth, int cell)
    {
        if (depth == 0) { Cells[cell]++; return; }
        switch (path & 3)
        {
            case 0: Descend(path >> 2, depth - 1, cell); break;
            case 1: Descend(path >> 2, depth - 1, cell); break;
            case 2: Descend(path >> 2, depth - 1, cell); break;
            default: Descend(path >> 2, depth - 1, cell); break;
        }
    }
}

static class CleanOrder
{
    // Read locks don't exclude each other, and a try gives up.
    public static void ReaderLocks()
    {
        using ReaderWriterLockSlim a = new(), b = new();
        void Read(ReaderWriterLockSlim first, ReaderWriterLockSlim second) => Run.Times(100, () =>
        {
            first.EnterReadLock();
            second.EnterReadLock();
            second.ExitReadLock();
            first.ExitReadLock();
        });
        Run.Together(() => Read(a, b), () => Read(b, a));
        void Try(ReaderWriterLockSlim first, ReaderWriterLockSlim second) => Run.Times(100, () =>
        {
            first.EnterWriteLock();
            if (second.TryEnterWriteLock(1)) second.ExitWriteLock();
            first.ExitWriteLock();
        });
        Run.Together(() => Try(a, b), () => Try(b, a));
    }

    public static void Same()
    {
        object a = new(), b = new();
        void Both() => Run.Times(1000, () => { lock (a) lock (b) { } });
        Run.Together(Both, Both, Both);
    }

    // Everyone waits all the time, for changing threads. A look at one after the other
    // could take that for a circle.
    public static void Contention()
    {
        object gate = new(), a = new(), b = new(), c = new();
        void Two(object first, object second) => Run.Times(20_000, () =>
        {
            lock (gate) lock (first) lock (second) { }
            lock (first) { }
            lock (second) { }
        });
        Run.Together(() => Two(a, b), () => Two(b, c), () => Two(c, a), () => Two(b, a), () => Two(c, b), () => Two(a, c));
    }

    // Neither thread keeps the lock inside the event while it takes the other one.
    public static void Event()
    {
        object a = new();
        using var set = new ManualResetEventSlim();
        Run.Together(
            () => { set.Wait(); lock (a) { } },
            () => { lock (a) set.Wait(); },
            () => { Thread.Sleep(300); set.Set(); });
    }

    // The two orders can't happen at the same time.
    public static void Gate()
    {
        object gate = new(), a = new(), b = new();
        Run.Together(
            () => Run.Times(1000, () => { lock (gate) lock (a) lock (b) { } }),
            () => Run.Times(1000, () => { lock (gate) lock (b) lock (a) { } }));
    }

    public static void OneThread()
    {
        object a = new(), b = new();
        lock (a) lock (b) { }
        lock (b) lock (a) { }
    }

    // The second thread gives up instead of waiting.
    public static void Try()
    {
        object a = new();
        Lock b = new();
        Run.Together(
            () => Run.Times(1000, () => { lock (a) lock (b) { } }),
            () => Run.Times(1000, () => { lock (b) if (Monitor.TryEnter(a, 1)) Monitor.Exit(a); }));
    }

    public static void Again()
    {
        object a = new(), b = new();
        void Both() => Run.Times(1000, () => { lock (a) lock (b) lock (a) lock (b) { } });
        Run.Together(Both, Both);
    }

    // The waiter lets go of a, and takes nothing else while it has b.
    public static void Wait()
    {
        object a = new(), b = new();
        bool ready = false;
        Run.Together(
            () => { lock (a) while (!ready) Monitor.Wait(a); },
            () => { lock (a) { lock (b) { } ready = true; Monitor.PulseAll(a); } },
            () => Run.Times(100, () => { lock (a) lock (b) { } }));
    }

    public static void Collections()
    {
        var locks = Enumerable.Range(0, 200).Select(_ => new object()).ToArray();
        void All()
        {
            for (int round = 0; round < 5; round++)
            {
                for (int i = 0; i + 1 < locks.Length; i++) lock (locks[i]) lock (locks[i + 1]) { }
                Deadlocks.Collect();
            }
        }
        Run.Together(All, All);
    }
}

static class Racy
{
    // One of the two updates can get lost.
    static int s_mixed;
    public static void PlainWriteAndInterlocked() =>
        Run.Together(() => Interlocked.Increment(ref s_mixed), () => s_mixed++);

    public static void TwoWriterHashtable()
    {
        var table = new System.Collections.Hashtable(1000);
        Run.Together(() => table[1] = "x", () => table[2] = "x");
    }

    // Only the reference is a race. That the box is whole is guaranteed.
    // The stack has what Windows puts there when a program uses a null reference. The
    // stackalloc moves it, since how much that is depends on where the stack ends.
    public static void Filter()
    {
        var box = new Box();
        Run.Together(() => Faults(box), () => Faults(box));
        static void Faults(Box box) { for (int i = 1; i < 300; i++) Fault(box, i); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static unsafe void Fault(Box box, int size)
        {
            byte* p = stackalloc byte[size];
            Box? none = null;
            try { none!.Value = 1; }
            catch (NullReferenceException) when (++box.Value > p[size - 1]) { box.Value++; }
        }
    }

    public static void Reference()
    {
        Box? shared = null;
        Run.Together(() => shared = new Box { Value = 5, Next = new Box { Value = 6 } }, () =>
        {
            Box? seen;
            while ((seen = shared) is null) Thread.Sleep(1);
            if (seen.Value + seen.Next!.Value != 11) throw new Exception();
        });
    }

    public static void Fill()
    {
        var bytes = new byte[1000];
        int size = bytes.Length;
        Run.Together(() => System.Runtime.CompilerServices.Unsafe.InitBlock(ref bytes[0], 1, (uint)size), () => bytes[500] = 1);
    }

    public static void CopyBlock()
    {
        byte[] from = new byte[1000], to = new byte[1000];
        int size = from.Length;
        Run.Together(() => System.Runtime.CompilerServices.Unsafe.CopyBlock(ref to[0], ref from[0], (uint)size), () => from[500] = 1);
    }

    // Any number of threads can have it at once.
    public static void WriteUnderReaderLock()
    {
        using var gate = new ReaderWriterLockSlim();
        var box = new Box();
        void Write() { gate.EnterReadLock(); box.Value++; gate.ExitReadLock(); }
        Run.Together(Write, Write);
    }

    // The wait was over because of the other event.
    public static void WaitAnyOther()
    {
        using var first = new ManualResetEvent(true);
        using var second = new ManualResetEvent(false);
        var box = new Box();
        var writer = new Thread(() => { box.Value++; second.Set(); });
        writer.Start();
        Thread.Sleep(200);
        WaitHandle.WaitAny(new WaitHandle[] { first, second });
        box.Value++;
        writer.Join();
    }

    static int s_count;
    static Box? s_shared;

    public static void Field()
    {
        var box = new Box();
        Run.Together(() => box.Value++, () => box.Value++);
    }

    // The stack is hardest to read past a method whose frame has no fixed size.
    public static void StackAlloc()
    {
        var box = new Box();
        Run.Together(() => OuterFrame(box, 1000), () => OuterFrame(box, 3000));
    }
    [MethodImpl(MethodImplOptions.NoInlining)] static int OuterFrame(Box box, int size) => MiddleFrame(box, size) + size;
    [MethodImpl(MethodImplOptions.NoInlining)] static int MiddleFrame(Box box, int size)
    {
        Span<int> room = stackalloc int[size];
        room[size / 2] = size;
        InnerFrame(box, room);
        return room[size / 2];
    }
    [MethodImpl(MethodImplOptions.NoInlining)] static void InnerFrame(Box box, Span<int> room)
    {
        room.Fill(3);
        box.Value++;
    }

    public static void Static() => Run.Together(() => s_count++, () => Console.Write(s_count > 5 ? "!" : ""));

    public static void Array()
    {
        var data = new int[16];
        Run.Together(() => data[3] = 1, () => data[3] = 2, () => data[4] = 3);
    }

    public static void Struct()
    {
        var holder = new Holder<int>();
        Run.Together(() => holder.Pair = new Pair { A = 1, C = "x" }, () => holder.Pair.C = "y");
    }

    public static void List()
    {
        var list = new List<int>(100);
        Run.Together(() => Run.Times(10, () => list.Add(1)), () => Run.Times(10, () => list.Add(2)));
    }

    public static void Dictionary()
    {
        var map = new Dictionary<string, int>();
        Run.Together(() => map["a"] = 1, () => map.TryGetValue("a", out _));
    }

    public static void SpanCopy()
    {
        var buffer = new byte[256];
        var other = new byte[256];
        Run.Together(() => other.AsSpan().CopyTo(buffer), () => buffer[100]++);
    }

    public static void Capture()
    {
        int captured = 0;
        Run.Together(() => captured = 1, () => captured = 2);
        Console.Write(captured > 5 ? "!" : "");
    }

    static void Set<T>(Holder<T> holder, T value) { holder.Item = value; holder.Items[2] = value; }
    public static void Generic()
    {
        var a = new Holder<string>();
        Run.Together(() => Set(a, "1"), () => Set(a, "2"));
    }

    static async Task Add(Box box, Task gate)
    {
        await gate;
        Thread.Sleep(5); // Long enough for the pool to run some of these on another thread.
        box.Value++;
    }
    public static void Async()
    {
        var box = new Box();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, 8).Select(_ => Add(box, gate.Task)).ToArray();
        gate.SetResult();
        Task.WaitAll(tasks);
    }

    public static void WrongLock()
    {
        var box = new Box();
        object a = new(), b = new();
        Run.Together(() => { lock (a) box.Value++; }, () => { lock (b) box.Value++; });
    }

    public static void AfterUnlock()
    {
        // The other thread's write comes last on nearly every run, so a test
        // would pass. There is still nothing that orders the two. If the first thread were
        // later than that, the lock would, and there would be no race in that run.
        var box = new Box();
        object gate = new();
        Run.Together(
            () => { lock (gate) box.Value = 1; box.Value = 2; },
            () => { Thread.Sleep(500); lock (gate) box.Value = 3; });
    }

    public static unsafe void Pointer()
    {
        var data = new int[4];
        Run.Together(() => { fixed (int* p = data) p[1] = 5; }, () => { ref int r = ref data[1]; r = 6; });
    }

    public static void Publish() => Run.Together(
        () => s_shared = new Box { Value = 1, Text = "hello" },
        () => { SpinWait.SpinUntil(() => s_shared != null, 1000); });
}

static class Clean
{
    [DllImport("libc")] static extern int epoll_create1(int flags);
    [DllImport("libc")] static extern int eventfd(uint value, int flags);
    [DllImport("libc")] static extern unsafe int epoll_ctl(int poll, int operation, int file, byte* change);
    [DllImport("libc")] static extern unsafe int epoll_wait(int poll, byte* events, int count, int timeout);

    // Only the kernel orders the two threads: one starts to watch a file, and the other,
    // which was already waiting, hears of it.
    internal static unsafe void Poll()
    {
        if (!OperatingSystem.IsLinux()) return;
        int poll = epoll_create1(0), ready = eventfd(1, 0);
        var box = new Box();
        var waiter = new Thread(() =>
        {
            byte* events = stackalloc byte[16];
            if (epoll_wait(poll, events, 1, 10_000) != 1) throw new Exception("no event");
            box.Value++;
        });
        waiter.Start();
        Thread.Sleep(20);
        box.Value++;
        byte* change = stackalloc byte[16];
        new Span<byte>(change, 16).Clear();
        change[0] = 1; // EPOLLIN
        if (epoll_ctl(poll, 1, ready, change) != 0) throw new Exception("epoll_ctl");
        waiter.Join();
        if (box.Value != 2) throw new Exception("lost");
    }

    // Puts objects back with an ordinary write, as many pools do. .NET says that whoever
    // finds the object there sees what was written to it before.
    public static void ObjectPool()
    {
        Box? slot = null;
        void Pass()
        {
            for (int i = 0; i < 100; i++)
            {
                Box? box;
                while ((box = Interlocked.Exchange(ref slot, null)) is null) Thread.Sleep(0);
                box.Value++;
                box.Next = new Box { Value = box.Value };
                slot = box;
                Thread.Sleep(0);
            }
        }
        slot = new Box();
        Run.Together(Pass, Pass);
        Check(slot.Value == 200);
    }

    // The loop starts at the first instruction, and takes the lock only once all the same.
    class Loop
    {
        public int Value;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.Synchronized)]
        public void Run() { do Value++; while (Value % 10 != 0); }
    }

    public static void SynchronizedLoop()
    {
        var loop = new Loop();
        object other = new();
        Deadlocks.InTurn(() => { loop.Run(); lock (other) { } }, () => { lock (other) loop.Run(); });
        Check(loop.Value == 20);
    }

    // initblk and cpblk, which the runtime does in methods of its own if they're large.
    public static unsafe void Fill()
    {
        for (int size = 0; size < 5000; size += 1 + size / 3)
        {
            var bytes = new byte[size + 1];
            var copy = new byte[size + 1];
            fixed (byte* p = bytes, q = copy)
            {
                System.Runtime.CompilerServices.Unsafe.InitBlock(p, 7, (uint)size);
                System.Runtime.CompilerServices.Unsafe.CopyBlock(q, p, (uint)size);
            }
            System.Runtime.CompilerServices.Unsafe.InitBlockUnaligned(ref bytes[0], 9, (uint)size);
            bytes.AsSpan(0, size).Fill(8);
            Check(copy.AsSpan(0, size).IndexOfAnyExcept((byte)7) < 0 && bytes.AsSpan(0, size).IndexOfAnyExcept((byte)8) < 0 && copy[size] == 0 && bytes[size] == 0);
        }
    }

    // Each looks stuck for a while, but isn't.
    public static void TaskGivesUp()
    {
        object a = new();
        Task Ask() => Task.Run(() => { lock (a) { } });
        lock (a)
        {
            Check(!Ask().Wait(1000));
            using var cancel = new CancellationTokenSource(1000);
            try { Ask().Wait(cancel.Token); Check(false); } catch (OperationCanceledException) { }
            Check(Task.WhenAny(Ask(), Task.Delay(1000)).Wait(Timeout.Infinite));
            Check(Task.WaitAny(Ask(), Task.Delay(1000)) == 1);
            using var other = new CancellationTokenSource(1000);
            try { Ask().ContinueWith(_ => { }, other.Token).Wait(); Check(false); } catch (AggregateException) { }
            var thread = new Thread(() => { lock (a) { } });
            thread.Start();
            Check(!thread.Join(1000));
        }
        lock (a) { }
    }

    // Waits inside waits, some of which run the task themselves, and a lock that is let go of in time.
    public static void TaskNested()
    {
        object a = new();
        int total = 0;
        async Task<int> Count(int depth)
        {
            if (depth == 0) { await Task.Yield(); lock (a) total++; return 1; }
            var both = await Task.WhenAll(Count(depth - 1), Task.Run(() => Count(depth - 1)));
            lock (a) total++;
            return both[0] + both[1];
        }
        for (int i = 0; i < 20; i++)
        {
            Check(Task.Run(() => Count(5).Result).Result == 32);
            var slow = Task.Run(() => { Thread.Sleep(5); lock (a) total++; });
            var after = slow.ContinueWith(_ => { lock (a) total++; });
            try { Task.WaitAll(after, Task.Run(() => throw new InvalidOperationException())); } catch (AggregateException) { }
            lock (a) Task.Run(() => { }).Wait();
        }
        // The task is over, though the thread that ran it goes on to something that waits.
        lock (a)
        {
            var source = new TaskCompletionSource();
            var first = Task.Run(async () => { await source.Task; });
            var then = first.ContinueWith(_ => { lock (a) total++; }, TaskContinuationOptions.ExecuteSynchronously);
            source.SetResult();
            first.Wait();
            Thread.Sleep(1000);
        }
        lock (a) Check(total > 0);
    }

    // What dependency injection does: code made at run time takes the lock, where no
    // rewriting reaches. Each object has a lock of its own, more than one thread can hold.
    public static void GeneratedLock()
    {
        var method = new System.Reflection.Emit.DynamicMethod("Locked", null, [typeof(object), typeof(Action)], typeof(Clean).Module, true);
        var il = method.GetILGenerator();
        var taken = il.DeclareLocal(typeof(bool));
        il.BeginExceptionBlock();
        il.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
        il.Emit(System.Reflection.Emit.OpCodes.Ldloca, taken);
        il.Emit(System.Reflection.Emit.OpCodes.Call, typeof(Monitor).GetMethod("Enter", [typeof(object), typeof(bool).MakeByRefType()])!);
        il.Emit(System.Reflection.Emit.OpCodes.Ldarg_1);
        il.Emit(System.Reflection.Emit.OpCodes.Callvirt, typeof(Action).GetMethod("Invoke")!);
        il.BeginFinallyBlock();
        il.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
        il.Emit(System.Reflection.Emit.OpCodes.Call, typeof(Monitor).GetMethod("Exit")!);
        il.EndExceptionBlock();
        il.Emit(System.Reflection.Emit.OpCodes.Ret);
        var locked = method.CreateDelegate<Action<object, Action>>();
        var gates = Enumerable.Range(0, 40).Select(_ => new object()).ToArray();
        var box = new Box();
        Action body = () => Run.Times(50, () =>
        {
            foreach (object gate in gates) locked(gate, () => { });
            locked(gates[0], () => box.Value++);
            lock (gates[0]) box.Value++;
        });
        Run.Together(body, body, body);
        Check(box.Value == 300);
    }

    // It allows readers without a lock next to one writer.
    public static void OneWriterHashtable()
    {
        var table = new System.Collections.Hashtable();
        Action body = () => { for (int i = 0; i < 300; i++) if (table[i] is null) lock (table) table[i] = "x"; };
        Run.Together(body, body, body);
        Check(table.Count == 300);
    }

    // Join can be over a moment before the thread is.
    public static void ManyJoins()
    {
        Action chain = () =>
        {
            var box = new Box();
            for (int i = 0; i < 700; i++)
            {
                var thread = new Thread(() => box.Value++);
                thread.Start();
                thread.Join();
                box.Value++;
            }
            Check(box.Value == 1400);
        };
        Run.Together(chain, chain, chain, chain, chain, chain);
    }

    // Who gets a mutex that a thread ended with comes after that thread.
    public static void Abandoned()
    {
        foreach (bool any in new[] { false, true })
        {
            using var mutex = new Mutex();
            using var never = new ManualResetEvent(false);
            using var taken = new ManualResetEventSlim();
            var box = new Box();
            var owner = new Thread(() => { mutex.WaitOne(); taken.Set(); box.Value++; });
            owner.Start();
            taken.Wait();
            try
            {
                if (any) WaitHandle.WaitAny(new WaitHandle[] { never, mutex }); else mutex.WaitOne();
                throw new Exception("the mutex wasn't abandoned");
            }
            catch (AbandonedMutexException) { }
            box.Value++;
            mutex.ReleaseMutex();
        }
    }

    // A read that waits, and is completed by the write.
    public static void ChannelPending()
    {
        foreach (var channel in new[] { System.Threading.Channels.Channel.CreateUnbounded<int>(), System.Threading.Channels.Channel.CreateBounded<int>(1),
            System.Threading.Channels.Channel.CreateUnbounded<int>(new() { SingleReader = true }) })
        {
            var box = new Box();
            using var waiting = new ManualResetEventSlim();
            var writer = new Thread(() => { waiting.Wait(); box.Value++; if (!channel.Writer.TryWrite(1)) throw new Exception("full"); });
            writer.Start();
            var read = channel.Reader.ReadAsync();
            waiting.Set();
            while (!read.IsCompleted) Thread.Yield();
            box.Value += read.Result;
            writer.Join();
            Check(box.Value == 2);
        }
    }

    public static void Upgradeable()
    {
        using var gate = new ReaderWriterLockSlim();
        var box = new Box();
        int seen = 0;
        void Upgrade() => Run.Times(500, () =>
        {
            gate.EnterUpgradeableReadLock();
            int was = box.Value;
            if (was % 3 != 1) { gate.EnterWriteLock(); box.Value = was + 1; gate.ExitWriteLock(); }
            else { gate.EnterWriteLock(); gate.ExitUpgradeableReadLock(); box.Value++; gate.ExitWriteLock(); return; }
            gate.ExitUpgradeableReadLock();
        });
        void Read() => Run.Times(500, () => { gate.EnterReadLock(); Interlocked.Add(ref seen, box.Value & 1); gate.ExitReadLock(); });
        Run.Together(Upgrade, Upgrade, Read, Read);
        Check(box.Value == 1000);
    }

    class Counter
    {
        static int all;
        int count;
        [MethodImpl(MethodImplOptions.Synchronized)] public void Add() => count++;
        [MethodImpl(MethodImplOptions.Synchronized)] public int Get(bool fail) { if (fail) throw new InvalidOperationException(); return count++; }
        [MethodImpl(MethodImplOptions.Synchronized)] public static int AddAll() => ++all;
    }

    public static void Synchronized()
    {
        var c = new Counter();
        void Use() => Run.Times(1000, () =>
        {
            c.Add();
            try { c.Get(c.Get(false) % 5 == 0); } catch (InvalidOperationException) { }
            Counter.AddAll();
        });
        Run.Together(Use, Use, Use);
    }

    // Each way to ask for a lock is a different method inside .NET, and which one depends on the version.
    public static void TryEnter()
    {
        object gate = new();
        int count = 0;
        void Use(int how) => Run.Times(1000, () =>
        {
            bool taken = false;
            switch (how)
            {
                case 0: taken = Monitor.TryEnter(gate); break;
                case 1: Monitor.TryEnter(gate, ref taken); break;
                case 2: taken = Monitor.TryEnter(gate, 1); break;
                case 3: Monitor.TryEnter(gate, TimeSpan.FromMilliseconds(1), ref taken); break;
                case 4: taken = Monitor.TryEnter(gate, TimeSpan.FromMilliseconds(1)); break;
                default: Monitor.Enter(gate); taken = true; break;
            }
            if (!taken) return;
            count++;
            Monitor.Exit(gate);
        });
        Run.Together(() => Use(0), () => Use(1), () => Use(2), () => Use(3), () => Use(4), () => Use(5));
    }

    public static void LockStatement()
    {
        var box = new Box();
        object gate = new();
        Action body = () => Run.Times(2000, () => { lock (gate) { box.Value++; } });
        // The hash code moves the lock out of the object's header half way.
        Run.Together(body, body, () => { Thread.Sleep(1); gate.GetHashCode(); body(); });
        lock (gate) Check(box.Value == 6000);
    }

    public static void LockType()
    {
        var box = new Box();
        var gate = new Lock();
        Action body = () => Run.Times(2000, () => { lock (gate) { box.Value++; } });
        Run.Together(body, body, body);
        Check(box.Value == 6000);
    }

    public static void MonitorWait()
    {
        var queue = new Queue<Box>();
        Run.Together(
            () => { for (int i = 0; i < 500; i++) lock (queue) { queue.Enqueue(new Box { Value = i }); Monitor.Pulse(queue); } },
            () =>
            {
                for (int i = 0; i < 500; i++)
                {
                    Box box;
                    lock (queue)
                    {
                        while (queue.Count == 0) Monitor.Wait(queue);
                        box = queue.Dequeue();
                    }
                    Check(box.Value == i);
                    box.Value = -1;
                }
            });
    }

    public static void InterlockedPublish()
    {
        Box? slot = null;
        Run.Together(
            () => { for (int i = 1; i <= 500; i++) { var b = new Box { Value = i }; while (Interlocked.CompareExchange(ref slot, b, null) != null) Thread.Yield(); } },
            () => { for (int i = 1; i <= 500; i++) { Box? b; while ((b = Interlocked.Exchange(ref slot, null)) == null) Thread.Yield(); Check(b.Value == i); b.Value = 0; } });
    }

    class Ready { public int Data; public volatile bool Set; public bool Set2; }
    public static void VolatilePublish()
    {
        var r = new Ready();
        Run.Together(
            () => { r.Data = 42; r.Set = true; while (!Volatile.Read(ref r.Set2)) Thread.Yield(); Check(r.Data == 43); },
            () => { while (!r.Set) Thread.Yield(); Check(r.Data == 42); r.Data = 43; Volatile.Write(ref r.Set2, true); });
    }

    public static void StartJoin()
    {
        var box = new Box();
        for (int i = 0; i < 20; i++)
        {
            box.Value++;
            var t = new Thread(() => box.Value++);
            t.Start();
            t.Join();
        }
        Check(box.Value == 40);
    }

    public static void Tasks()
    {
        var box = new Box();
        Task.Run(() => box.Value++).ContinueWith(_ => box.Value++).ContinueWith(_ => box.Value++, TaskScheduler.Default).Wait();
        Task.WhenAll(Task.Run(() => { }), Task.Run(() => box.Value++)).GetAwaiter().GetResult();
        ThreadPool.QueueUserWorkItem(_ => { lock (box) { box.Value++; Monitor.Pulse(box); } });
        lock (box) while (box.Value < 5) Monitor.Wait(box);
        Check(box.Value == 5);
    }

    public static void Await()
    {
        async Task<int> Inner(Box box, int n) { box.Value++; await Task.Yield(); box.Value++; if (n > 0) await Inner(box, n - 1); await Task.Delay(1); return box.Value++; }
        var box = new Box();
        Inner(box, 20).Wait();
        Check(box.Value == 63);
    }

    public static void ParallelFor()
    {
        var data = new long[1000];
        long total = 0;
        Parallel.For(0, 1000, i => data[i] = i);
        Parallel.For(0, 1000, () => 0L, (i, _, sum) => sum + data[i], sum => Interlocked.Add(ref total, sum));
        Check(total == 499500);
        Check(data.AsParallel().Select(x => x * 2).Sum() == 999000);
    }

    public static void Channels()
    {
        foreach (var channel in new[] { Channel.CreateUnbounded<Box>(), Channel.CreateBounded<Box>(3) })
        {
            var write = Task.Run(async () => { for (int i = 0; i < 1000; i++) await channel.Writer.WriteAsync(new Box { Value = i }); channel.Writer.Complete(); });
            var read = Task.Run(async () => { int n = 0; await foreach (var b in channel.Reader.ReadAllAsync()) { Check(b.Value == n++); b.Value = 0; } });
            Task.WaitAll(write, read);
        }
    }

    public static void Concurrent()
    {
        var queue = new ConcurrentQueue<Box>();
        var map = new ConcurrentDictionary<int, Box>();
        var bag = new ConcurrentBag<Box>();
        var stack = new ConcurrentStack<Box>();
        Action body = () =>
        {
            for (int i = 0; i < 1000; i++)
            {
                queue.Enqueue(new Box { Value = 1 });
                bag.Add(new Box { Value = 1 });
                stack.Push(new Box { Value = 1 });
                Check(map.GetOrAdd(i, static k => new Box { Value = k }).Value == i);
                if (queue.TryDequeue(out var a)) { Check(a.Value == 1); a.Value = 0; }
                if (bag.TryTake(out var b)) { Check(b.Value == 1); b.Value = 0; }
                if (stack.TryPop(out var c)) { Check(c.Value == 1); c.Value = 0; }
            }
        };
        Run.Together(body, body, body);
        using var blocking = new BlockingCollection<Box>(4);
        Run.Together(
            () => { for (int i = 0; i < 200; i++) blocking.Add(new Box { Value = i }); blocking.CompleteAdding(); },
            () => { int n = 0; foreach (var b in blocking.GetConsumingEnumerable()) Check(b.Value++ == n++); });
    }

    public static void Semaphores()
    {
        var box = new Box();
        using var slim = new SemaphoreSlim(1);
        using var semaphore = new Semaphore(1, 1);
        using var mutex = new Mutex();
        Action body = () => Run.Times(300, () =>
        {
            slim.Wait(); box.Value++; slim.Release();
            slim.WaitAsync().Wait(); box.Value++; slim.Release();
        });
        Run.Together(body, body, body);
        var other = new Box();
        body = () => Run.Times(300, () => { semaphore.WaitOne(); other.Value++; semaphore.Release(); });
        Run.Together(body, body);
        body = () => Run.Times(300, () => { mutex.WaitOne(); other.Value++; mutex.ReleaseMutex(); });
        Run.Together(body, body);
        Check(box.Value == 1800 && other.Value == 1200);
    }

    // Part of .NET, but only its folder says so. run.sh checks what the detector takes it for.
    public static void SharedFramework() => System.Reflection.Assembly.Load("netstandard");

    // Nothing but the signal orders the two: the pool's waiting thread doesn't touch the event.
    public static void RegisteredWait()
    {
        for (int i = 0; i < 20; i++)
        {
            var box = new Box();
            using var signal = new AutoResetEvent(false);
            using var done = new ManualResetEventSlim();
            var wait = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => { box.Value++; done.Set(); }, null, -1, executeOnlyOnce: true);
            Thread.Sleep(2);
            box.Value++;
            signal.Set();
            done.Wait();
            wait.Unregister(null);
        }
    }

    public static void Events()
    {
        var box = new Box();
        using var ping = new AutoResetEvent(false);
        using var pong = new AutoResetEvent(false);
        using var slim = new ManualResetEventSlim();
        using var countdown = new CountdownEvent(2);
        using var never = new ManualResetEvent(false);
        Run.Together(
            () => { for (int i = 0; i < 300; i++) { box.Value++; ping.Set(); pong.WaitOne(); } box.Value++; slim.Set(); countdown.Signal(); },
            () => { for (int i = 0; i < 300; i++) { WaitHandle.WaitAny([never, ping]); box.Value++; pong.Set(); } slim.Wait(); box.Value++; countdown.Signal(); },
            () => { countdown.Wait(); box.Value++; });
        ThreadPool.RegisterWaitForSingleObject(ping, (_, _) => { box.Value++; pong.Set(); }, null, -1, true);
        box.Value++;
        WaitHandle.SignalAndWait(ping, pong);
        Check(box.Value == 605);
    }

    public static void ReaderWriter()
    {
        var box = new Box();
        using var gate = new ReaderWriterLockSlim();
        Action write = () => Run.Times(500, () => { gate.EnterWriteLock(); box.Value++; gate.ExitWriteLock(); });
        Action read = () => Run.Times(500, () => { gate.EnterReadLock(); Check(box.Value >= 0); gate.ExitReadLock(); });
        Run.Together(write, read, read, write);
        var spin = new SpinLock();
        Action spinning = () => Run.Times(500, () => { bool taken = false; spin.Enter(ref taken); box.Value++; spin.Exit(); });
        Run.Together(spinning, spinning);
        Check(box.Value == 2000);
    }

    public static void LazyInit()
    {
        for (int i = 0; i < 50; i++)
        {
            var lazy = new Lazy<Box>(() => new Box { Value = 7 });
            Box? initialized = null;
            Action body = () => { Check(lazy.Value.Value == 7); Check(LazyInitializer.EnsureInitialized(ref initialized, () => new Box { Value = 8 }).Value == 8); };
            Run.Together(body, body, body);
        }
    }

    static class Statics
    {
        public static readonly List<int> List = new() { 1, 2, 3 };
        public static Box Box = new() { Value = 5 };
        static Statics() { Box.Value = 6; List.Add(4); }
    }
    public static void StaticInit()
    {
        Action body = () => { Check(Statics.List.Count == 4 && Statics.List[3] == 4); Check(Statics.Box.Value == 6); };
        Run.Together(body, body, body, body);
    }

    [ThreadStatic] static int t_count;
    [ThreadStatic] static Box? t_box;
    public static void ThreadStatics()
    {
        Action body = () => { for (int i = 0; i < 1000; i++) { t_count++; (t_box ??= new Box()).Value++; } Check(t_count == t_box!.Value); };
        for (int i = 0; i < 10; i++) Run.Together(body, body, body);
    }

    public static void Timers()
    {
        var box = new Box { Value = 1 };
        using var done = new ManualResetEventSlim();
        using var timer = new Timer(_ => { box.Value++; done.Set(); }, null, 5, Timeout.Infinite);
        done.Wait();
        Check(box.Value == 2);
    }

    public static void Cancel()
    {
        using var source = new CancellationTokenSource();
        var box = new Box();
        source.Token.Register(() => box.Value++);
        var waiting = Task.Run(async () => { try { await Task.Delay(-1, source.Token); } catch (OperationCanceledException) { } });
        box.Value++;
        source.Cancel();
        waiting.Wait();
        Check(box.Value == 2);
    }

    public static void Collections()
    {
        // Objects move and their old addresses are used by others.
        Action body = () =>
        {
            var kept = new List<Box>();
            for (int i = 0; i < 200_000; i++)
            {
                var b = new Box { Value = i, Text = "x" };
                if (i % 50 == 0) kept.Add(b);
                if (i % 50_000 == 0) GC.Collect(i / 50_000 % 3);
            }
            for (int i = 0; i < kept.Count; i++) Check(kept[i].Value == i * 50);
        };
        Run.Together(body, body, body);
    }

    public static void Sockets()
    {
        var box = new Box();
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen();
        var server = Task.Run(async () =>
        {
            using var s = await listener.AcceptAsync();
            var buffer = new byte[16];
            for (int i = 0; i < 100; i++)
            {
                Check(await s.ReceiveAsync(buffer) > 0);
                box.Value++;
                await s.SendAsync(buffer.AsMemory(0, 1));
            }
        });
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(listener.LocalEndPoint!);
        var one = new byte[1];
        for (int i = 0; i < 100; i++) { box.Value++; client.Send(one); client.Receive(one); }
        server.Wait();
        Check(box.Value == 200);
    }

    public static void ValueTaskSource()
    {
        var source = new Source();
        var box = new Box();
        var loop = Task.Run(async () => { for (int i = 0; i < 500; i++) { await source.Wait(); box.Value++; source.Consumed.Release(); } });
        for (int i = 0; i < 500; i++) { box.Value++; source.Set(); source.Consumed.Wait(); }
        loop.Wait();
        Check(box.Value == 1000);
    }

    class Source : System.Threading.Tasks.Sources.IValueTaskSource
    {
        System.Threading.Tasks.Sources.ManualResetValueTaskSourceCore<bool> core = new() { RunContinuationsAsynchronously = true };
        public readonly SemaphoreSlim Consumed = new(0);
        public ValueTask Wait() => new(this, core.Version);
        public void Set() => core.SetResult(true);
        public void GetResult(short token) { core.GetResult(token); core.Reset(); }
        public System.Threading.Tasks.Sources.ValueTaskSourceStatus GetStatus(short token) => core.GetStatus(token);
        public void OnCompleted(Action<object?> c, object? s, short t, System.Threading.Tasks.Sources.ValueTaskSourceOnCompletedFlags f) => core.OnCompleted(c, s, t, f);
    }

    // IL of many shapes, to see that it still does what it did.
    enum Color : byte { Red, Green }
    record struct Point(int X, double Y);
    interface IShape { int Size { get; } }
    struct Square : IShape { public int Side; public int Size => Side * Side; }
    static int SizeOf<T>(T[] items) where T : IShape { int n = 0; foreach (ref var i in items.AsSpan()) n += i.Size; for (int i = 0; i < items.Length; i++) { T copy = items[i]; items[i] = copy; n += copy.Size; } return n; }
    static ref T Pick<T>(T[] items, int i) => ref items[i];
    static unsafe long Unsafe(byte* p, int n) { long sum = 0; for (int i = 0; i < n; i++) { p[i] = (byte)i; sum += p[i]; } *(double*)p = 1.5; *(float*)(p + 8) = 2.5f; *(short*)(p + 12) = -3; return sum + (long)*(double*)p + (long)*(float*)(p + 8) + *(short*)(p + 12); }
    static int Filtered(int x) { try { if (x > 0) throw new ArgumentException("a"); return 0; } catch (ArgumentException e) when (e.Message.Length == x) { return 1; } catch (Exception) { return 2; } finally { t_count++; } }
    static int Switch(object o) => o switch { int i when i > 5 => i, int => 1, string { Length: > 2 } s => s.Length, Point(1, _) p => (int)p.Y, null => -1, _ => 0 };
    public static unsafe void Shapes()
    {
        var points = new Point[4];
        points[1] = new Point(1, 2.5); points[2] = points[1] with { X = 9 }; points[1].X += 3; Pick(points, 3).Y = 7;
        Check(points[1] == new Point(4, 2.5) && points[2].X == 9 && points[3].Y == 7);
        Color[] colors = [Color.Red, Color.Green]; colors[0] = colors[1]; Check(colors[0] == Color.Green);
        string[] strings = ["a", "b"]; object[] objects = strings; objects[0] = "c"; Check(strings[0] == "c" && objects[1] is "b");
        try { objects[1] = 5; Check(false); } catch (ArrayTypeMismatchException) { }
        try { _ = strings[5]; Check(false); } catch (IndexOutOfRangeException) { }
        try { Box? none = null; none!.Value = 1; Check(false); } catch (NullReferenceException) { }
        try { Box? none = null; Check(none!.Value == 1); } catch (NullReferenceException) { }
        Check(SizeOf(new Square[] { new() { Side = 2 }, new() { Side = 3 } }) == 26);
        byte* p = stackalloc byte[16]; Check(Unsafe(p, 16) == 120);
        Check(Filtered(0) == 0 && Filtered(1) == 1 && Filtered(5) == 2);
        Check(Switch(9) == 9 && Switch(3) == 1 && Switch("abc") == 3 && Switch(new Point(1, 4)) == 4 && Switch(null!) == -1 && Switch(1.0) == 0);
        var grid = new int[3, 3]; grid[1, 2] = 5; grid[1, 2]++; Check(grid[1, 2] == 6);
        (int a, long b, string c) tuple = (1, 2, "3"); var holder = new Holder<(int, long, string)>(); holder.Item = tuple; holder.Items[0] = holder.Item; Check(holder.Items[0].Item3 == "3");
        int? maybe = 5; var nullable = new Holder<int?>(); nullable.Item = maybe; nullable.Items[1] = null; Check(nullable.Item == 5 && nullable.Items[1] is null);
        decimal[] money = [1.5m, 2.5m]; money[0] += money[1]; Check(money[0] == 4m);
        float[] f = [1]; f[0] += 0.5f; nint[] n = [1]; n[0]++; short[] s = [1]; s[0]--; ulong[] u = [ulong.MaxValue]; u[0]++; Check(f[0] == 1.5f && n[0] == 2 && s[0] == 0 && u[0] == 0);
        delegate*<int, int> pointer = &Filtered; Check(pointer(0) == 0);
        IEnumerable<int> Count() { for (int i = 0; i < 5; i++) yield return i * i; }
        Check(Count().Where(x => x % 2 == 0).Sum() == 20);
        Check(string.Join(",", new SortedDictionary<int, string> { [2] = "b", [1] = "a" }.Values) == "a,b");
        dynamic d = 5; Check(d + 1 == 6);
        Check(System.Text.Json.JsonSerializer.Serialize(new Box { Value = 1 }, new System.Text.Json.JsonSerializerOptions { IncludeFields = true }).Contains("\"Value\":1"));
        Check(System.Text.RegularExpressions.Regex.IsMatch("abc123", "[a-z]+[0-9]{3}"));
    }

    static void Check(bool ok, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        if (!ok) throw new Exception($"wrong result at line {line}");
    }
}
