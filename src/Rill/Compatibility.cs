namespace Rill;

/// <summary>Callbacks are serialized per connection, including during work stealing.</summary>
public interface IProtocol
{
    void OnOpen(ref ConnectionContext connection) { }
    void OnRead(ref ConnectionContext connection, ReadOnlySpan<byte> input);
    void OnWritable(ref ConnectionContext connection) { }
    void OnTimer(ref ConnectionContext connection, int timerId) { }
    void OnWake(ref ConnectionContext connection) { }
    void OnClose(ref ConnectionContext connection) { }
}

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

// The compatibility facade forwards control-plane operations only. The worker
// runs a closed generic server for every mode, with no facade on the I/O path.
internal interface IServerControl : IDisposable
{
    int Port { get; }
    int WorkerCount { get; }
    WorkerStatistics GetWorkerStatistics(int worker);
    Statistics Stats { get; }
    (long Events, long Repeats) Readiness { get; }
    long RioRegisteredBytes { get; }
    Exception? Failure { get; }
    ServerFault? TakeFault();
    TimerToken ScheduleAt(long timestamp, Action callback, int worker = 0);
}

public sealed class Server : IDisposable, IServerControl
{
    readonly IServerControl server;
    public int Port => server.Port;
    public int WorkerCount => server.WorkerCount;
    public WorkerStatistics GetWorkerStatistics(int worker) => server.GetWorkerStatistics(worker);
    public Statistics Stats => server.Stats;
    (long Events, long Repeats) IServerControl.Readiness => server.Readiness;
    long IServerControl.RioRegisteredBytes => server.RioRegisteredBytes;
    public Exception? Failure => server.Failure;
    public ServerFault? TakeFault() => server.TakeFault();

    public Server(Func<ISession> createSession, Options? options = null)
    {
        ArgumentNullException.ThrowIfNull(createSession);
        server = new Server<SessionAdapter, SessionAdapter>(options, () =>
            new SessionAdapter(createSession() ?? throw new InvalidOperationException()));
    }

    Server(IServerControl server) => this.server = server;

    public static Server StartProtocol(Func<IProtocol> createProtocol, Options? options = null)
    {
        ArgumentNullException.ThrowIfNull(createProtocol);
        return new Server(new Server<ObjectAdapter, ObjectAdapter>(options, () =>
            new ObjectAdapter(createProtocol() ?? throw new InvalidOperationException())));
    }

    public TimerToken ScheduleAt(long timestamp, Action callback, int worker = 0) =>
        server.ScheduleAt(timestamp, callback, worker);

    public void Dispose() => server.Dispose();
}

internal readonly struct SessionAdapter(ISession session) : IProtocol<SessionAdapter>
{
    readonly ISession session = session;

    public static void OnRead(ref ConnectionContext c, ref SessionAdapter state, ReadOnlySpan<byte> input)
    {
        var reply = state.session.Receive(input);
        if (reply.Consumed == 0 && !reply.Output.IsEmpty) throw new InvalidOperationException("Output without consumption.");
        c.Consume(reply.Consumed);
        if (!reply.Output.IsEmpty) c.Write(reply.Output);
        if (reply.Close) c.Close();
    }

    public static void OnClose(ref ConnectionContext c, ref SessionAdapter state) =>
        (state.session as IDisposable)?.Dispose();
}

internal readonly struct ObjectAdapter(IProtocol protocol) : IProtocol<ObjectAdapter>
{
    readonly IProtocol protocol = protocol;

    public static void OnOpen(ref ConnectionContext c, ref ObjectAdapter state) => state.protocol.OnOpen(ref c);
    public static void OnRead(ref ConnectionContext c, ref ObjectAdapter state, ReadOnlySpan<byte> input) =>
        state.protocol.OnRead(ref c, input);
    public static void OnWritable(ref ConnectionContext c, ref ObjectAdapter state) => state.protocol.OnWritable(ref c);
    public static void OnTimer(ref ConnectionContext c, ref ObjectAdapter state, int id) => state.protocol.OnTimer(ref c, id);
    public static void OnWake(ref ConnectionContext c, ref ObjectAdapter state) => state.protocol.OnWake(ref c);
    public static void OnClose(ref ConnectionContext c, ref ObjectAdapter state)
    {
        try { state.protocol.OnClose(ref c); }
        finally { (state.protocol as IDisposable)?.Dispose(); }
    }
}
