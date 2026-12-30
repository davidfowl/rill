namespace Rill;

public enum Scheduling { Rearm, Drain, Fixed, Adaptive, Steal, Balanced }

/// <summary>Server-wide admission, buffer and scheduling policy.
/// Property initializers are defaults. Validate checks the supported ranges
/// before the server opens a socket or starts a worker.</summary>
public sealed record Options
{
    // Rill policy, independent of OS socket limits. Keep automatic sizing
    // conservative while allowing explicit sizing on larger hosts. Raising
    // WorkerCeiling must also respect Connection.Home's byte-sized index.
    const int AutomaticWorkerCeiling = 8;
    const int WorkerCeiling = 128;
    const int InputCeilingBytes = 64 * 1024 * 1024;
    const int MinQuantumBytes = 1024;
    const int MaxQuantumBytes = 16 * 1024 * 1024;

    // Each worker reserves its tags and native event records on the stack
    // once. This bounds their size regardless of MaxConnections.
    internal const int MaxEventsPerPoll = 64;
    internal EpollMode BalancedPoll { get; init; } = EpollMode.Level;
    internal int PollBatch { get; init; } = MaxEventsPerPoll;
#if RILL_POLL_PAIR
    internal string? PollTrial { get; init; }
#endif
#if RILL_IDLE_PROBES
    const int MaxIdleProbes = 64; // Diagnostic busy-poll budget only.
    internal int IdleProbes { get; init; }
#endif
    // Keep level-triggered epoll interest across PauseReads and remove it only if
    // input arrives during the pause. A pause without input then needs no syscalls.
    internal bool LazyPause { get; init; } = true;
    internal bool PreciseTimers { get; init; } = true;

    /// <summary>TCP port in the unsigned 16-bit range. Zero lets the OS select a port.</summary>
    public int Port { get; init; }
    /// <summary>Use Linux io_uring for connected sockets. Requires FAST_POLL and NODROP.</summary>
    public bool UseIoUring { get; init; }
    // Experiment for a single issuer. Only the Balanced home worker can
    // stage receives between polls. Sends and cancellations stay immediate.
    internal bool BatchRingReceives { get; init; }
    /// <summary>Use a Windows I/O completion port per worker for connected sockets.</summary>
    public bool UseIocp { get; init; }
    /// <summary>Experimental Windows x64 registered I/O. Requires Balanced scheduling.</summary>
    public bool UseRio { get; init; }
    // RIO experiment. Bytes of registered memory held by each socket's
    // receive, a power of two from 64 through one page.
    internal int RioReceiveBytes { get; init; } = CompletionPool.InlineBytes;
    // RIO experiment. Size of the registrations rented for output longer
    // than one page, a multiple of the page size up to 1 MiB. Zero disables them.
    internal int RioBulkSendBytes { get; init; }
    // RIO experiment. One-page send registrations each worker creates at startup.
    internal int RioWarmSends { get; init; }
    // RIO. Milliseconds between shutting down sends on a finished socket and
    // closing its handle. Zero closes at once, which can reset the peer.
    internal int RioCloseDelayMs { get; init; } = 100;
    // Matched experiment. Avoid the usual synchronous write on IOCP.
    internal bool PostOnlyIocp { get; init; }
    // Windows benchmark control. A zero-length receive signals that a
    // normal recv should run. It carries no data and cannot identify FIN.
    internal bool IocpZeroByteReads { get; init; }
    public bool ListenOnAllInterfaces { get; init; }

    /// <summary>Keep one isolated exception for TakeFault. Off by default.
    /// The exception and everything it references stay live until taken or
    /// the server is collected. Stats.Faults counts faults in either mode.</summary>
    public bool CaptureFaults { get; init; }

    /// <summary>Dedicated event loops, excluding the acceptor. Defaults to the
    /// processor count capped at 8. Explicit values from 1 through 128 are supported.</summary>
    public int Workers { get; init; } = Math.Clamp(Environment.ProcessorCount, 1, AutomaticWorkerCeiling);

