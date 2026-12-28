using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rill;

// The scheduler owns turn order, timers, generations and publication.
// This adapter only maps the outstanding slots to a worker's RIO queues.
internal sealed class RioPoll : CompletionPoller
{
    struct Session
    {
        internal nint Queue;
        internal RioQueue.Slice Read, Write;
        internal bool Closed;
    }

    readonly RioQueue queue;
    readonly Dictionary<int, Session> sessions = [];
    readonly Queue<ulong> failed = new();
    RioQueue.Slice staged;
    readonly RioQueue.Result[] records = new RioQueue.Result[Options.MaxEventsPerPoll];
    // Diagnostic totals for the process. A socket closed while a request is
    // outstanding, and one closed with nothing outstanding.
    internal static long ClosedWithReceive, ClosedWithSend, ClosedIdle;
    // Sockets waiting for their deferred close. Each still owns a request
    // queue, so the completion queue is sized for this many extra sockets.
    // Beyond the bound the oldest closes early.
    internal const int MaxLingering = 1024;
    readonly Queue<(nint Fd, long Due)> lingering = new(MaxLingering + 1);
    readonly long closeDelayMs;

    // Returns microseconds until the oldest lingering socket is due, or -1.
    long Reap(bool all)
    {
        long now = Stopwatch.GetTimestamp();
        while (lingering.TryPeek(out var next))
        {
            if (!all && next.Due > now && lingering.Count <= MaxLingering)
                return (next.Due - now) * 1_000_000 / Stopwatch.Frequency + 1;
            lingering.Dequeue();
            Native.Close(next.Fd);
        }
        return -1;
    }
    internal long Completed { get; private set; }
    internal long Batches { get; private set; }
    internal RioQueue Queue => queue;

    internal RioPoll(CompletionPool pool, int capacity, int receiveBytes = CompletionPool.InlineBytes,
        int bulkBytes = 0, int warmSends = 0, int closeDelayMs = 0) : base(pool, postOnly: true)
    {
        this.closeDelayMs = closeDelayMs;
        queue = new(capacity + (closeDelayMs > 0 ? MaxLingering : 0), receiveBytes, bulkBytes);
        if (warmSends == 0) return;
        try
        {
            queue.Warm(warmSends);
            sessions.EnsureCapacity(warmSends);
        }
        catch { queue.Dispose(); throw; }
    }

    // The completion cells carry no read payload. A result stays in the
    // socket's registered range until the protocol has taken all of it. No
    // receive is posted over unread bytes, because Start requires an idle cell.
    protected override int ReadCapacity(int inline) => queue.ReceiveBytes;
    protected override ReadOnlySpan<byte> Input(int id, ReadOnlySpan<byte> inline) =>
        CollectionsMarshal.GetValueRefOrNullRef(sessions, id).Read.Data;

    static int Id(ulong token) => (int)(token & int.MaxValue);
    static bool WriteBit(ulong token) => (token & (1UL << 31)) != 0;

    // Balanced has one issuer. PrepareWrite and publication run in the
    // same turn. If publication yields to a timer, the range is still
    // unsubmitted and the next turn stages its own bytes before posting.
    internal int Stage(ReadOnlySpan<byte> source)
    {
        // Rent the larger registration only when one page cannot hold the output.
        if (staged.Capacity == 0)
            staged = queue.BulkBytes != 0 && source.Length > Environment.SystemPageSize ? queue.RentBulk() : queue.Rent(true);
        int length = Math.Min(source.Length, staged.Capacity);
        source[..length].CopyTo(staged.Data);
        return length;
    }

    protected override void Submit(nint fd, bool first, ulong token, CompletionKind kind, nint address, int length)
    {
        if (kind is not (CompletionKind.Send or CompletionKind.Receive))
            throw new NotSupportedException("RIO requires a buffered request");
        int id = Id(token);
        if (first) sessions.Add(id, new() { Queue = queue.Attach(fd, (ulong)id) });
        ref var session = ref CollectionsMarshal.GetValueRefOrNullRef(sessions, id);
        bool write = WriteBit(token);
        ref var slice = ref (write ? ref session.Write : ref session.Read);
        if (write)
        {
            slice = staged;
            staged = default;
        }
        else if (slice.Capacity == 0) slice = queue.Rent(false); // kept until Detach
        // A rejected submission owes no kernel packet. Keep it in the same
        // retirement protocol so the error closes just the affected socket.
        if (queue.Post(session.Queue, write, slice, 0, length, token) != 0) failed.Enqueue(token);
    }

    public override void Dispose()
    {
        Reap(true);
        if (Outstanding == 0) queue.Dispose();
    }

    internal override void Wake() => queue.Wake();

    protected override void Cancel(nint fd, ulong token, nint address)
    {
        // Closing a RIO socket cancels both directions. The original targets
        // still own their respective registrations until dequeue.
        ref var session = ref CollectionsMarshal.GetValueRefOrNullRef(sessions, Id(token));
        if (WriteBit(token)) Interlocked.Increment(ref ClosedWithSend); else Interlocked.Increment(ref ClosedWithReceive);
        if (session.Closed) return;
        session.Closed = true;
        Native.Close(fd);
    }

    internal bool WasClosed(int id) => sessions.TryGetValue(id, out var session) && session.Closed;

    internal void Detach(int id, nint fd, bool stopping)
    {
        if (fd != -1)
        {
            Interlocked.Increment(ref ClosedIdle);
            if (closeDelayMs > 0 && !stopping)
            {
                // closesocket straight after the last RIOSend completes resets
                // about one connection in ten thousand on loopback, even with
                // nothing outstanding. Send FIN now and release the handle later.
                Native.shutdown(fd, 1);
                lingering.Enqueue((fd, Stopwatch.GetTimestamp() + closeDelayMs * Stopwatch.Frequency / 1000));
            }
            else Native.Close(fd);
        }
        // Stop closes every socket before Drain. Retain the slice lookup
        // through that final drain, even though live slots are already gone.
        if (stopping || !sessions.Remove(id, out var session)) return;
        // Both targets have retired. Free the receive range for the next socket.
        if (session.Read.Capacity != 0) queue.Return(false, session.Read);
    }

    long Finish(ulong token, int bytes)
    {
        int id = Id(token);
        ref var session = ref CollectionsMarshal.GetValueRefOrNullRef(sessions, id);
        bool write = WriteBit(token);
        if (write)
        {
            queue.Return(true, session.Write);
            session.Write = default;
        }
        return Complete(token, bytes);
    }

    protected override int Receive(Span<long> output, int timeoutUs)
    {
        int n = 0;
        while (n < output.Length && failed.TryDequeue(out ulong token)) output[n++] = Finish(token, -1);
        if (n != 0) return n;
        long due = Reap(false);
        if (due >= 0 && (timeoutUs < 0 || due < timeoutUs)) timeoutUs = (int)due;
        n = queue.Wait(records.AsSpan(0, output.Length), Ms(timeoutUs), Outstanding != 0);
        if (n != 0) Batches++;
        Completed += n;
        for (int i = 0; i < n; i++)
        {
            ref var record = ref records[i];
            if (record.Socket != (ulong)Id(record.Request) || !sessions.ContainsKey(Id(record.Request)))
                throw new IOException("Unexpected RIO socket identity");
            output[i] = Finish(record.Request, record.Status == 0 ? checked((int)record.Bytes) : -1);
        }
        return n;
    }
}
