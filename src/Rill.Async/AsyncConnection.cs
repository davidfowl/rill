using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks.Sources;

// Pointers to ConnectionTurn target a live stack frame, which the GC still scans.
#pragma warning disable CS8500

namespace Rill.Async;

/// <summary>A connection as seen by an async handler. Handler code runs in the
/// connection's turns, one piece at a time, so it needs no locks for its own state.
/// Every await returns to a turn unless it uses ConfigureAwait(false). Blocking stalls
/// the worker and every connection on it. Await each ValueTask once.</summary>
public sealed class AsyncConnection
{
    const int DeadlineTimer = 1, DelayTimer = 2;

    // Lives on the callback's stack. The handler reaches it through a pointer that
    // is cleared before the callback returns. Spans it hands out cannot cross an
    // await, so user code cannot hold one past the callback either.
    ref struct ConnectionTurn
    {
        internal ConnectionContext Context;
        internal ReadOnlySpan<byte> Input;
    }

    readonly Func<AsyncConnection, Task> handler;
    readonly int maxWrite;
    readonly ConnectionScheduler scheduler = new();
    readonly Operation read, write;
    Operation? delay;
    CancellationTokenSource? closing;

    unsafe void* turn;
    int turnThread;
    // Buffered bytes the handler has looked at. After a read that consumed nothing,
    // the next one needs more than this, or an incomplete frame would spin.
    int examined;
    bool progressed;
    ReadOnlyMemory<byte> unsent;
    Task? running;
    bool opened, aborted, finished, observed;
    volatile bool closed;
    Exception? error;

    internal AsyncConnection(Func<AsyncConnection, Task> handler, int maxWrite)
    {
        this.handler = handler;
        this.maxWrite = maxWrite;
        read = new(this);
        write = new(this);
    }

    /// <summary>Identifies one connection lifetime, as in ConnectionContext.Id.</summary>
    public long Id { get; private set; }

    /// <summary>Cancelled when the connection closes. A handler waiting on something
    /// other than the socket does not read, so a peer that disconnects then goes
    /// unnoticed until the next read or write. Letting the resulting
    /// OperationCanceledException escape the handler is not a fault.</summary>
    public CancellationToken Closed
    {
        get
        {
            var source = Volatile.Read(ref closing);
            if (source == null)
            {
                var created = new CancellationTokenSource();
                source = Interlocked.CompareExchange(ref closing, created, null) ?? created;
                // OnClose sets the flag before it looks for a source.
                Interlocked.MemoryBarrier();
                if (closed) source.Cancel();
            }
            return source.Token;
        }
    }