    /// <summary>Maximum live connections across all workers. Must be positive.
    /// At capacity, the acceptor closes new sockets and increments Rejected.
    /// On Linux and macOS the effective limit is lower when the process
    /// descriptor limit could not hold this many connections with 32 to spare.</summary>
    public int MaxConnections { get; init; } = 8_192;

    /// <summary>Maximum unconsumed input per connection, 1 byte through 64 MiB.
    /// Buffers grow on demand. Consume incrementally to stream larger messages.</summary>
    public int MaxInputBytes { get; init; } = 64 * 1024;

    /// <summary>Maximum bytes per submitted write. Must be positive. Larger
    /// responses can be sent in chunks using OnWritable.</summary>
    public int MaxResponseBytes { get; init; } = 4 * 1024 * 1024;

    /// <summary>Base read plus write budget per turn, 1 KiB through 16 MiB.
    /// Balanced and Adaptive can scale it by queue depth. Drain ignores it.</summary>
    public int Quantum { get; init; } = 64 * 1024;

    /// <summary>After a protocol calls Close and its output is flushed, the
    /// longest the server waits for the peer to close its side, in milliseconds.
    /// Until then it discards whatever the peer sends. Zero closes at once, which
    /// lets unread input turn the close into a reset. 0 through 60000.</summary>
    public int LingerMs { get; init; } = 1000;

    /// <summary>TCP keepalive for accepted connections. After this many silent
    /// seconds the OS probes the peer every third of that time and drops the
    /// connection after three unanswered probes. Zero (the default) disables it.
    /// Without it, or a protocol timeout, a peer that vanishes without a FIN or
    /// reset reaching this host holds its connection slot indefinitely.</summary>
    public int KeepAliveSeconds { get; init; }
    public TimerIndex ConnectionTimers { get; init; } = TimerIndex.Heap;
    public Scheduling Policy { get; init; } = Scheduling.Balanced;

    /// <summary>On Linux Balanced level-triggered epoll, allow one turn per returned
    /// event before polling again, with a minimum interval of eight turns. An empty
    /// queue still polls immediately. Timers are checked every turn. Defaults to
    /// false (eight turns). Other pollers and scheduling policies ignore this hint.</summary>
    public bool FinishReadyBatch { get; init; }

