namespace Rill;

/// <summary>Called serially per connection. The input span is valid only during this call.
/// The returned memory must remain stable until the next call or session disposal.</summary>
public interface ISession
{
    Reply Receive(ReadOnlySpan<byte> input);
}

/// <summary>Return default to request more input. Positive consumption can include several frames.</summary>
public readonly record struct Reply(int Consumed, ReadOnlyMemory<byte> Output, bool Close = false)
{
    public static Reply More => default;
    public static Reply Abort => new(0, default, true);
}

public enum Scheduling { Rearm, Drain, Fixed, Adaptive, Steal, Balanced }

public sealed record Options
{
    internal EpollMode BalancedPoll { get; init; } = EpollMode.Level;
    internal bool PreciseTimers { get; init; } = true;
    public int Port { get; init; }
    public bool UseIoUring { get; init; }
    public bool ListenOnAllInterfaces { get; init; }
    public int Workers { get; init; } = Math.Clamp(Environment.ProcessorCount, 1, 8);
    public int MaxConnections { get; init; } = 8192;
    public int MaxInputBytes { get; init; } = 65536;
    public int MaxResponseBytes { get; init; } = 4 * 1024 * 1024;
    public int Quantum { get; init; } = 65536;
    public Scheduling Policy { get; init; } = Scheduling.Balanced;
}

public readonly record struct Statistics(long Accepted, long Rejected, int Active, long Faults,
    long Turns, long Polls, long Arms, long Steals, long WouldBlock, long ReadBytes, long WrittenBytes);

/// <summary>IPv4 TCP server. Dispose from a control thread to stop and close all sessions.</summary>
public sealed partial class Server : IDisposable
{
    readonly Options config;
    readonly Func<object> factory;
    readonly bool protocols;
    readonly Slots live;
    readonly List<Shard> shards = [];
    readonly Thread listenerThread;
    readonly Poller listenerPoll;
    readonly nint listener;
    volatile bool stopping;
    int disposed;
    long accepted, rejected, faults;
    Exception? fatal;
    public Exception? Failure => Volatile.Read(ref fatal);
    public int Port { get; }
    public Statistics Stats => new(Interlocked.Read(ref accepted), Interlocked.Read(ref rejected),
        live.Count, Interlocked.Read(ref faults), shards.Sum(s => s.Turns), shards.Sum(s => s.Polls),
        shards.Sum(s => s.Arms), shards.Sum(s => s.Steals), shards.Sum(s => s.Blocks),
        shards.Sum(s => s.ReadBytes), shards.Sum(s => s.WrittenBytes));

    public Server(Func<ISession> createSession, Options? options = null)
        : this(createSession ?? throw new ArgumentNullException(nameof(createSession)), options, false) { }

    /// <summary>Start an event-driven listener with one protocol instance per connection.</summary>
    public static Server StartProtocol(Func<IProtocol> createProtocol, Options? options = null) =>
        new(createProtocol ?? throw new ArgumentNullException(nameof(createProtocol)), options, true);

    Server(Func<object> factory, Options? options, bool protocols)
    {
        this.factory = factory;
        this.protocols = protocols;
        config = options ?? new();
        if (config.Workers is < 1 or > 128 || config.MaxConnections < 1 || config.MaxInputBytes is < 1 or > 67108864 ||
            config.MaxResponseBytes < 1 || config.Port is < 0 or > 65535 ||
            config.Quantum is < 1024 or > 16777216 || !Enum.IsDefined(config.Policy))
            throw new ArgumentOutOfRangeException(nameof(options));
        if (protocols && config.UseIoUring)
            throw new NotSupportedException("Connection protocols require a poller with synchronous disarm.");
        live = new Slots(config.MaxConnections);
        listener = Native.Listen(config.Port, config.ListenOnAllInterfaces, out int port);
        Port = port;
        try
        {
            listenerPoll = Poller.Create();
            listenerPoll.Arm(listener, false, true);
            for (int i = 0; i < config.Workers; i++) shards.Add(new Shard(this, i));
            listenerThread = new Thread(AcceptLoop) { IsBackground = true, Name = "Rill accept" };
            foreach (var shard in shards) shard.Thread.Start();
            listenerThread.Start();
        }
        catch
        {
            stopping = true;
            foreach (var shard in shards)
            {
                if (shard.Thread.IsAlive) shard.Thread.Join();
                shard.Poll.Dispose();
            }
            listenerPoll?.Dispose();
            Native.Close(listener);
            throw;
        }
    }

    void Fail(Exception ex) { Interlocked.CompareExchange(ref fatal, ex, null); stopping = true; }

    void AcceptLoop()
    {
        Span<long> events = stackalloc long[1];
        int index = 0;
        try
        {
            while (!stopping)
            {
                if (listenerPoll.Wait(events, 25000) == 0) continue;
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
                    Connection c;
                    try
                    {
                        c = new Connection(fd, index, factory() ?? throw new InvalidOperationException());
                    }
                    catch
                    {
                        Native.Close(fd);
                        Interlocked.Increment(ref faults);
                        continue;
                    }
                    index = (index + 1) % shards.Count;
                    int key = live.Add(in c);
                    Interlocked.Increment(ref accepted);
                    var home = shards[c.Home];
                    if (protocols) home.Admit(key);
                    else home.Poll.Arm(fd, false, true, live.At(key).Tag(key));
                }
                listenerPoll.Arm(listener, false, false);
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
        ref var c = ref live.At(key);
        var session = c.Handler;
        if (protocols)
        {
            var home = shards[c.Home];
            c.Closing = true;
            if (c.TimerHead != 0) home.Timers.CancelAll(ref c.TimerHead);
            if (c.Armed && !home.Poll.Persistent) home.Poll.Disarm(c.Fd, c.WatchingWrite);
            var context = new ConnectionContext(ref c, key, home.Timers, config.MaxResponseBytes);
            try { ((IProtocol)session).OnClose(ref context); }
            catch { Interlocked.Increment(ref faults); }
        }
        Native.Close(c.Fd);
        c.Release();
        if (protocols && config.Policy == Scheduling.Steal) shards[c.Home].RemoveOwned(key);
        else live.Remove(key);
        if (session is IDisposable d)
            try { d.Dispose(); } catch { Interlocked.Increment(ref faults); }
    }

    public void Dispose()
    {
        if (Thread.CurrentThread == listenerThread || shards.Any(w => w.Thread == Thread.CurrentThread))
            throw new InvalidOperationException("Stop the server from outside its callbacks.");
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        stopping = true;
        listenerThread.Join();
        foreach (var shard in shards) shard.Thread.Join();
        listenerPoll.Dispose();
        Native.Close(listener);
        live.CloseAll(this);
        foreach (var shard in shards) { shard.Timers.Stop(); shard.Poll.Dispose(); }
    }
}
