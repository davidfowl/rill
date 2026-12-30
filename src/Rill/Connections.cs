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
    internal sealed class Slots : ConnectionTable
    {
        // Storage geometry, independent of scheduling and MaxConnections.
        // One bit of Page.Free per slot. Six low index bits select that bit.
        const int PageShift = 6;
        const int SlotsPerPage = 1 << PageShift; // Exactly one ulong of occupancy.
        const int SlotMask = SlotsPerPage - 1;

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
            pages = new Page[1 + (capacity - 1) / SlotsPerPage];
            this.lanes = lanes;
        }
#else
        internal Slots(int capacity) => pages = new Page[1 + (capacity - 1) / SlotsPerPage];
#endif

        internal ref Connection At(int key) => ref Entry(key).Transport;

        internal ref Slot Entry(int key)
        {
            int index = key - 1;
            return ref pages[index >> PageShift].Data![index & SlotMask];
        }

        // The high 32 bits distinguish a delayed notification from a new connection
        // that occupies the same slot. Zero is never a published generation.
        internal bool IsCurrent(long tag) => !Resolve(tag).IsEmpty;

        // Keep the validated byref through enqueue. Repeating the page lookup
        // for verification, interest changes and queue insertion costs dependent loads.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Span<Slot> Resolve(long tag)
        {
            uint i = (uint)tag - 1;
            uint gen = (uint)((ulong)tag >> 32);
            if (gen != 0 && (i >> PageShift) < pages.Length)
            {
                var data = Volatile.Read(ref pages[i >> PageShift].Data);
                if (data != null)
                {
                    var slot = data.AsSpan((int)(i & SlotMask), 1);
                    if (Volatile.Read(ref slot[0].Transport.Generation) == gen) return slot;
                }
            }
            return [];
        }

        internal override ref Connection Find(long tag)
        {
            var slot = Resolve(tag);
            if (slot.IsEmpty) ThrowEnded();
            return ref slot[0].Transport;
        }
        static void ThrowEnded() => throw new ObjectDisposedException("Connection");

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
                page.Data ??= new Slot[SlotsPerPage];
#if RILL_SLOT_STUDY
                // Start each home worker at a different offset. Wrap over all
                // free slots on this page so skew and churn never strand space.
                int start = lanes > 1 ? value.Home * SlotsPerPage / lanes : 0;
                int slot = (start + BitOperations.TrailingZeroCount(BitOperations.RotateRight(page.Free, start))) & SlotMask;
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
                return 1 + (group << PageShift) + slot;
            }
        }

        // Diagnostic copy of one slot. Racy with its owner by design.
        internal bool TryPeek(int key, out Connection value)
        {
            lock (pages)
            {
                int group = (key - 1) >> PageShift;
                var data = group < allocated ? pages[group].Data : null;
                value = data == null ? default : data[(key - 1) & SlotMask].Transport;
                return value.Generation != 0;
            }
        }

        internal void Remove(int key)
        {
            lock (pages)
            {
                int group = (key - 1) >> PageShift, slot = (key - 1) & SlotMask;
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
                    owner.Drop((i << PageShift) + BitOperations.TrailingZeroCount(used) + 1);
                    used &= used - 1;
                }
                pages[i].Data = null;
            }
        }
    }

    internal static int SlotBytes => Unsafe.SizeOf<Slot>();
}

internal enum Dispatch : byte { Idle, Queued, Owned, RepeatWake, Repeat }

[Flags]
internal enum State : ushort
{
    Opened = 1, Paused = 2, Yielding = 4, Registered = 8, Armed = 16, WatchingWrite = 32, TimerReady = 64,
    // Abortive: close at once, never linger. Lingering: sends are shut down and input is being discarded.
    Abortive = 256, Lingering = 512,
    Woken = 1024,
#if RILL_POLL_PAIR
    RequireDrain = 128
#endif
}

internal struct Connection(nint fd, int home)
{
    internal nint Fd = fd;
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
    public bool Abortive { readonly get => (state & State.Abortive) != 0; set => Set(State.Abortive, value); }
    public bool Lingering { readonly get => (state & State.Lingering) != 0; set => Set(State.Lingering, value); }
    public bool Woken { readonly get => (state & State.Woken) != 0; set => Set(State.Woken, value); }
    public readonly bool Notified => (state & (State.TimerReady | State.Woken)) != 0;
    // One test covers the first turn, expired timers and requested wakes.
    public readonly bool NeedsStart => (state & (State.Opened | State.TimerReady | State.Woken)) != State.Opened;
#if RILL_POLL_PAIR
    public bool RequireDrain { readonly get => (state & State.RequireDrain) != 0; set => Set(State.RequireDrain, value); }
#endif

    public PendingWrite Pending;

    public void Release()
    {
        if (Input != null) ArrayPool<byte>.Shared.Return(Input);
        Input = null;
        Start = End = 0;
    }
    // Rent small on first use, then grow to MaxInputBytes as needed. A worker
    // keeps at most one buffer of this size between connections.
    internal const int InitialInputBytes = 4 * 1024;

    public Span<byte> Tail(int max, ref byte[]? spare)
    {
        if (Input == null)
        {
            Input = spare ?? ArrayPool<byte>.Shared.Rent(Math.Min(InitialInputBytes, max));
            spare = null;
        }
        int size = Math.Min(Input.Length, max);
        if (End == size && Start != 0)
        {
            Input.AsSpan(Start, End - Start).CopyTo(Input);
            End -= Start;
            Start = 0;
        }
        if (End == size && size < max)
        {
            var bigger = ArrayPool<byte>.Shared.Rent(Math.Min(max, 2 * size));
            Input.AsSpan(0, End).CopyTo(bigger);
            ArrayPool<byte>.Shared.Return(Input);
            Input = bigger;
            size = Math.Min(max, bigger.Length);
        }
        return Input.AsSpan(End, size - End);
    }
}
