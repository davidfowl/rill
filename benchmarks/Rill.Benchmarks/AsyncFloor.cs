using System.Threading.Tasks.Sources;
using Rill;

namespace Lab;

// A 16-byte echo. The application work is one copy, so the model dominates.
internal struct PingState { internal byte[] Reply; }

internal readonly struct PingProtocol : IProtocol<PingState>
{
    internal const int Bytes = 16;

    public static void OnOpen(ref ConnectionContext c, ref PingState state)
    {
        state.Reply = new byte[Bytes];
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public static void OnRead(ref ConnectionContext c, ref PingState state, ReadOnlySpan<byte> input)
    {
        if (input.Length < Bytes) return;
        input[..Bytes].CopyTo(state.Reply);
        c.Consume(Bytes);
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
        c.Write(state.Reply, 0, Bytes);
    }
    public static void OnTimer(ref ConnectionContext c, ref PingState state, int id) => c.Abort();
}

// The callback version of waiting for work that finishes on the thread pool.
internal struct HopState(bool task)
{
    internal readonly HopItem Item = new(task);
}

internal sealed class HopItem(bool task) : IThreadPoolWorkItem
{
    internal readonly byte[] Reply = new byte[PingProtocol.Bytes];
    internal ConnectionWaker Waker;
    internal volatile bool Done;
    Action? execute;
    internal void Start()
    {
        if (task) _ = Task.Run(execute ??= Execute);
        else ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
    }
    public void Execute() { Done = true; Waker.Wake(); }
}

internal readonly struct HopProtocol : IProtocol<HopState>
{
    public static void OnOpen(ref ConnectionContext c, ref HopState state)
    {
        state.Item.Waker = c.GetWaker();
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public static void OnRead(ref ConnectionContext c, ref HopState state, ReadOnlySpan<byte> input)
    {
        if (input.Length < PingProtocol.Bytes) return;
        input[..PingProtocol.Bytes].CopyTo(state.Item.Reply);
        c.Consume(PingProtocol.Bytes);
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
        c.PauseReads(); // One request at a time, as in the async handler.
        state.Item.Start();
    }
    public static void OnWake(ref ConnectionContext c, ref HopState state)
    {
        if (!state.Item.Done) return;
        state.Item.Done = false;
        c.ResumeReads();
        c.Write(state.Item.Reply, 0, PingProtocol.Bytes);
    }
    public static void OnTimer(ref ConnectionContext c, ref HopState state, int id) => c.Abort();
}

internal sealed class PoolHop : IValueTaskSource, IThreadPoolWorkItem
{
    ManualResetValueTaskSourceCore<bool> core;
    internal ValueTask Run()
    {
        core.Reset();
        var result = new ValueTask(this, core.Version);
        ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        return result;
    }
    public void Execute() => core.SetResult(true);
    public void GetResult(short token) => core.GetResult(token);
    public ValueTaskSourceStatus GetStatus(short token) => core.GetStatus(token);
    public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags) =>
        core.OnCompleted(continuation, state, token, flags);
}

// The least an await-based handler can do on this protocol. One object per connection,
// two reusable completions, and nothing to keep the application safe. No context for
// outside awaits, no ownership check, no deadline, no partial-frame tracking and no
// close handling. What this costs over PingProtocol is the price of await itself.
internal sealed class FloorConnection
{
    internal sealed class Signal : IValueTaskSource<bool>
    {
        ManualResetValueTaskSourceCore<bool> core;
        internal ValueTask<bool> Start() { core.Reset(); return new(this, core.Version); }
        internal void Complete() => core.SetResult(true);
        public bool GetResult(short token) => core.GetResult(token);
        public ValueTaskSourceStatus GetStatus(short token) => core.GetStatus(token);
        public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags) =>
            core.OnCompleted(continuation, state, token, flags);
    }

    internal readonly byte[] Buffer = new byte[PingProtocol.Bytes];
    internal readonly Signal Read = new(), Written = new();
    internal byte[]? Output;

    internal ValueTask<bool> ReadAsync() => Read.Start();
    internal ValueTask<bool> WriteAsync(byte[] data) { Output = data; return Written.Start(); }

    internal static async Task Ping(FloorConnection c)
    {
        while (await c.ReadAsync()) await c.WriteAsync(c.Buffer);
    }
}

internal struct FloorState { internal FloorConnection Connection; }

internal readonly struct FloorProtocol : IProtocol<FloorState>
{
    public static void OnOpen(ref ConnectionContext c, ref FloorState state)
    {
        state.Connection = new();
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
        _ = FloorConnection.Ping(state.Connection);
    }
    public static void OnRead(ref ConnectionContext c, ref FloorState state, ReadOnlySpan<byte> input)
    {
        if (input.Length < PingProtocol.Bytes) return;
        var connection = state.Connection;
        input[..PingProtocol.Bytes].CopyTo(connection.Buffer);
        c.Consume(PingProtocol.Bytes);
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
        connection.Read.Complete();
        c.Write(connection.Output!, 0, PingProtocol.Bytes);
    }
    public static void OnWritable(ref ConnectionContext c, ref FloorState state) => state.Connection.Written.Complete();
    public static void OnTimer(ref ConnectionContext c, ref FloorState state, int id) => c.Abort();
}
