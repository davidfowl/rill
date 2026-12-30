namespace Rill.Async;

// Brings continuations of foreign awaits (Task.Delay, a database call) back to the
// connection. While it is open they run in its turns. After it closes there are no
// more turns, so the rest of the handler runs on the thread pool, still one at a time.
internal sealed class ConnectionScheduler : SynchronizationContext
{
    readonly Lock gate = new();
    readonly Queue<(SendOrPostCallback Callback, object? State)> queue = new();
    ConnectionWaker waker;
    bool scheduled, detached;

    internal void Attach(ConnectionWaker value) => waker = value;

    public override void Post(SendOrPostCallback callback, object? state)
    {
        bool pool;
        lock (gate)
        {
            queue.Enqueue((callback, state));
            if (scheduled) return;
            scheduled = true;
            pool = detached;
        }
        if (pool) ThreadPool.UnsafeQueueUserWorkItem(static s => s.DrainDetached(), this, preferLocal: false);
        else waker.Wake();
    }

    public override void Send(SendOrPostCallback callback, object? state) =>
        throw new NotSupportedException("Blocking on a connection turn can deadlock its worker.");

    public override SynchronizationContext CreateCopy() => this;

    // Only run what was queued on entry. A callback that posts again, such as
    // Task.Yield, waits for another turn so other connections make progress.
    internal void Drain()
    {
        int count;
        lock (gate)
        {
            if (!scheduled) return; // Wakes can be spurious.
            count = queue.Count;
        }
        try
        {
            while (count-- > 0)
            {
                (SendOrPostCallback Callback, object? State) item;
                lock (gate) item = queue.Dequeue();
                item.Callback(item.State);
            }
        }
        finally
        {
            bool more;
            lock (gate) more = scheduled = queue.Count != 0;
            if (more) waker.Wake();
        }
    }

    // Called at the end of the close turn. Nothing queued can run in a turn again.
    internal void Detach()
    {
        lock (gate)
        {
            detached = true;
            scheduled = queue.Count != 0;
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
                lock (gate)
                {
                    if (!queue.TryDequeue(out item)) { scheduled = false; return; }
                }
                item.Callback(item.State);
            }
        }
        finally { SetSynchronizationContext(previous); }
    }
}
