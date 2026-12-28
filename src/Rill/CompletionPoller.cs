using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rill;

internal enum CompletionKind : byte { Receive, Send, PollWrite, PollRead }

// One page per 64 global slots, allocated on first use. Read and write
// pages are independent. Idle connections ordinarily need only a read.
// A thief submits to the home port using the same slot and same address.
internal sealed class CompletionPool(int capacity, bool zeroByteReads = false, bool externalWrites = false) : IDisposable
{
    const int PageShift = 6, PageSize = 1 << PageShift;
    internal const int InlineBytes = 64;
    internal const int OverlappedBytes = 4 * sizeof(ulong);
    internal static readonly int DataOffset = Unsafe.SizeOf<Cell>();

    [StructLayout(LayoutKind.Sequential)]
    internal struct Cell
    {
        // IOCP consumes the first 32 bytes as OVERLAPPED and returns
        // its address. Neither backend is allowed to retain a span.
        internal InlineArray4<ulong> Overlapped;
        internal ulong Token;
        internal long Tag;
        internal int State, Result, Offset, Length;
        internal CompletionKind Kind;
    }

    // The header starts at an aligned address. Only buffered operations
    // have a payload following it. A notification has an empty data span.
    internal readonly ref struct Slot(Span<byte> storage)
    {
        readonly Span<byte> bytes = storage;
        internal bool IsEmpty => bytes.IsEmpty;
        internal ref Cell Header => ref MemoryMarshal.AsRef<Cell>(bytes);
        internal Span<byte> Data => bytes[DataOffset..];
    }

    sealed class Page
    {
        // Isolate long-lived pins from the compacting heaps. The handle
        // also keeps the page alive if native retirement itself fails.
        readonly byte[] cells;
        readonly int stride;
        internal GCHandle Pin;
        internal readonly nint Address;
        internal Page(int payloadBytes)
        {
            stride = DataOffset + payloadBytes;
            cells = GC.AllocateArray<byte>(PageSize * stride, pinned: true);
            Pin = GCHandle.Alloc(cells, GCHandleType.Pinned);
            Address = Pin.AddrOfPinnedObject();
        }
        internal Slot At(int index, out nint data)
        {
            int offset = index * stride;
            data = Address + offset + DataOffset;
            return new(cells.AsSpan(offset, stride));
        }
    }

    readonly Page?[] reads = new Page[1 + (capacity - 1) / PageSize];
    readonly Page?[] writes = new Page[1 + (capacity - 1) / PageSize];

    static Page Get(Page?[] pages, int index, int payloadBytes)
    {
        lock (pages)
        {
            if (pages[index] is { } previous) return previous;
            var page = new Page(payloadBytes);
            Volatile.Write(ref pages[index], page);
            return page;
        }
    }

    internal Slot At(int id, bool write, out nint data)
    {
        var pages = write ? writes : reads;
        int index = (id - 1) >> PageShift, slot = (id - 1) & (PageSize - 1);
        var page = Volatile.Read(ref pages[index]) ?? Get(pages, index, (write ? externalWrites : zeroByteReads) ? 0 : InlineBytes);
        return page.At(slot, out data);
    }

    internal Slot Find(int id, bool write)
    {
        var pages = write ? writes : reads;
        var page = Volatile.Read(ref pages[(id - 1) >> PageShift]);
        return page == null ? default : page.At((id - 1) & (PageSize - 1), out _);
    }

    public void Dispose()
    {
        foreach (var pages in new[] { reads, writes })
            foreach (var page in pages)
                if (page != null && page.Pin.IsAllocated) page.Pin.Free();
    }
}

// One specific operation owns an inline range until its target packet.
// A timer may run with a pending receive. An independent write can make
// progress without canceling that receive or disturbing its sequence.
internal abstract class CompletionPoller(CompletionPool pool, bool postOnly = false) : Poller
{
    const int Idle = 0, Posted = 1, Canceling = 2, Ready = 3;
    const uint WriteBit = 1u << 31;
    protected const int Retry = -2;
    internal const int Waiting = -4, Failed = -3;
    int outstanding;
    internal int Outstanding => Volatile.Read(ref outstanding);

