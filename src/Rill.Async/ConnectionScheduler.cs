namespace Rill.Async;

// Brings continuations of foreign awaits (Task.Delay, a database call) back to the
// connection. While it is open they run in its turns. After it closes there are no
// more turns, so the rest of the handler runs on the thread pool, still one at a time.
internal sealed class ConnectionScheduler : SynchronizationContext
{
    // Locks this object, which nothing outside this file locks, instead of allocating
    // another. Usually one continuation is queued at a time. Only more need a queue.
    SendOrPostCallback? first;
    object? firstState;
    Queue<(SendOrPostCallback Callback, object? State)>? more;
    int count;
    ConnectionWaker waker;
    bool scheduled, detached;

    // Something was queued in the current turn, and nothing has asked for another.
    internal bool Posted { get; private set; }

    internal void Attach(ConnectionWaker value) => waker = value;

    public override void Post(SendOrPostCallback callback, object? state)
    {
        bool pool;
        lock (this)
        {
            Enqueue(callback, state);
            if (scheduled) return;
            scheduled = true;
            pool = detached;
            // A library between the handler and the connection can complete its own
            // ValueTask by posting to this context, even in a turn. The end of the turn
            // runs that, which saves a wake and another turn for every such await.
            if (!pool && Current == this) { Posted = true; return; }
        }
        if (pool) ThreadPool.UnsafeQueueUserWorkItem(static s => s.DrainDetached(), this, preferLocal: false);
        else waker.Wake();
    }

    // The slot holds the oldest item. It is only filled when nothing else is queued.
    void Enqueue(SendOrPostCallback callback, object? state)
    {
        if (count++ == 0) (first, firstState) = (callback, state);
        else (more ??= new()).Enqueue((callback, state));
    }

    bool TryDequeue(out (SendOrPostCallback Callback, object? State) item)
    {
        if (count == 0) { item = default; return false; }
        count--;
        if (first == null) { item = more!.Dequeue(); return true; }
        item = (first, firstState);
        first = null;
        firstState = null;
        return true;
    }

    public override void Send(SendOrPostCallback callback, object? state) =>
        throw new NotSupportedException("Blocking on a connection turn can deadlock its worker.");

    public override SynchronizationContext CreateCopy() => this;

    // Only run what was queued on entry. A callback that posts again, such as
    // Task.Yield, waits for another turn so other connections make progress.
    // Unless this is the last drain in the turn, the next one picks that up.
    internal void Drain(bool last)
    {
        int batch;
        Posted = false;
        lock (this)
        {
            if (!scheduled) return; // Wakes can be spurious.
            batch = count;
        }
        try
        {
            while (batch-- > 0)
            {
                (SendOrPostCallback Callback, object? State) item;
                lock (this) TryDequeue(out item);
                item.Callback(item.State);
            }
        }
        finally
        {
            bool again;
            lock (this) again = scheduled = count != 0;
            if (again && !last) Posted = true;
            else if (again) waker.Wake();
        }
    }

    // Called at the end of the close turn. Nothing queued can run in a turn again.
    internal void Detach()
    {
        lock (this)
        {
            detached = true;
            scheduled = count != 0;
            if (!scheduled) return;
        }
        ThreadPool.UnsafeQueueUserWorkItem(static s => s.DrainDetached(), this, preferLocal: false);
    }

    void DrainDetached()
    {
        var previous = Current;
        SetSynchronizationContext(this);
        try
        {
            while (true)
            {
                (SendOrPostCallback Callback, object? State) item;
                lock (this)
                {
                    if (!TryDequeue(out item)) { scheduled = false; return; }
                }
                item.Callback(item.State);
            }
        }
        finally { SetSynchronizationContext(previous); }
    }
}
