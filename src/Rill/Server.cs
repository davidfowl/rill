namespace Rill;

public enum Scheduling { Rearm, Drain, Fixed, Adaptive, Steal, Balanced }

public sealed record Options
{
    internal EpollMode BalancedPoll { get; init; } = EpollMode.Level;
    internal int PollBatch { get; init; } = 64;
#if RILL_POLL_PAIR
    internal string? PollTrial { get; init; }
#endif
#if RILL_IDLE_PROBES
    internal int IdleProbes { get; init; }
#endif
    internal bool PreciseTimers { get; init; } = true;
    public int Port { get; init; }
    public bool UseIoUring { get; init; }
    public bool ListenOnAllInterfaces { get; init; }
    public int Workers { get; init; } = Math.Clamp(Environment.ProcessorCount, 1, 8);
    public int MaxConnections { get; init; } = 8192;
    public int MaxInputBytes { get; init; } = 65536;
    public int MaxResponseBytes { get; init; } = 4 * 1024 * 1024;
    public int Quantum { get; init; } = 65536;
    public TimerIndex ConnectionTimers { get; init; } = TimerIndex.Heap;
    public Scheduling Policy { get; init; } = Scheduling.Balanced;

    /// <summary>On Linux Balanced level-triggered epoll, allow one turn per returned
    /// event before polling again, with a minimum interval of eight turns. An empty
    /// queue still polls immediately. Timers are checked every turn. Defaults to
    /// false (eight turns). Other pollers and scheduling policies ignore this hint.</summary>
    public bool FinishReadyBatch { get; init; }
}

public readonly record struct Statistics(long Accepted, long Rejected, int Active, long Faults,
    long Turns, long Polls, long Arms, long Steals, long WouldBlock, long ReadBytes, long WrittenBytes);