    internal static void Validate(Options options)
    {
        if (options.BatchRingReceives && (!options.UseIoUring || options.Policy != Scheduling.Balanced))
            throw new ArgumentException("Receive batching requires Balanced io_uring.");
        if (options.IocpZeroByteReads && !options.UseIocp)
            throw new ArgumentException("Zero-byte notifications require IOCP.");
        if (options.PostOnlyIocp && (!options.UseIocp || options.IocpZeroByteReads))
            throw new ArgumentException("Post-only mode requires buffered IOCP.");
        if (options.UseRio && options.Policy != Scheduling.Balanced)
            throw new ArgumentException("RIO request queues require an exclusive worker.");
        if (options.UseRio && (options.UseIoUring || options.UseIocp) || options.UseIoUring && options.UseIocp)
            throw new ArgumentException("Select only one completion backend.");
        if (!options.UseRio && (options.RioReceiveBytes != CompletionPool.InlineBytes || options.RioBulkSendBytes != 0 ||
            options.RioWarmSends != 0))
            throw new ArgumentException("Registered buffer sizes require RIO.");
        if (options.RioReceiveBytes is < CompletionPool.InlineBytes or > 4096 || !int.IsPow2(options.RioReceiveBytes))
            throw new ArgumentException("A RIO receive takes a power of two from 64 through 4096 bytes.");
        if (options.RioBulkSendBytes != 0 && (options.RioBulkSendBytes is <= 4096 or > RioQueue.MaxBulkBytes ||
            options.RioBulkSendBytes % 4096 != 0))
            throw new ArgumentException("A RIO bulk send takes a multiple of 4096 bytes above one page, up to 1 MiB.");
        if (options.LingerMs is < 0 or > 60_000)
            throw new ArgumentException("The close linger ranges from 0 through 60000 ms.");
        if (options.KeepAliveSeconds is < 0 or > 86_400)
            throw new ArgumentException("Keepalive ranges from 0 (off) through 86400 seconds.");
        if (options.RioCloseDelayMs is < 0 or > 10_000)
            throw new ArgumentException("The RIO close delay ranges from 0 through 10000 ms.");
        if (options.RioWarmSends < 0 || options.RioWarmSends > options.MaxConnections)
            throw new ArgumentException("Prewarmed RIO sends range from zero through the connection limit.");
        if (options.UseRio && (!OperatingSystem.IsWindows() ||
            System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64))
            throw new PlatformNotSupportedException("RIO requires Windows x64.");
        if ((options.UseIoUring && !OperatingSystem.IsLinux()) || (options.UseIocp && !OperatingSystem.IsWindows()))
            throw new PlatformNotSupportedException("The requested completion backend is unavailable on this OS.");
        if (options.Workers is < 1 or > WorkerCeiling || options.MaxConnections < 1 ||
            options.MaxInputBytes is < 1 or > InputCeilingBytes || options.MaxResponseBytes < 1 ||
            options.Quantum is < MinQuantumBytes or > MaxQuantumBytes ||
            options.Port is < 0 or > ushort.MaxValue || options.PollBatch is < 1 or > MaxEventsPerPoll ||
#if RILL_IDLE_PROBES
            options.IdleProbes is < 0 or > MaxIdleProbes ||
#endif
            !Enum.IsDefined(options.Policy) || !Enum.IsDefined(options.ConnectionTimers))
            throw new ArgumentOutOfRangeException(nameof(options));
    }
}

public readonly record struct Statistics(long Accepted, long Rejected, int Active, long Faults,
    long Turns, long Polls, long Arms, long Steals, long WouldBlock, long ReadBytes, long WrittenBytes);

/// <summary>Where an isolated exception was caught. A turn includes connection
/// timers and I/O. StandaloneTimer covers callbacks registered with ScheduleAt.</summary>
public enum FaultSource { StateFactory, Turn, Close, StandaloneTimer }

/// <summary>One isolated exception, with its observation time in Stopwatch
/// ticks. ConnectionId includes the slot generation and is null for state
/// creation and standalone timers. ManagedThreadId identifies the executing
/// thread, which can differ from the connection's home worker.</summary>
public sealed record ServerFault(FaultSource Source, Exception Exception, long? ConnectionId,
    int ManagedThreadId, long Timestamp);

/// <summary>Approximate sample of one event loop. Runnable excludes the current
/// callback and new admissions. OutstandingIo counts operations still awaiting
/// retirement, including staged reads, or null on readiness backends. NextTimerTimestamp
/// is the next wake in Stopwatch ticks, or long.MaxValue when none is scheduled.
/// Other fields are cumulative. The fields can change between reads.</summary>
public readonly record struct WorkerStatistics(int Runnable, int? OutstandingIo, long NextTimerTimestamp,
    long Turns, long Polls, long Events, long Repeats, long Arms, long Steals,
    long WouldBlock, long ReadBytes, long WrittenBytes);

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
    readonly Poller? listenerPoll;
#if RILL_POLL_PAIR
    readonly PairedPoll? pair;
    readonly bool shortReads;
