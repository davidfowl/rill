using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Rill;

/// <summary>Callbacks operate on the state stored in the live connection slot.
/// State starts zeroed unless supplied at admission. One worker owns a turn.</summary>
public interface IProtocol<TState> where TState : struct
{
    static virtual void OnOpen(ref ConnectionContext connection, ref TState state) { }
    static abstract void OnRead(ref ConnectionContext connection, ref TState state, ReadOnlySpan<byte> input);
    static virtual void OnWritable(ref ConnectionContext connection, ref TState state) { }
    static virtual void OnTimer(ref ConnectionContext connection, ref TState state, int timerId) { }
    static virtual void OnClose(ref ConnectionContext connection, ref TState state) { }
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
    /// Direct reads and writes bypass Rill's buffers, byte budgets and accounting.</summary>
    public nint DangerousGetSocketHandle() => slot.Fd;

    /// <summary>Advance through the current OnRead input. Unconsumed bytes stay buffered.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Consume(int count)
    {
        if (!reading) ThrowNotReading();
        if ((uint)count > (uint)(slot.End - slot.Start)) ThrowRange(nameof(count));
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
        if (!TryWrite(data)) ThrowBusy();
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void CheckRange(int length, int offset, int count)
    {
        if ((uint)offset >= (uint)length) ThrowRange(nameof(offset));
        if (count <= 0 || count > maxResponse || count > length - offset) ThrowRange(nameof(count));
        if (!CanWrite) ThrowBusy();
    }

    // Keep exception construction out of specialized protocol callbacks.
    static void ThrowRange(string name) => throw new ArgumentOutOfRangeException(name);
    static void ThrowNotReading() => throw new InvalidOperationException("Consume is only valid in OnRead.");
    static void ThrowBusy() => throw new InvalidOperationException("The connection is closing or has pending output.");

    public void PauseReads() => slot.Paused = true;
    public void ResumeReads() => slot.Paused = false;
    public void Yield() => slot.Yielding = true;

    /// <summary>Flush any pending write and then close.</summary>
    public void Close() => slot.Closing = true;

    /// <summary>Discard pending output and close.</summary>
    public void Abort()
    {
        slot.Pending = default;
        slot.Closing = true;
    }

    /// <summary>Replace any outstanding timer of the same ID on this connection.</summary>
    public void ScheduleAfter(TimeSpan delay, int timerId)
    {
        long delta = DelayTicks(delay, Stopwatch.Frequency);
        ScheduleAt(checked(Stopwatch.GetTimestamp() + delta), timerId);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static long DelayTicks(TimeSpan delay, long frequency)
    {
        if (delay < TimeSpan.Zero) ThrowRange(nameof(delay));
        // Exact scale factors for 100 ns and nanosecond clocks. Other
        // frequencies round up so a short delay never becomes an early timer.
        if (frequency == TimeSpan.TicksPerSecond) return delay.Ticks;
        if (frequency == 1_000_000_000) return checked(delay.Ticks * 100);
        return Scale(delay.Ticks, frequency);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static long Scale(long ticks, long frequency) =>
        checked((long)(((Int128)ticks * frequency + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond));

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
