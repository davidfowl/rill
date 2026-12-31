using System.Diagnostics;

namespace Rill;

/// <summary>Callbacks operate on the state stored in the live connection slot.
/// State starts zeroed unless supplied at admission. One worker owns a turn.</summary>
public interface IProtocol<TState> where TState : struct
{
    static virtual void OnOpen(ref ConnectionContext connection, ref TState state) { }
    static abstract void OnRead(ref ConnectionContext connection, ref TState state, ReadOnlySpan<byte> input);
    static virtual void OnWritable(ref ConnectionContext connection, ref TState state) { }
    static virtual void OnTimer(ref ConnectionContext connection, ref TState state, int timerId) { }
    /// <summary>Runs after ConnectionWaker.Wake. Several requests can share one
    /// callback, and a callback can run without a new request.</summary>
    static virtual void OnWake(ref ConnectionContext connection, ref TState state) { }
    static virtual void OnClose(ref ConnectionContext connection, ref TState state) { }
}

/// <summary>Requests an OnWake callback for one connection lifetime. Copy it out
/// of a callback and use it from any thread. A wake after close does nothing.</summary>
public readonly struct ConnectionWaker
{
    readonly Timers? home;
    readonly long id;
    internal ConnectionWaker(Timers home, long id) { this.home = home; this.id = id; }
    public void Wake() => home?.Wake(id);
}

/// <summary>Reaches a connection from code that cannot take a ConnectionContext, such
/// as a class that runs inside a callback. Unlike the context it can be stored. Use it
/// only on the thread running one of this connection's callbacks. The runtime checks
/// that the connection is still the same one, but cannot check the thread.</summary>
public readonly struct ConnectionHandle
{
    readonly Timers? home;
    readonly long id;
    readonly bool reading;
    internal ConnectionHandle(Timers home, long id, bool reading) { this.home = home; this.id = id; this.reading = reading; }

    /// <summary>Get the context again, with what the callback that made this handle
    /// allowed. Only a handle made in OnRead can consume input.</summary>
    /// <exception cref="ObjectDisposedException">That connection has ended.</exception>
    public ConnectionContext GetContext()
    {
        if (home?.Table is not { } table) throw new InvalidOperationException("The handle is empty.");
        return new(ref table.Find(id), (int)id, home, table.MaxResponse, reading);
    }
}

// Lets a handle find its slot without knowing the protocol's types.
internal abstract class ConnectionTable
{
    internal int MaxResponse { get; init; }
    internal abstract ref Connection Find(long tag);
}