    protected abstract void Submit(nint fd, bool first, ulong token, CompletionKind kind, nint address, int length);
    protected abstract void Cancel(nint fd, ulong token, nint address);
    protected abstract int Receive(Span<long> output, int timeoutUs);
    // A backend may keep received bytes outside the completion cell.
    protected virtual int ReadCapacity(int inline) => inline;
    protected virtual ReadOnlySpan<byte> Input(int id, ReadOnlySpan<byte> inline) => inline;
    internal sealed override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch) => Receive(output, timeoutUs);
    internal sealed override void Arm(nint fd, bool write, bool first, long key) =>
        throw new NotSupportedException("A completion needs a connection and a buffer range.");

    // A custom MemoryManager can run arbitrary user code in GetSpan.
    // Copy under the service turn's exception boundary, outside the home
    // gate. A pending or completed send already owns its staging bytes.
    internal void PrepareWrite(int id, ref Connection c)
    {
        var slot = pool.At(id, true, out _);
        ref var op = ref slot.Header;
        if (Volatile.Read(ref op.State) != Idle) return;
        op.Kind = c.Pending.IsFile ? CompletionKind.PollWrite : CompletionKind.Send;
        if (this is RioPoll rio)
        {
            op.Length = rio.Stage(c.Pending.Span);
            return;
        }
        op.Length = c.Pending.IsFile ? 0 : Math.Min(c.Pending.Length, CompletionPool.InlineBytes);
        if (op.Length > 0) c.Pending.Span[..op.Length].CopyTo(slot.Data);
    }

    // Called under the home publication gate when stealing is enabled.
    // A packet can race with a timer turn, including during Submit itself.
    internal bool Start(int id, ref Connection c, bool write, int maxInput)
    {
        var slot = pool.At(id, write, out nint address);
        ref var op = ref slot.Header;
        int state = Volatile.Read(ref op.State);
        if (state != Idle) return state == Ready;
        op.Overlapped = default;
        op.Tag = c.Tag(id);
        op.Token = (((op.Token >> 32) + 1) & int.MaxValue) << 32 | (uint)id | (write ? WriteBit : 0);
        op.Offset = 0;
        if (!write)
        {
            int available = maxInput - (c.End - c.Start);
            if (available <= 0) throw new InvalidOperationException("No space for an asynchronous read");
            int capacity = ReadCapacity(slot.Data.Length);
            op.Kind = capacity == 0 ? CompletionKind.PollRead : CompletionKind.Receive;
            op.Length = Math.Min(available, capacity);
        }
        Interlocked.Increment(ref outstanding);
        Volatile.Write(ref op.State, Posted);
        try { Submit(c.Fd, !c.Registered, op.Token, op.Kind, address, op.Length); }
        catch
        {
            // A failed submit must not owe a target packet.
            Volatile.Write(ref op.State, Idle);
            Interlocked.Decrement(ref outstanding);
            throw;
        }
        c.Registered = true;
        return false;
    }

    protected long Complete(ulong token, int result)
    {
        int id = (int)(token & int.MaxValue);
        ref var op = ref pool.Find(id, (token & WriteBit) != 0).Header;
        if (Volatile.Read(ref op.State) is not (Posted or Canceling) || op.Token != token)
            throw new IOException("Unexpected completion token");
        if (op.Kind == CompletionKind.PollWrite && result > 0) result = Retry;
        // A notification completes with zero for both data and FIN. Only
        // a subsequent real recv can distinguish them (or would-block).
        if (op.Kind == CompletionKind.PollRead && result == 0) result = Retry;
        if (result > op.Length) throw new IOException("Completion exceeded submitted range");
        long tag = op.Tag;
        op.Result = result;
        // A stolen turn may consume the result as soon as this is visible.
        Volatile.Write(ref op.State, Ready);
        Interlocked.Decrement(ref outstanding);
        return tag;
    }

    // Consume staged bytes once, even if the next turn has a smaller
    // budget or the end of the current pooled array cuts through a frame.
    int Transfer(int id, bool write, Span<byte> destination = default)
    {
        var slot = pool.Find(id, write);
        if (slot.IsEmpty) return Retry;
        ref var op = ref slot.Header;
        int state = Volatile.Read(ref op.State);
        if (state == Idle) return Retry;
        if (state != Ready) return Waiting;
        int result = op.Result;
        if (result > 0 && !write)
        {
            int n = Math.Min(destination.Length, result - op.Offset);
            Input(id, slot.Data).Slice(op.Offset, n).CopyTo(destination);
            op.Offset += n;
            if (op.Offset < result) return n;
            result = n;
        }
        Volatile.Write(ref op.State, Idle);
        return result == -1 ? Failed : result;
    }

    internal int Read(int id, nint fd, Span<byte> destination)
    {
        int n = Transfer(id, false, destination);
        return n == Retry ? postOnly ? Waiting : Native.Read(fd, destination) : n;
    }

    internal int Write(int id, ref Connection c, int size)
    {
        int n = Transfer(id, true);
        return n == Retry ? postOnly ? Waiting : c.Pending.Send(c.Fd, size) : n;
    }

    // Cancel only on final close. A successful cancel request is never
    // a substitute for the target completion, including on socket reuse.
    internal bool Retire(int id, nint fd) => Retire(id, fd, false) & Retire(id, fd, true);

    bool Retire(int id, nint fd, bool write)
    {
        var slot = pool.Find(id, write);
        if (slot.IsEmpty) return true;
        ref var op = ref slot.Header;
        int state = Interlocked.CompareExchange(ref op.State, Canceling, Posted);
        if (state == Posted)
        {
            pool.At(id, write, out nint address);
            try { Cancel(fd, op.Token, address); }
            catch
            {
                // Never let a failed request suppress a later retry. A
                // concurrent target may already have published its result.
                Interlocked.CompareExchange(ref op.State, Posted, Canceling);
                throw;
            }
        }
        if (state is Posted or Canceling) return false;
        Volatile.Write(ref op.State, Idle);
        return true;
    }

    internal void Drain()
    {
        Span<long> tags = stackalloc long[Options.MaxEventsPerPoll];
        while (Volatile.Read(ref outstanding) != 0) Receive(tags, Timers.MaxWaitUs);
    }
}
