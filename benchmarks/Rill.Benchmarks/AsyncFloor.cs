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

// The same wait as PoolHop, but posting reuses one delegate. ManualResetValueTaskSourceCore
// creates a delegate for each continuation it posts to a SynchronizationContext.
internal sealed class PoolSource : IValueTaskSource, IThreadPoolWorkItem
{
    static readonly Action<object?> completed = _ => throw new InvalidOperationException();
    static readonly SendOrPostCallback resume = static s => { var source = (PoolSource)s!; source.next!(source.state); };
    Action<object?>? continuation, next;
    object? state;
    SynchronizationContext? context;
    short version;

    internal ValueTask Run()
    {
        version++;
        continuation = next = null;
        state = context = null;
        var result = new ValueTask(this, version);
        ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        return result;
    }
    public void Execute()
    {
        // If the handler has not awaited yet it can now see the result and start the next
        // wait, so this must not touch the fields again.
        var action = Interlocked.Exchange(ref continuation, completed);
        if (action == null) return;
        next = action;
        if (context == null) action(state);
        else context.Post(resume, this);
    }
    void Check(short token) { if (token != version) throw new InvalidOperationException(); }
    public void GetResult(short token) => Check(token);
    public ValueTaskSourceStatus GetStatus(short token)
    {
        Check(token);
        return Volatile.Read(ref continuation) == completed ? ValueTaskSourceStatus.Succeeded : ValueTaskSourceStatus.Pending;
    }
    public void OnCompleted(Action<object?> action, object? value, short token, ValueTaskSourceOnCompletedFlags flags)
    {
        Check(token);
        state = value;
        context = (flags & ValueTaskSourceOnCompletedFlags.UseSchedulingContext) != 0 ? SynchronizationContext.Current : null;
        if (Interlocked.CompareExchange(ref continuation, action, null) == null) return;
        if (context != null) context.Post(new SendOrPostCallback(action), value);
        else ThreadPool.UnsafeQueueUserWorkItem(action, value, preferLocal: true);
    }
}

// A timer pause with no other thread involved.
internal readonly struct DelayProtocol : IProtocol<PingState>
{
    internal static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(1);
    const int Due = 9;
    public static void OnOpen(ref ConnectionContext c, ref PingState state)
    {
        state.Reply = new byte[PingProtocol.Bytes];
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public static void OnRead(ref ConnectionContext c, ref PingState state, ReadOnlySpan<byte> input)
    {
        if (input.Length < PingProtocol.Bytes) return;
        input[..PingProtocol.Bytes].CopyTo(state.Reply);
        c.Consume(PingProtocol.Bytes);
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
        c.PauseReads();
        c.ScheduleAfter(Wait, Due);
    }
    public static void OnTimer(ref ConnectionContext c, ref PingState state, int id)
    {
        if (id != Due) { c.Abort(); return; }
        c.ResumeReads();
        c.Write(state.Reply, 0, PingProtocol.Bytes);
    }
}

// Three ways to complete the same await. Structs, so each gets its own compiled code.
internal interface ISignal
{
    void Init();
    ValueTask<bool> Start();
    void Complete();
}

// A Task for each operation.
internal struct TaskSignal : ISignal
{
    TaskCompletionSource<bool> source;
    public void Init() { }
    public ValueTask<bool> Start() => new((source = new()).Task);
    public readonly void Complete() => source.SetResult(true);
}

// A reused IValueTaskSource over the runtime's general-purpose core.
internal struct CoreSignal : ISignal
{
    sealed class Source : IValueTaskSource<bool>
    {
        internal ManualResetValueTaskSourceCore<bool> Core;
        public bool GetResult(short token) => Core.GetResult(token);
        public ValueTaskSourceStatus GetStatus(short token) => Core.GetStatus(token);
        public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags) =>
            Core.OnCompleted(continuation, state, token, flags);
    }
    Source source;
    public void Init() => source = new();
    public readonly ValueTask<bool> Start() { source.Core.Reset(); return new(source, source.Core.Version); }
    public readonly void Complete() => source.Core.SetResult(true);
}

// A reused IValueTaskSource that relies on turns. The await and its completion are
// on one thread at a time, so nothing is interlocked.
internal struct TurnSignal : ISignal
{
    sealed class Source : IValueTaskSource<bool>
    {
        internal Action<object?>? Continuation;
        internal object? State;
        internal short Version;
        internal bool Done;
        void Check(short token) { if (token != Version) throw new InvalidOperationException(); }
        public bool GetResult(short token) { Check(token); return true; }
        public ValueTaskSourceStatus GetStatus(short token)
        {
            Check(token);
            return Done ? ValueTaskSourceStatus.Succeeded : ValueTaskSourceStatus.Pending;
        }
        public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
        {
            Check(token);
            Continuation = continuation;
            State = state;
        }
    }
    Source source;
    public void Init() => source = new();
    public readonly ValueTask<bool> Start()
    {
        source.Done = false;
        return new(source, ++source.Version);
    }
    public readonly void Complete()
    {
        source.Done = true;
        var next = source.Continuation!;
        source.Continuation = null;
        next(source.State);
    }
}

// The least an await-based handler can do on this protocol. One object per connection,
// two reusable completions, and nothing to keep the application safe. No context for
// outside awaits, no ownership check, no deadline, no partial-frame tracking and no
// close handling. What this costs over PingProtocol is the price of await itself.
internal sealed class FloorConnection<TSignal> where TSignal : struct, ISignal
{
    internal readonly byte[] Buffer = new byte[PingProtocol.Bytes];
    internal TSignal Read, Written;
    internal byte[]? Output;

    internal FloorConnection() { Read.Init(); Written.Init(); }
    internal ValueTask<bool> ReadAsync() => Read.Start();
    internal ValueTask<bool> WriteAsync(byte[] data) { Output = data; return Written.Start(); }

    internal static async Task Ping(FloorConnection<TSignal> c)
    {
        while (await c.ReadAsync()) await c.WriteAsync(c.Buffer);
    }
}

internal struct FloorState<TSignal> where TSignal : struct, ISignal { internal FloorConnection<TSignal> Connection; }

internal readonly struct FloorProtocol<TSignal> : IProtocol<FloorState<TSignal>> where TSignal : struct, ISignal
{
    public static void OnOpen(ref ConnectionContext c, ref FloorState<TSignal> state)
    {
        state.Connection = new();
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
        _ = FloorConnection<TSignal>.Ping(state.Connection);
    }
    public static void OnRead(ref ConnectionContext c, ref FloorState<TSignal> state, ReadOnlySpan<byte> input)
    {
        if (input.Length < PingProtocol.Bytes) return;
        var connection = state.Connection;
        input[..PingProtocol.Bytes].CopyTo(connection.Buffer);
        c.Consume(PingProtocol.Bytes);
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
        connection.Read.Complete();
        c.Write(connection.Output!, 0, PingProtocol.Bytes);
    }
    public static void OnWritable(ref ConnectionContext c, ref FloorState<TSignal> state) => state.Connection.Written.Complete();
    public static void OnTimer(ref ConnectionContext c, ref FloorState<TSignal> state, int id) => c.Abort();
}