    unsafe ref ConnectionTurn Turn
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (turnThread != Environment.CurrentManagedThreadId) ThrowOutsideTurn();
            return ref *(ConnectionTurn*)turn;
        }
    }

    static void ThrowOutsideTurn() => throw new InvalidOperationException(
        "Use a connection only from its own handler. Avoid ConfigureAwait(false) before using it.");

    /// <summary>Wait for input. True means Input has data. False means the connection
    /// closed. If the handler consumed part of the input, the rest is returned at once.
    /// If it looked at the input and consumed nothing, this waits for more bytes.</summary>
    public ValueTask<bool> ReadAsync()
    {
        if (closed) return new(false);
        ref var current = ref Turn;
        if (aborted) return new(false);
        if (read.Waiting) throw new InvalidOperationException("A read is already pending.");
        if (progressed)
        {
            // Offer the rest again even if the handler already peeked at it.
            progressed = false;
            examined = 0;
        }
        // Rill offers buffered input again only when more arrives, so input that the
        // handler has not looked at yet has to be reported here.
        if (current.Input.Length > examined) return new(true);
        return read.Start();
    }

    /// <summary>Buffered input, valid until the next await. Empty unless this code is
    /// running because a read completed. Unconsumed bytes return with the next read.</summary>
    public ReadOnlySpan<byte> Input
    {
        get
        {
            if (closed) return default;
            var input = Turn.Input;
            if (input.Length > examined) examined = input.Length;
            return input;
        }
    }

    /// <summary>Remove bytes from the front of Input. Call this before awaiting
    /// anything else.</summary>
    public void Consume(int count)
    {
        ref var current = ref Turn;
        if ((uint)count > (uint)current.Input.Length)
            throw new ArgumentOutOfRangeException(nameof(count), "Consume input before the next await.");
        if (count == 0) return;
        current.Context.Consume(count);
        current.Input = current.Input[count..];
        progressed = true;
    }

    /// <summary>Send a buffer without copying it. Completes when the kernel has accepted
    /// every byte, and the buffer must not change before then. This is where
    /// backpressure reaches the handler. No input is read while a write is pending.</summary>
    /// <exception cref="ConnectionClosedException">The connection closed first.</exception>
    public ValueTask WriteAsync(ReadOnlyMemory<byte> data)
    {
        if (closed) return ValueTask.FromException(new ConnectionClosedException());
        ref var current = ref Turn;
        if (aborted) return ValueTask.FromException(new ConnectionClosedException());
        if (write.Waiting) throw new InvalidOperationException("A write is already pending.");
        if (data.IsEmpty) return default;
        Submit(ref current.Context, data);
        return write.StartVoid();
    }

    void Submit(ref ConnectionContext c, ReadOnlyMemory<byte> data)
    {
        int count = Math.Min(data.Length, maxWrite);
        unsent = data[count..];
        // Arrays skip a type test on every send. See docs/write-range.md.
        if (MemoryMarshal.TryGetArray(data, out var range)) c.Write(range.Array!, range.Offset, count);
        else c.Write(data[..count]);
    }

    /// <summary>Resume after a delay, using a connection timer instead of a
    /// System.Threading.Timer. Only one can be pending. Returns early if the
    /// connection closes.</summary>
    public ValueTask DelayAsync(TimeSpan duration)
    {
        if (closed) return default;
        ref var current = ref Turn;
        if (aborted) return default;
        delay ??= new(this);
        if (delay.Waiting) throw new InvalidOperationException("A delay is already pending.");
        current.Context.ScheduleAfter(duration, DelayTimer);
        return delay.StartVoid();
    }

    /// <summary>Abort the connection unless this is called again, or cleared, within the
    /// time given. It covers idle reads, stalled writes and slow handler work.</summary>
    public void SetDeadline(TimeSpan duration)
    {
        if (closed) return;
        ref var current = ref Turn;
        if (!aborted) current.Context.ScheduleAfter(duration, DeadlineTimer);
    }

    public void ClearDeadline()
    {
        if (!closed) Turn.Context.CancelTimer(DeadlineTimer);
    }

    /// <summary>Discard unsent output and close at once. Pending operations finish as closed.</summary>
    public void Abort()
    {
        if (!closed) AbortTurn(ref Turn.Context);
    }

    void AbortTurn(ref ConnectionContext c)
    {
        aborted = true;
        unsent = default;
        c.Abort();
    }

    internal unsafe void Run(ref ConnectionContext context, TurnKind kind, ReadOnlySpan<byte> input = default, int timerId = 0)
    {
        // Nothing to unwind if the server stopped before the first turn.
        if (kind == TurnKind.Close && !opened) { closed = true; return; }

        var current = new ConnectionTurn { Context = context, Input = input };
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(scheduler);
        turn = &current;
        turnThread = Environment.CurrentManagedThreadId;
        try
        {
            switch (kind)
            {
                case TurnKind.Open:
                    opened = true;
                    Id = context.Id;
                    scheduler.Attach(context.GetWaker());
                    Start();
                    break;
                case TurnKind.Read:
                    if (read.Waiting && input.Length > examined) read.Complete(true);
                    break;
                case TurnKind.Writable:
                    if (!unsent.IsEmpty) Submit(ref current.Context, unsent);
                    else if (write.Waiting) write.Complete(true);
                    break;
                case TurnKind.Timer:
                    if (timerId == DeadlineTimer) AbortTurn(ref current.Context);
                    else if (delay is { Waiting: true }) delay.Complete(true);
                    break;
                case TurnKind.Wake:
                    scheduler.Drain();
                    break;
                case TurnKind.Close:
                    Close();
                    break;
            }
            Settle();
            if (error is { } fault)
            {
                // Rill records the fault and closes this connection.
                error = null;
                ExceptionDispatchInfo.Throw(fault);
            }
            if (kind != TurnKind.Close) Publish(ref current.Context);
        }
        finally
        {
            turnThread = 0;
            turn = null;
            SynchronizationContext.SetSynchronizationContext(previous);
            if (kind == TurnKind.Close) scheduler.Detach();
        }
    }

    // Tell the protocol what the handler is now waiting for.
    void Publish(ref ConnectionContext c)
    {
        if (aborted) return;
        if (finished)
        {
            // Close cancels timers. Flush first so a deadline still covers a stalled peer.
            if (c.CanWrite) c.Close();
            else c.PauseReads();
        }
        // Without a pending read, returning from OnRead would ask Rill for more input
        // and eventually overflow the buffer. Stop reading until the handler asks.
        else if (read.Waiting && c.CanWrite) c.ResumeReads();
        else c.PauseReads();
    }

    void Close()
    {
        closed = true;
        Interlocked.MemoryBarrier();
        unsent = default;
        try { Volatile.Read(ref closing)?.Cancel(); }
        finally
        {
            if (write.Waiting) write.Fail(new ConnectionClosedException());
            if (delay is { Waiting: true }) delay.Complete(true);
            if (read.Waiting) read.Complete(false);
        }
    }

    void Start()
    {
        try { running = handler(this) ?? throw new InvalidOperationException("The handler returned no task."); }
        // A handler that is not an async method can throw before it returns a task.
        catch (Exception ex) { error = ex; finished = true; }
    }

    // Called at the end of every turn. A handler suspended on one of this connection's
    // own operations can only finish in a later turn, which ends here too. Only one that
    // waits on something else, or inside a helper method, needs a continuation.
    void Settle()
    {
        if (finished) return;
        if (running!.IsCompleted) Finish();
        else if (!observed && !read.Resumes(running) && !write.Resumes(running) && delay?.Resumes(running) != true)
        {
            observed = true;
            // Captures this connection's context, so it runs in a turn while there are any.
            running.GetAwaiter().UnsafeOnCompleted(HandlerEnded);
        }
    }

    void HandlerEnded()
    {
        // In a turn, Settle does the work when the turn ends.
        if (finished || turnThread == Environment.CurrentManagedThreadId) return;
        // The connection is gone, so there is no turn to report a fault. Finish observed
        // the exception. Leave an unexpected one in a task nobody watches, which raises
        // TaskScheduler.UnobservedTaskException.
        Finish();
        if (error != null) _ = Task.FromException(error);
    }

    void Finish()
    {
        finished = true;
        if (running!.IsCompletedSuccessfully) return;
        try { running.GetAwaiter().GetResult(); }
        catch (Exception ex) when (Expected(ex)) { }
        // The end of the turn rethrows this to Rill.
        catch (Exception ex) { error = ex; }
    }

    bool Expected(Exception ex) =>
        ex is ConnectionClosedException ? closed || aborted :
        ex is OperationCanceledException canceled && closed && closing is { } source && canceled.CancellationToken == source.Token;

    // Reusable completion. Awaiting and completing both happen in turns, which never
    // overlap, so this needs none of ManualResetValueTaskSourceCore's synchronization.
    // Continuations run inline, which is where the handler's context would send them.
    sealed class Operation(AsyncConnection owner) : IValueTaskSource<bool>, IValueTaskSource
    {
        Action<object?>? continuation;
        object? state;
        Exception? error;
        short version;
        bool result;
        internal bool Waiting { get; private set; }

        short Begin()
        {
            Waiting = true;
            continuation = null;
            error = null;
            return ++version;
        }
        // An async method registers itself, and the task it returned is the same object.
        // If a runtime ever passes something else, Settle only does more work.
        internal bool Resumes(Task task) => Waiting && ReferenceEquals(state, task);

        internal ValueTask<bool> Start() => new(this, Begin());
        internal ValueTask StartVoid() => new(this, Begin());

        internal void Complete(bool value)
        {
            result = value;
            // Clear these first. The continuation usually starts the next operation.
            Waiting = false;
            var next = continuation;
            var argument = state;
            state = null;
            next?.Invoke(argument);
        }
        internal void Fail(Exception ex) { error = ex; Complete(false); }

        void Check(short token)
        {
            if (token != version) throw new InvalidOperationException("Await each ValueTask once.");
        }

        public bool GetResult(short token)
        {
            Check(token);
            if (Waiting) throw new InvalidOperationException("The operation has not completed.");
            if (error != null) ExceptionDispatchInfo.Throw(error);
            return result;
        }
        void IValueTaskSource.GetResult(short token) => GetResult(token);

        // Every await asks this before it registers. Refuse here, where the exception
        // reaches the handler, if a turn could complete the operation meanwhile.
        public ValueTaskSourceStatus GetStatus(short token)
        {
            Check(token);
            if (Waiting)
            {
                if (owner.turnThread != Environment.CurrentManagedThreadId) ThrowOutsideTurn();
                return ValueTaskSourceStatus.Pending;
            }
            return error == null ? ValueTaskSourceStatus.Succeeded : ValueTaskSourceStatus.Faulted;
        }

        public void OnCompleted(Action<object?> action, object? value, short token, ValueTaskSourceOnCompletedFlags flags)
        {
            Check(token);
            if (continuation != null) throw new InvalidOperationException("Await each ValueTask once.");
            // await flows the context itself. Only a direct OnCompleted asks for it.
            if ((flags & ValueTaskSourceOnCompletedFlags.FlowExecutionContext) != 0) action = Flow(action);
            if (!Waiting) { action(value); return; }
            state = value;
            continuation = action;
        }

        static Action<object?> Flow(Action<object?> action)
        {
            var context = ExecutionContext.Capture();
            return context == null ? action : value => ExecutionContext.Run(context, new ContextCallback(action), value);
        }
    }
}