/// <summary>Borrowed for the duration of a protocol callback. Copies refer to the same slot.</summary>
public readonly ref struct ConnectionContext
{
    readonly ref Connection slot;
    readonly Timers timers;
    readonly int maxResponse;
    readonly bool reading;

    internal ConnectionContext(ref Connection slot, int id, Timers timers, int maxResponse, bool reading = false)
    {
        this.slot = ref slot;
        this.timers = timers;
        this.maxResponse = maxResponse;
        this.reading = reading;
        Id = slot.Tag(id);
    }

    /// <summary>Identifies one lifetime of a connection slot on this server.</summary>
    public long Id { get; }
    public bool CanWrite => !slot.Closing && slot.Pending.IsEmpty;
    public int PendingBytes => slot.Pending.Length;
    public bool ReadsPaused => slot.Paused;

    /// <summary>Borrow the native fd (Unix) or SOCKET (Windows) only for this callback.
    /// Never close it, change blocking mode, transfer ownership, or register another poller.
    /// Direct reads and writes bypass Rill's buffers, byte budgets and accounting.
    /// RIO sockets only support registered I/O. Cancellation can close one before OnClose.</summary>
    public nint DangerousGetSocketHandle() => slot.Fd == -1
        ? throw new ObjectDisposedException("Socket") : slot.Fd;

    /// <summary>The input of the current OnRead that is not consumed yet, or empty in
    /// other callbacks. Unlike the span it can be stored, but Rill reuses the memory,
    /// so do not read it after the callback returns.</summary>
    public ReadOnlyMemory<byte> InputMemory => reading ? new(slot.Input, slot.Start, slot.End - slot.Start) : default;

    /// <summary>Advance through the current OnRead input. Unconsumed bytes stay buffered.</summary>
    public void Consume(int count)
    {
        if (!reading) throw new InvalidOperationException("Consume is only valid in OnRead.");
        if ((uint)count > (uint)(slot.End - slot.Start)) throw new ArgumentOutOfRangeException(nameof(count));
        slot.Start += count;
    }

    /// <summary>Borrow a single buffer until OnWritable or OnClose. Returns false if busy or closing.</summary>
    public bool TryWrite(ReadOnlyMemory<byte> data)
    {
        if (data.IsEmpty || data.Length > maxResponse) throw new ArgumentOutOfRangeException(nameof(data));
        if (!CanWrite) return false;
        slot.Pending.Set(data);
        return true;
    }

    public void Write(ReadOnlyMemory<byte> data)
    {
        if (!TryWrite(data)) throw new InvalidOperationException("The connection is closing or has pending output.");
    }

    /// <summary>Borrow an array range directly until OnWritable or OnClose.
    /// The caller must keep the bytes unchanged throughout the borrow.</summary>
    public void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        CheckRange(buffer.Length, offset, count);
        slot.Pending.Set(buffer, offset, count);
    }

    /// <summary>Submit a borrowed range of an immutable snapshot. The same
    /// output limits, turn budgets and OnWritable contract apply.</summary>
    public void WriteShared(SharedPayload payload, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(payload);
        CheckRange(payload.Length, offset, count);
        slot.Pending.Set(payload, offset, count);
    }

    void CheckRange(int length, int offset, int count)
    {
        if ((uint)offset >= (uint)length) throw new ArgumentOutOfRangeException(nameof(offset));
        if (count <= 0 || count > maxResponse || count > length - offset)
            throw new ArgumentOutOfRangeException(nameof(count));
        if (!CanWrite) throw new InvalidOperationException("The connection is closing or has pending output.");
    }

    public void PauseReads() => slot.Paused = true;
    public void ResumeReads() => slot.Paused = false;
    /// <summary>Get a handle that can outlive this callback and request OnWake.</summary>
    public ConnectionWaker GetWaker() => new(timers, Id);
    /// <summary>Create the object that sends on this connection from any thread. Create at
    /// most one, in OnOpen.</summary>
    /// <param name="maxPendingBytes">Senders are asked to wait above this.</param>
    /// <param name="sendFromCaller">Let a sender write to the socket on its own thread when
    /// nothing else is waiting, which saves a switch to the worker. Those bytes are not in
    /// Statistics.WrittenBytes. Completion backends always use the worker.</param>
    public ConnectionOutput CreateOutput(int maxPendingBytes = 64 * 1024, bool sendFromCaller = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPendingBytes);
        return new(GetWaker(), DangerousGetSocketHandle(), maxPendingBytes, maxResponse, sendFromCaller && timers.CallerCanSend);
    }
    /// <summary>Get a handle that a class can store and use during callbacks.</summary>
    public ConnectionHandle GetHandle() => new(timers, Id, reading);
    public void Yield() => slot.Yielding = true;

    /// <summary>Flush any pending write, then close gracefully. The peer sees
    /// the end of the stream at once. The server discards further input until
    /// the peer closes too or Options.LingerMs passes, so unread input cannot
    /// turn the close into a reset that destroys the reply.</summary>
    public void Close() => slot.Closing = true;

    /// <summary>Discard pending output and close at once.</summary>
    public void Abort()
    {
        slot.Pending = default;
        slot.Closing = true;
        slot.Abortive = true;
    }

    /// <summary>Replace any outstanding timer of the same ID on this connection.</summary>
    public void ScheduleAfter(TimeSpan delay, int timerId)
    {
        long delta = DelayTicks(delay, Stopwatch.Frequency);
        ScheduleAt(checked(Stopwatch.GetTimestamp() + delta), timerId);
    }

    internal static long DelayTicks(TimeSpan delay, long frequency)
    {
        if (delay < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(delay));
        // Exact scale factors for 100 ns and nanosecond clocks. Other
        // frequencies round up so a short delay never becomes an early timer.
        if (frequency == TimeSpan.TicksPerSecond) return delay.Ticks;
        if (frequency == 1_000_000_000) return checked(delay.Ticks * 100);
        return checked((long)(((Int128)delay.Ticks * frequency +
            TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond));
    }

    /// <summary>Set a one-shot deadline in absolute Stopwatch timestamp units.</summary>
    public void ScheduleAt(long timestamp, int timerId)
    {
        if (slot.Closing) throw new InvalidOperationException("The connection is closing.");
        timers.Schedule(ref slot.TimerHead, Id, timestamp, timerId);
    }

    /// <summary>Cancel the current registration for this ID, even if already due.
    /// Returns false if absent or already claimed for dispatch.</summary>
    public bool CancelTimer(int timerId) => timers.CancelBound(ref slot.TimerHead, timerId);
}
