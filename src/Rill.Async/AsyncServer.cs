namespace Rill.Async;

/// <summary>Runs one async handler per connection on top of Server. The handler starts
/// on a worker in OnOpen. Returning flushes output and closes gracefully. An exception
/// closes the connection and counts as a fault. Dispose from a control thread.</summary>
public sealed class AsyncServer : IDisposable
{
    readonly Server<AsyncProtocol, AsyncState> server;

    public AsyncServer(Func<AsyncConnection, Task> handler, Options? options = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        options ??= new();
        server = new(options, () => new AsyncState(new AsyncConnection(handler, options.MaxResponseBytes)));
    }

    public int Port => server.Port;
    public int WorkerCount => server.WorkerCount;
    public Statistics Stats => server.Stats;
    public Exception? Failure => server.Failure;
    public ServerFault? TakeFault() => server.TakeFault();
    public WorkerStatistics GetWorkerStatistics(int worker) => server.GetWorkerStatistics(worker);
    public void Dispose() => server.Dispose();
}

/// <summary>Per-connection state for AsyncProtocol.</summary>
public readonly struct AsyncState
{
    internal readonly AsyncConnection Connection;
    internal AsyncState(AsyncConnection connection) => Connection = connection;

    /// <summary>State for hosting AsyncProtocol directly in a Server. Pass this from
    /// createState. maxWriteBytes must not exceed Options.MaxResponseBytes.</summary>
    public static AsyncState Create(Func<AsyncConnection, Task> handler, int maxWriteBytes)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxWriteBytes, 1);
        return new(new(handler, maxWriteBytes));
    }
}

/// <summary>Translates protocol callbacks into completions of the handler's pending awaits.</summary>
public readonly struct AsyncProtocol : IProtocol<AsyncState>
{
    public static void OnOpen(ref ConnectionContext c, ref AsyncState state) =>
        state.Connection.Run(ref c, TurnKind.Open);
    public static void OnRead(ref ConnectionContext c, ref AsyncState state, ReadOnlySpan<byte> input) =>
        state.Connection.Run(ref c, TurnKind.Read, input);
    public static void OnWritable(ref ConnectionContext c, ref AsyncState state) =>
        state.Connection.Run(ref c, TurnKind.Writable);
    public static void OnTimer(ref ConnectionContext c, ref AsyncState state, int timerId) =>
        state.Connection.Run(ref c, TurnKind.Timer, timerId: timerId);
    public static void OnWake(ref ConnectionContext c, ref AsyncState state) =>
        state.Connection.Run(ref c, TurnKind.Wake);
    public static void OnClose(ref ConnectionContext c, ref AsyncState state) =>
        state.Connection.Run(ref c, TurnKind.Close);
}

internal enum TurnKind { Open, Read, Writable, Timer, Wake, Close }

/// <summary>The connection closed before a write could finish. Letting this escape a
/// handler is a normal end of the connection, not a fault.</summary>
public sealed class ConnectionClosedException() : IOException("The connection is closed.");