/// <summary>IPv4 TCP server. Dispose from a control thread to stop and close all sessions.</summary>
public sealed partial class Server<TProtocol, TState> : IDisposable, IServerControl
    where TProtocol : struct, IProtocol<TState>
    where TState : struct
{
    readonly Options config;
    readonly Func<TState>? factory;
    // The JIT folds this for each specialization, including the session control.
    static bool Protocols => typeof(TProtocol) != typeof(SessionAdapter);
    readonly Slots live;
    readonly List<Shard> shards = [];
    readonly Thread listenerThread;
    readonly Poller listenerPoll;
#if RILL_POLL_PAIR
    readonly PairedPoll? pair;
    readonly bool shortReads;
#endif
    readonly nint listener;
    // Timers.Timeout assumes the maximum never exceeds one second.
    static int IdleWaitUs => OperatingSystem.IsLinux() ? 1_000_000 : 25_000;
    volatile bool stopping;
    int disposed;
    long accepted, rejected, faults;
    Exception? fatal;
    public Exception? Failure => Volatile.Read(ref fatal);
    public int Port { get; }
    (long Events, long Repeats) IServerControl.Readiness =>
        (shards.Sum(s => s.Events), shards.Sum(s => s.Repeats));
    public Statistics Stats => new(Interlocked.Read(ref accepted), Interlocked.Read(ref rejected),
        live.Count, Interlocked.Read(ref faults), shards.Sum(s => s.Turns), shards.Sum(s => s.Polls),
        shards.Sum(s => s.Arms), shards.Sum(s => s.Steals), shards.Sum(s => s.Blocks),
        shards.Sum(s => s.ReadBytes), shards.Sum(s => s.WrittenBytes));

    /// <summary>Start the listener. Optional state creation runs on the acceptor
    /// once per admission. The worker passes that state by reference to callbacks.</summary>
    public Server(Options? options = null, Func<TState>? createState = null)
    {
        factory = createState;
        config = options ?? new();
        if (config.Workers is < 1 or > 128 || config.MaxConnections < 1 || config.MaxInputBytes is < 1 or > 67108864 ||
#if RILL_IDLE_PROBES
            config.IdleProbes is < 0 or > 64 ||
#endif
            config.PollBatch is < 1 or > 64 ||
            config.MaxResponseBytes < 1 || config.Port is < 0 or > 65535 ||
            config.Quantum is < 1024 or > 16777216 || !Enum.IsDefined(config.Policy) || !Enum.IsDefined(config.ConnectionTimers))
            throw new ArgumentOutOfRangeException(nameof(options));
        if (Protocols && config.UseIoUring)
            throw new NotSupportedException("Connection protocols require a poller with synchronous disarm.");
#if RILL_POLL_PAIR
        string? trial = config.PollTrial ?? Environment.GetEnvironmentVariable("RILL_POLL_TRIAL");
        if (trial != null)
        {
            if (!OperatingSystem.IsLinux() || config.Policy != Scheduling.Balanced || !Protocols ||
                config.Workers != 2 || config.MaxConnections >= PairedPoll.Terminal - 1)
                throw new NotSupportedException("Poll trials require two Linux Balanced protocol workers");
            var mode = trial switch
            {
                "level" or "pair-level" => EpollMode.Level,
                "edge" or "pair-edge" or "short" or "pair-short" => EpollMode.Edge,
                _ => throw new ArgumentException("Unknown poll trial")
            };
            config = config with { BalancedPoll = mode, PollTrial = trial };
            shortReads = trial is "short" or "pair-short";
        }
#endif
#if RILL_SLOT_STUDY
        if (Environment.GetEnvironmentVariable("RILL_AOT_FINISH_BATCH") is { } finish)
            config = config with { FinishReadyBatch = finish == "1" };
        live = new Slots(config.MaxConnections, Environment.GetEnvironmentVariable("RILL_GROUP_SLOTS") == "1" ? config.Workers : 1);
#else
        live = new Slots(config.MaxConnections);
#endif
        listener = Native.Listen(config.Port, config.ListenOnAllInterfaces, out int port);
        Port = port;
        try
        {
            // The acceptor is the only listener owner. Level readiness
            // survives a retryable accept error without an EPOLL_CTL_MOD.
            listenerPoll = Poller.Create(EpollMode.Level);
            listenerPoll.Arm(listener, false, true);
#if RILL_POLL_PAIR
            if (trial?.StartsWith("pair-", StringComparison.Ordinal) == true)
                pair = new(config.MaxConnections, config.BalancedPoll, config.PreciseTimers, shortReads);
#endif
            for (int i = 0; i < config.Workers; i++) shards.Add(new Shard(this, i));
            listenerThread = new Thread(AcceptLoop) { IsBackground = true, Name = "Rill accept" };
            foreach (var shard in shards) shard.Thread.Start();
            listenerThread.Start();
        }
        catch
        {
            RequestStop();
            foreach (var shard in shards) if (shard.Thread.IsAlive) shard.Thread.Join();
            foreach (var shard in shards) shard.Poll.Dispose();
#if RILL_POLL_PAIR
            pair?.Dispose();
#endif
            listenerPoll?.Dispose();
            Native.Close(listener);
            throw;
        }
    }

    void Fail(Exception ex)
    {
        Interlocked.CompareExchange(ref fatal, ex, null);
        RequestStop();
    }

    void RequestStop()
    {
        stopping = true;
        if (!OperatingSystem.IsLinux()) return;
        // Failure and Dispose can race. Join every thread that can signal
        // before closing any poller, including on partial startup.
        if (listenerPoll != null) Signal(listenerPoll);
        if (!config.UseIoUring)
            foreach (var shard in shards) Signal(shard.Poll);

        void Signal(Poller poll)
        {
            try { poll.Wake(); }
            catch (Exception ex) { Interlocked.CompareExchange(ref fatal, ex, null); }
        }
    }

    void AcceptLoop()
    {
        Span<long> events = stackalloc long[1];
        int index = 0;
        try
        {
            while (!stopping)
            {
                if (listenerPoll.Wait(events, IdleWaitUs) == 0) continue;
                while (!stopping)
                {
                    nint fd = Native.Accept(listener);
                    if (fd == -1) break;
                    if (live.Count >= config.MaxConnections)
                    {
                        Interlocked.Increment(ref rejected);
                        Native.Close(fd);
                        continue;
                    }
                    TState state;
                    try
                    {
                        state = factory == null ? default : factory();
                    }
                    catch
                    {
                        Native.Close(fd);
                        Interlocked.Increment(ref faults);
                        continue;
                    }
                    var c = new Connection(fd, index);
                    index = (index + 1) % shards.Count;
                    int key = live.Add(in c, in state);
                    Interlocked.Increment(ref accepted);
                    var home = shards[c.Home];
                    if (Protocols) home.Admit(key);
                    else home.Poll.Arm(fd, false, true, live.At(key).Tag(key));
                }
                if (!listenerPoll.Persistent) listenerPoll.Arm(listener, false, false);
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    /// <summary>Schedule once in Stopwatch timestamp units on the selected event loop.</summary>
    public TimerToken ScheduleAt(long timestamp, Action callback, int worker = 0)
    {
        ObjectDisposedException.ThrowIf(stopping, this);
        if ((uint)worker >= shards.Count) throw new ArgumentOutOfRangeException(nameof(worker));
        var shard = shards[worker];
        return shard.Timers.Add(timestamp, callback, Thread.CurrentThread == shard.Thread ? null : shard.Poll);
    }

    void Drop(int key)
    {
        ref var entry = ref live.Entry(key);
        ref var c = ref entry.Transport;
        if (Protocols)
        {
            var home = shards[c.Home];
            c.Closing = true;
            if (c.TimerHead != 0) home.Timers.CancelAll(ref c.TimerHead);
            if (c.Armed && !home.Poll.Persistent) home.Poll.Disarm(c.Fd, c.WatchingWrite);
        }
        var context = new ConnectionContext(ref c, key, shards[c.Home].Timers, config.MaxResponseBytes);
        try { TProtocol.OnClose(ref context, ref entry.ProtocolState); }
        catch { Interlocked.Increment(ref faults); }
        Native.Close(c.Fd);
        c.Release();
        if (Protocols && config.Policy == Scheduling.Steal) shards[c.Home].RemoveOwned(key);
        else live.Remove(key);
    }

    public void Dispose()
    {
        if (Thread.CurrentThread == listenerThread || shards.Any(w => w.Thread == Thread.CurrentThread))
            throw new InvalidOperationException("Stop the server from outside its callbacks.");
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        RequestStop();
        listenerThread.Join();
        foreach (var shard in shards) shard.Thread.Join();
        listenerPoll.Dispose();
        Native.Close(listener);
        live.CloseAll(this);
        foreach (var shard in shards) { shard.Timers.Stop(); shard.Poll.Dispose(); }
#if RILL_POLL_PAIR
        pair?.Dispose();
        ReportPollTrial();
#endif
#if RILL_SLOT_STUDY
        // Lifetime counters, outside the timed interval. Workers have joined.
        if (Environment.GetEnvironmentVariable("RILL_AOT_FINISH_BATCH") != null)
        {
            var (events, repeats) = ((IServerControl)this).Readiness;
            var stats = Stats;
            Console.Error.WriteLine($"READY,{(config.FinishReadyBatch ? 1 : 0)},{stats.Turns},{stats.Polls},{events},{repeats}");
        }
#endif
    }
}
