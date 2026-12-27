using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Rill;

public sealed partial class Server<TProtocol, TState>
    where TProtocol : struct, IProtocol<TState>
    where TState : struct
{
    // The state is part of the array element. No boxing, separate handler
    // allocation or lookup table is needed to dispatch a protocol callback.
    internal struct Slot
    {
        internal Connection Transport;
        internal TState ProtocolState;
    }

    // Slot 0 is the empty queue sentinel. Pages never move, and a page cannot be
    // released while any worker owns a slot in it. Only admission and close lock.
    internal sealed class Slots
    {
        struct Page
        {
            public Slot[]? Data;
            public ulong Free;
            public int Next;
        }
        readonly Page[] pages;
        int head = -1, allocated, count;
        uint generation;
        internal int Count => Volatile.Read(ref count);
#if RILL_SLOT_STUDY
        readonly int lanes;
        internal Slots(int capacity, int lanes = 1)
        {
            pages = new Page[1 + (capacity - 1) / 64];
            this.lanes = lanes;
        }
#else
        internal Slots(int capacity) => pages = new Page[1 + (capacity - 1) / 64];
#endif

        internal ref Connection At(int key) => ref Entry(key).Transport;

        internal ref Slot Entry(int key)
        {
            int index = key - 1;
            return ref pages[index >> 6].Data![index & 63];
        }

        // The high 32 bits distinguish a delayed notification from a new connection
        // that occupies the same slot. Zero is never a published generation.
        internal bool IsCurrent(long tag) => !Unsafe.IsNullRef(ref Resolve(tag));

        // Keep the validated byref through enqueue. Repeating the page lookup
        // for verification, interest changes and queue insertion costs dependent loads.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref Connection Resolve(long tag)
        {
            uint i = (uint)tag - 1;
            uint gen = (uint)((ulong)tag >> 32);
            if (gen != 0 && (i >> 6) < pages.Length)
            {
                var data = Volatile.Read(ref pages[i >> 6].Data);
                if (data != null)
                {
                    ref var c = ref data[i & 63].Transport;
                    if (Volatile.Read(ref c.Generation) == gen) return ref c;
                }
            }
            return ref Unsafe.NullRef<Connection>();
        }

        internal int Add(in Connection value, in TState state)
        {
            lock (pages)
            {
                if (head < 0)
                {
                    head = allocated++;
                    pages[head] = new Page { Free = ulong.MaxValue, Next = -1 };
                }
                int group = head;
                ref var page = ref pages[group];
                page.Data ??= new Slot[64];
#if RILL_SLOT_STUDY
                // Start each home worker at a different offset. Wrap over all
                // free slots on this page so skew and churn never strand space.
                int start = lanes > 1 ? value.Home * 64 / lanes : 0;
                int slot = (start + BitOperations.TrailingZeroCount(BitOperations.RotateRight(page.Free, start))) & 63;
                page.Free &= ~(1UL << slot);
#else
                int slot = BitOperations.TrailingZeroCount(page.Free);
                page.Free &= page.Free - 1;
#endif
                if (page.Free == 0) head = page.Next;
                ref Slot entry = ref page.Data[slot];
                entry.Transport = value;
                entry.ProtocolState = state;
                if (++generation == 0) generation++;
                Volatile.Write(ref entry.Transport.Generation, generation);
                Volatile.Write(ref count, count + 1);
                return 1 + (group << 6) + slot;
            }
        }

        internal void Remove(int key)
        {
            lock (pages)
            {
                int group = (key - 1) >> 6, slot = (key - 1) & 63;
                ref var page = ref pages[group];
                page.Data![slot] = default;
                if (page.Free == 0) { page.Next = head; head = group; }
                page.Free |= 1UL << slot;
                if (page.Free == ulong.MaxValue && group != 0) page.Data = null;
                Volatile.Write(ref count, count - 1);
            }
        }

        internal void CloseAll(Server<TProtocol, TState> owner)
        {
            for (int i = 0; i < allocated; ++i)
            {
                ulong used = ~pages[i].Free;
                while (used != 0)
                {
                    owner.Drop((i << 6) + BitOperations.TrailingZeroCount(used) + 1);
                    used &= used - 1;
                }
                pages[i].Data = null;
            }
        }
    }

    internal static int SlotBytes => Unsafe.SizeOf<Slot>();
}

