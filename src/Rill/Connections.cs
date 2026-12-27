using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Rill;

public sealed partial class Server
{
    // Slot 0 is the empty queue sentinel. Pages never move, and a page cannot be
    // released while any worker owns a slot in it. Only admission and close lock.
    internal sealed class Slots
    {
        struct Page
        {
            public Connection[]? Data;
            public ulong Free;
            public int Next;
        }
        readonly Page[] pages;
        int head = -1, allocated, count;
        uint generation;
        internal int Count => Volatile.Read(ref count);
        internal Slots(int capacity) => pages = new Page[1 + (capacity - 1) / 64];

        internal ref Connection At(int key)
        {
            int index = key - 1;
            return ref pages[index >> 6].Data![index & 63];
        }

        // The high 32 bits distinguish a delayed notification from a new connection
        // that occupies the same slot. Zero is never a published generation.
        internal bool IsCurrent(long tag)
        {
            uint i = (uint)tag - 1;
            uint gen = (uint)((ulong)tag >> 32);
            if (gen == 0 || (i >> 6) >= pages.Length) return false;
            var data = Volatile.Read(ref pages[i >> 6].Data);
            return data != null && Volatile.Read(ref data[i & 63].Generation) == gen;
        }

        internal int Add(in Connection value)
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
                page.Data ??= new Connection[64];
                int slot = BitOperations.TrailingZeroCount(page.Free);
                page.Free &= page.Free - 1;
                if (page.Free == 0) head = page.Next;
                page.Data[slot] = value;
                if (++generation == 0) generation++;
                Volatile.Write(ref page.Data[slot].Generation, generation);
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

        internal void CloseAll(Server owner)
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

    internal static int SlotBytes => Unsafe.SizeOf<Connection>();

    internal enum Dispatch : byte { Idle, Queued, Owned, Repeat }

    [Flags]
    enum State : byte
    {
        Opened = 1, Paused = 2, Yielding = 4, Registered = 8, Armed = 16, WatchingWrite = 32, TimerReady = 64
    }

    internal struct Connection(nint fd, int home, object session)
    {
        internal readonly nint Fd = fd;
        internal readonly byte Home = checked((byte)home);
        public uint Generation;
        public readonly long Tag(int id) => ((long)Generation << 32) | (uint)id;
        internal readonly object Handler = session;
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

        public ReadOnlyMemory<byte> Pending;

        public void Release()
        {
            if (Input != null) ArrayPool<byte>.Shared.Return(Input);
            Input = null;
            Start = End = 0;
        }
        public Span<byte> Tail(int max, ref byte[]? spare)
        {
            if (Input == null)
            {
                Input = spare ?? ArrayPool<byte>.Shared.Rent(Math.Min(4096, max));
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
}
