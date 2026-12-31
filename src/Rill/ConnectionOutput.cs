using System.Buffers;

namespace Rill;

/// <summary>Sends on a connection from any thread. Get one from
/// ConnectionContext.CreateOutput. Bytes are copied, leave in the order they were sent, and
/// share a write with others that are waiting.
///
/// Call Flush from OnWake and OnWritable, and Close from OnClose. Use ConnectionContext.Write
/// only before the first Flush, for example for a handshake.</summary>
public sealed class ConnectionOutput
{
    // Only the owner writes to the socket. Everyone else adds to queued.
    enum Owner : byte { None, Worker, Sender }

    readonly Lock gate = new(); // Never held during a system call.
    readonly ConnectionWaker waker;
    readonly nint socket;
    readonly int limit, maxWrite;
    readonly bool direct;

    // Under the gate.
    byte[]? queued;
    int queuedLength;
    int pending; // Bytes accepted and not yet written to the socket.
    Owner owner = Owner.Worker; // Until the first Flush, so that a handshake goes first.
    bool completed, aborted, closed;
    TaskCompletionSource<bool>? drained; // Shared by every sender that has to wait.

    // The owner's.
    byte[]? sending;
    int start, end;
    int writing; // The part that Rill has borrowed.

    internal ConnectionOutput(ConnectionWaker waker, nint socket, int limit, int maxWrite, bool direct)
    {
        this.waker = waker;
        this.socket = socket;
        this.limit = limit;
        this.maxWrite = maxWrite;
        this.direct = direct;
    }

    /// <summary>Bytes accepted and not yet written to the socket.</summary>
    public int PendingBytes => Volatile.Read(ref pending);

    /// <summary>Queue a copy of the bytes. An open connection always accepts them. The result
    /// completes at once, unless the pending bytes have passed the limit. Then it completes
    /// when half of that is left, so await it before sending more. It is false if the
    /// connection has closed. True does not mean that the peer received the bytes.</summary>
    /// <param name="data">Copied before this returns.</param>
    /// <param name="more">The caller expects to send again soon. The worker then does the
    /// write, which leaves time for more to join it. Nothing is held back.</param>
    public ValueTask<bool> SendAsync(ReadOnlySpan<byte> data, bool more = false) => SendAsync(data, [], more);

    /// <summary>Send two parts as one, such as a header and a body.</summary>
    public ValueTask<bool> SendAsync(ReadOnlySpan<byte> head, ReadOnlySpan<byte> body, bool more = false)
    {
        bool mine;
        lock (gate)
        {
            if (closed || completed) return default;
            if (head.Length + body.Length == 0) return new(true);
            Append(head);
            Append(body);
            pending += head.Length + body.Length;
            // An owner looks at queued again before it lets go.
            if (owner != Owner.None) return Accepted();
            mine = direct && !more;
            owner = mine ? Owner.Sender : Owner.Worker;
            if (mine) TakeQueued();
        }
        if (mine && WriteNow()) return new(true);
        waker.Wake();
        lock (gate) return closed ? default : Accepted();
    }

    ValueTask<bool> Accepted() => pending <= limit ? new(true)
        : new((drained ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task);

    // On the sender's thread. One call, which cannot block. False if the worker has to go on.
    bool WriteNow()
    {
        int sent = Native.Write(socket, sending.AsSpan(start, end - start));
        lock (gate)
        {
            if (sent > 0) Advance(sent);
            // The worker sends the rest, and it is the one to notice an error.
            bool done = sending == null && queuedLength == 0 && !completed;
            owner = done || closed ? Owner.None : Owner.Worker;
            return done || closed;
        }
    }

    /// <summary>Close the connection gracefully once everything has been sent.</summary>
    public void Complete()
    {
        lock (gate)
        {
            if (closed || completed) return;
            completed = true;
            if (owner != Owner.None) return;
            owner = Owner.Worker;
        }
        waker.Wake();
    }

    /// <summary>Drop the connection and anything that has not been sent.</summary>
    public void Abort()
    {
        Volatile.Write(ref aborted, true);
        waker.Wake();
    }

    /// <summary>Send what is waiting. Call this from OnWake and OnWritable. It does nothing if
    /// there is nothing to do.</summary>
    public void Flush(ref ConnectionContext c)
    {
        if (Volatile.Read(ref aborted)) { c.Abort(); return; }
        if (!c.CanWrite) return; // OnWritable follows.
        TaskCompletionSource<bool>? resume = null;
        bool close = false;
        lock (gate)
        {
            if (owner != Owner.Worker) return;
            if (writing != 0) Advance(writing);
            writing = 0;
            if (sending == null) TakeQueued();
            if (sending != null) writing = Math.Min(maxWrite, end - start);
            else if (completed) close = true;
            else owner = Owner.None;
            if (drained != null && pending <= limit / 2) (resume, drained) = (drained, null);
        }
        if (writing != 0) c.Write(sending!, start, writing);
        else if (close) c.Close();
        resume?.SetResult(true);
    }

    /// <summary>Call this from OnClose. Later sends do nothing and return false. It waits for a
    /// send that is in progress on another thread.</summary>
    public void Close()
    {
        lock (gate) closed = true;
        // Rill closes the socket next, and its number can then belong to another connection.
        var spin = new SpinWait();
        while (true)
        {
            lock (gate) if (owner != Owner.Sender) break;
            spin.SpinOnce();
        }
        Return(ref queued);
        Return(ref sending);
        pending = 0;
        drained?.SetResult(false);
        drained = null;
    }

    void Append(ReadOnlySpan<byte> data)
    {
        if (queued == null || queued.Length - queuedLength < data.Length)
        {
            var bigger = ArrayPool<byte>.Shared.Rent(Math.Max(256, checked(queuedLength + Math.Max(queuedLength, data.Length))));
            queued.AsSpan(0, queuedLength).CopyTo(bigger);
            Return(ref queued);
            queued = bigger;
        }
        data.CopyTo(queued.AsSpan(queuedLength));
        queuedLength += data.Length;
    }

    void TakeQueued()
    {
        if (queuedLength == 0) return;
        (sending, start, end) = (queued, 0, queuedLength);
        (queued, queuedLength) = (null, 0);
    }

    void Advance(int count)
    {
        start += count;
        pending -= count;
        if (start == end) Return(ref sending);
    }

    static void Return(ref byte[]? array)
    {
        if (array != null) ArrayPool<byte>.Shared.Return(array);
        array = null;
    }
}