internal enum Dispatch : byte { Idle, Queued, Owned, Repeat }

[Flags]
internal enum State : byte
{
    Opened = 1, Paused = 2, Yielding = 4, Registered = 8, Armed = 16, WatchingWrite = 32, TimerReady = 64
}

internal struct Connection(nint fd, int home)
{
    internal readonly nint Fd = fd;
    internal readonly byte Home = checked((byte)home);
    public uint Generation;
    public readonly long Tag(int id) => ((long)Generation << 32) | (uint)id;
    public byte[]? Input;
    public int Start, End, Next;
    public int TimerHead;
    public bool Closing;
    public Dispatch Dispatch;
    State state;
    void Set(State flag, bool value) => state = value ? state | flag : state & ~flag;
    public bool TimerReady { readonly get => (state & State.TimerReady) != 0; set => Set(State.TimerReady, value); }
    public bool Opened { readonly get => (state & State.Opened) != 0; set => Set(State.Opened, value); }
    public bool Paused { readonly get => (state & State.Paused) != 0; set => Set(State.Paused, value); }
    public bool Yielding { readonly get => (state & State.Yielding) != 0; set => Set(State.Yielding, value); }
    public bool Registered { readonly get => (state & State.Registered) != 0; set => Set(State.Registered, value); }
    public bool Armed { readonly get => (state & State.Armed) != 0; set => Set(State.Armed, value); }
    public bool WatchingWrite { readonly get => (state & State.WatchingWrite) != 0; set => Set(State.WatchingWrite, value); }

    public PendingWrite Pending;

    public void Release()
    {
        if (Input != null) ArrayPool<byte>.Shared.Return(Input);
        Input = null;
        Start = End = 0;
    }

    // A slot with retained bytes owns its array. Otherwise this turn can
    // parse straight from worker-local storage without publishing a reference.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Span<byte> Tail(int max, ref byte[]? scratch)
    {
        byte[] buffer = Input ?? (scratch ??= ArrayPool<byte>.Shared.Rent(Math.Min(4096, max)));
        int size = Math.Min(buffer.Length, max);
        if (End == size) return MakeRoom(buffer, size, max, ref scratch);
        return buffer.AsSpan(End, size - End);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    Span<byte> MakeRoom(byte[] buffer, int size, int max, ref byte[]? scratch)
    {
        if (Start != 0)
        {
            buffer.AsSpan(Start, End - Start).CopyTo(buffer);
            End -= Start;
            Start = 0;
            return buffer.AsSpan(End, size - End);
        }
        if (size == max) return default;

        byte[] next = ArrayPool<byte>.Shared.Rent(Math.Min(max, 2 * size));
        buffer.AsSpan(0, End).CopyTo(next);
        if (Input == null) scratch = null;
        Input = next;
        ArrayPool<byte>.Shared.Return(buffer);
        return next.AsSpan(End, Math.Min(max, next.Length) - End);
    }

    // Complete the handoff before a timer, I/O event or thief can start
    // the next turn. A dropped connection goes through Release instead.
    public void FinishInput(ref byte[]? scratch)
    {
        if (Start != End)
        {
            if (Input == null)
            {
                Input = scratch;
                scratch = null;
            }
            return;
        }
        Start = End = 0;
        if (Input == null) return;
        if (scratch == null && Input.Length <= 4096) scratch = Input;
        else ArrayPool<byte>.Shared.Return(Input);
        Input = null;
    }
}