#endif
    readonly nint listener;
    readonly CompletionPool? completions;
    // Linux wakes epoll on shutdown. Pollers without a shutdown signal need
    // a shorter recheck interval. Timers.Timeout assumes at most one second.
    const int ShutdownRecheckUs = 25_000;
    static int IdleWaitUs => OperatingSystem.IsLinux() ? Timers.MaxWaitUs : ShutdownRecheckUs;
    volatile bool stopping;
    int disposed;
    long accepted, rejected, faults;
    Exception? fatal;
    ServerFault? captured;
    public Exception? Failure => Volatile.Read(ref fatal);
    public int Port { get; }
    public int WorkerCount => shards.Count;

    /// <summary>Sample an event loop without posting work or waiting for a callback.</summary>
    public WorkerStatistics GetWorkerStatistics(int worker) => shards[worker].Sample();

    /// <summary>Atomically take the first published fault since the last
    /// successful take. Returns null when empty or CaptureFaults is disabled.
    /// Concurrent readers compete for the same sample. Fatal errors remain
    /// available separately through Failure.</summary>
    public ServerFault? TakeFault() => Interlocked.Exchange(ref captured, null);

    // Called only from catch blocks. Do not run a subscriber, format a
    // message or walk the stack on the acceptor or an event loop.
    void RecordFault(FaultSource source, Exception error, long? connectionId = null)
    {
        if (config.CaptureFaults && Volatile.Read(ref captured) == null)
        {
            var sample = new ServerFault(source, error, connectionId,
                Environment.CurrentManagedThreadId, System.Diagnostics.Stopwatch.GetTimestamp());
            Interlocked.CompareExchange(ref captured, sample, null);
        }
        Interlocked.Increment(ref faults);
    }

    (long Events, long Repeats) IServerControl.Readiness
    {
        get
        {
            long events = 0, repeats = 0;
            foreach (var shard in shards)
            {
                events += Volatile.Read(ref shard.Events);
                repeats += Volatile.Read(ref shard.Repeats);
            }
            return (events, repeats);
        }
    }

    internal Poller WorkerPoller(int worker) => shards[worker].Poll;

    // Diagnostic. One line per live connection with its scheduling state.
    internal List<string> DescribeLive(int limit)
    {
        var lines = new List<string>();
        Span<byte> one = stackalloc byte[1];
        for (int key = 1; key <= config.MaxConnections && lines.Count < limit; key++)
            if (live.TryPeek(key, out var c))
            {
                // Peek without consuming: 0 is end of stream, a positive count is
                // unread data, a negative value is the socket error (would-block if nothing is there).
                int peek = c.Fd == -1 || config.UseRio ? int.MinValue : Native.Read(c.Fd, one, 2);
                string kernel = peek == int.MinValue ? "n/a" : peek >= 0 ? peek.ToString() : "error" + Native.Error;
                lines.Add($"slot={key} home={c.Home} kernel_peek={kernel} opened={c.Opened} armed={c.Armed} write={c.WatchingWrite} registered={c.Registered} " +
                    $"dispatch={c.Dispatch} paused={c.Paused} closing={c.Closing} yielding={c.Yielding} timer_ready={c.TimerReady} " +
                    $"timers={(c.TimerHead != 0)} pending={c.Pending.Length}");
            }
        return lines;
    }
    // Diagnostic. Each worker updates its own total, so read it while idle.
    long IServerControl.RioRegisteredBytes => shards.Sum(s => (s.Completion as RioPoll)?.Queue.RegisteredBytes ?? 0L);

    public Statistics Stats
    {
        get
        {
            // Keep monitoring independent of LINQ enumerator boxing and JIT tier.
            long turns = 0, polls = 0, arms = 0, steals = 0, blocks = 0, read = 0, written = 0;
            foreach (var shard in shards)
            {
                turns += Volatile.Read(ref shard.Turns);
                polls += Volatile.Read(ref shard.Polls);
                arms += Volatile.Read(ref shard.Arms);
                steals += Volatile.Read(ref shard.Steals);
                blocks += Volatile.Read(ref shard.Blocks);
                read += Volatile.Read(ref shard.ReadBytes);
                written += Volatile.Read(ref shard.WrittenBytes);
            }
            return new(Interlocked.Read(ref accepted), Interlocked.Read(ref rejected), live.Count,
                Interlocked.Read(ref faults), turns, polls, arms, steals, blocks, read, written);
        }
    }

    /// <summary>Start the listener. Optional state creation runs on the acceptor
    /// once per admission. The worker passes that state by reference to callbacks.</summary>
    public Server(Options? options = null, Func<TState>? createState = null)
    {
        factory = createState;
        config = options ?? new();
        Options.Validate(config);
        if (config.UseIoUring || config.UseIocp || config.UseRio)
            completions = new(config.MaxConnections, config.IocpZeroByteReads || config.UseRio, externalWrites: config.UseRio);
#if RILL_POLL_PAIR
        string? trial = config.PollTrial ?? Environment.GetEnvironmentVariable("RILL_POLL_TRIAL");
        if (trial != null)
        {
            if (completions != null || !OperatingSystem.IsLinux() || config.Policy != Scheduling.Balanced || !Protocols ||
                config.MaxConnections >= PairedPoll.Terminal - 1)
                throw new NotSupportedException("Poll trials require Linux Balanced protocol workers and space for two tag bits");
            if (trial.StartsWith("pair-", StringComparison.Ordinal) && config.Workers != 2)
                throw new NotSupportedException("A shared poller requires two workers");
            if (trial is "edge-prefix" or "short-prefix" && !config.FinishReadyBatch)
                throw new NotSupportedException("The private prefix trials require FinishReadyBatch");
            var mode = trial switch
            {
                "level" or "pair-level" => EpollMode.Level,
                "edge" or "pair-edge" or "short" or "pair-short" or "edge-prefix" or "short-prefix" => EpollMode.Edge,
                _ => throw new ArgumentException("Unknown poll trial")
            };
            config = config with { BalancedPoll = mode, PollTrial = trial };
            shortReads = trial is "short" or "pair-short" or "short-prefix";
        }
#endif
#if RILL_SLOT_STUDY
        if (Environment.GetEnvironmentVariable("RILL_AOT_FINISH_BATCH") is { } finish)
            config = config with { FinishReadyBatch = finish == "1" };
        live = new Slots(config.MaxConnections, Environment.GetEnvironmentVariable("RILL_GROUP_SLOTS") == "1" ? config.Workers : 1) { MaxResponse = config.MaxResponseBytes };
#else
        live = new Slots(config.MaxConnections) { MaxResponse = config.MaxResponseBytes };
#endif
        listener = Native.Listen(config.Port, config.ListenOnAllInterfaces, out int port, config.UseRio, config.KeepAliveSeconds);
        admissionLimit = (int)Math.Clamp(Native.FreeDescriptors() - DescriptorReserve, 1, config.MaxConnections);
        Port = port;
        try
        {
            // The acceptor is the only listener owner. Level readiness
            // survives a retryable accept error without an EPOLL_CTL_MOD.
            if (!config.UseRio)
            {
                listenerPoll = Poller.Create(EpollMode.Level);
                listenerPoll.Arm(listener, false, true);
            }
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
        if (!OperatingSystem.IsLinux() && !config.UseIocp && !config.UseRio) return;
        // Failure and Dispose can race. Join every thread that can signal
        // before closing any poller, including on partial startup.
        if (listenerPoll != null) Signal(listenerPoll);
        foreach (var shard in shards) Signal(shard.Poll);

        void Signal(Poller poll)
        {
            try { poll.Wake(); }
            catch (Exception ex) { Interlocked.CompareExchange(ref fatal, ex, null); }
        }
    }

    // A process that runs out of descriptors cannot be relied on. The runtime
    // itself then fails, for example with OutOfMemoryException from a contended
    // lock. Keep this many descriptors free for it and for the application by
    // admitting fewer connections than MaxConnections when the limit is low.
    const int DescriptorReserve = 32;
    readonly int admissionLimit;
    internal int AdmissionLimit => admissionLimit;
    const int AcceptPauseMs = 10;
    long acceptPauses;
    internal long AcceptPauses => Interlocked.Read(ref acceptPauses);

    void AcceptLoop()
    {
        const int ListenerEvents = 1;
        Span<long> events = stackalloc long[ListenerEvents];
        Span<byte> scratch = OperatingSystem.IsWindows() ? [] : stackalloc byte[ListenerEvents * Poller.MaxEventBytes];
        int index = 0;
        try
        {
            using var registered = config.UseRio ? new RioAccept(listener, () => stopping, config.KeepAliveSeconds) : null;
            while (!stopping)
            {
                if (listenerPoll != null && listenerPoll.Wait(events, IdleWaitUs, scratch) == 0) continue;
                while (!stopping)
                {
                    nint fd;
                    try { fd = registered == null ? Native.Accept(listener, config.KeepAliveSeconds) : registered.Next(); }
                    catch (System.ComponentModel.Win32Exception ex) when (Native.Exhausted(ex.NativeErrorCode))
                    {
                        fd = Native.AcceptExhausted;
                    }
                    if (fd == Native.AcceptExhausted)
                    {
                        // Out of descriptors or buffers. Existing connections keep
                        // running. Try again shortly, when some may have closed.
                        Interlocked.Increment(ref acceptPauses);
                        Thread.Sleep(AcceptPauseMs);
                        break;
                    }
                    if (fd == -1) break;
                    if (live.Count >= admissionLimit)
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
                    catch (Exception ex)
                    {
                        Native.Close(fd);
                        RecordFault(FaultSource.StateFactory, ex);
                        continue;
                    }
                    var c = new Connection(fd, index);
                    index = (index + 1) % shards.Count;
                    int key = live.Add(in c, in state);
                    Interlocked.Increment(ref accepted);
                    var home = shards[c.Home];
                    if (Protocols || completions != null) home.Admit(key);
                    else home.Poll.Arm(fd, false, true, live.At(key).Tag(key));
                }
                if (listenerPoll is { Persistent: false }) listenerPoll.Arm(listener, false, false);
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
        if (completions != null && stopping)
        {
            try { shards[c.Home].Completion!.Retire(key, c.Fd); }
            catch (Exception ex)
            {
                // A failed cancellation still owes a target. Interrupt the
                // stream, continue closing other sockets and drain the port.
                Interlocked.CompareExchange(ref fatal, ex, null);
                Native.shutdown(c.Fd, 2);
            }
        }
        if (Protocols)
        {
            var home = shards[c.Home];
            c.Closing = true;
            if (c.TimerHead != 0) home.Timers.CancelAll(ref c.TimerHead);
            if (c.Armed && !home.Poll.Persistent) home.Poll.Disarm(c.Fd, c.WatchingWrite);
        }
        // RIO cancels outstanding operations by closing the socket. Never
        // hand a potentially recycled SOCKET to OnClose after cancellation.
        var rio = shards[c.Home].Completion as RioPoll;
        if (rio != null && rio.WasClosed(key)) c.Fd = -1;
        var context = new ConnectionContext(ref c, key, shards[c.Home].Timers, config.MaxResponseBytes);
        try { TProtocol.OnClose(ref context, ref entry.ProtocolState); }
        catch (Exception ex) { RecordFault(FaultSource.Close, ex, c.Tag(key)); }
        if (rio != null) rio.Detach(key, c.Fd, stopping);
        else Native.Close(c.Fd);
        c.Release();
        if ((Protocols || completions != null) && config.Policy == Scheduling.Steal) shards[c.Home].RemoveOwned(key);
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
        listenerPoll?.Dispose();
        Native.Close(listener);
        try
        {
            live.CloseAll(this);
            // Native code only touches the staging cells. Keep them pinned
            // across socket close until every outstanding target has retired.
            if (completions != null)
            {
                foreach (var shard in shards) shard.Completion!.Drain();
                completions.Dispose();
            }
        }
        finally
        {
            foreach (var shard in shards) { shard.Timers.Stop(); shard.Poll.Dispose(); }
        }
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
