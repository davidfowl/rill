using System.Diagnostics;

namespace Rill;

/// <summary>Copyable one-shot cancellation key. A stale copy cannot cancel a reused slot.</summary>
public readonly struct TimerToken
{
    readonly Timers? owner;
    readonly long sequence;
    readonly int index;

    internal TimerToken(Timers owner, int index, long sequence)
    {
        this.owner = owner;
        this.index = index;
        this.sequence = sequence;
    }

    /// <summary>True only if cancellation won the race with callback dispatch.</summary>
    public bool Cancel() => owner?.Cancel(index, sequence) ?? false;
}

// One indexed heap per event loop. Only changes to the heap take the lock.
// Heap elements are indices, so moving an entry never invalidates its token.
internal sealed class Timers
{
    struct Entry
    {
        internal Action? Invoke;
        internal long Due, Sequence;
        internal int Position;
        // Tag zero denotes a standalone worker callback. Bound entries are linked
        // from the connection using one-based indices, including after expiry.
        internal long Tag;
        internal int TimerId, Next;
    }

    Entry[] slots = [];
    int[] heap = [];
    readonly object gate = new();
    int count, free = -1;
    long sequence;
    long earliest = long.MaxValue;
    bool stopped;

    readonly Poller? poll;
    readonly Thread? worker;

    internal Timers() { }
    internal Timers(Poller poll, Thread worker)
    {
        this.poll = poll;
        this.worker = worker;
    }

    internal long Next => Volatile.Read(ref earliest);

    bool Earlier(int lhs, int rhs)
    {
        ref var a = ref slots[lhs];
        ref var b = ref slots[rhs];
        return a.Due < b.Due || (a.Due == b.Due && a.Sequence < b.Sequence);
    }

    void Place(int at, int id)
    {
        heap[at] = id;
        slots[id].Position = at;
    }

    void Rebalance(int at, int id)
    {
        if (at > 0 && Earlier(id, heap[(at - 1) / 2]))
        {
            do
            {
                int parent = (at - 1) / 2;
                Place(at, heap[parent]);
                at = parent;
            } while (at > 0 && Earlier(id, heap[(at - 1) / 2]));
        }
        else
        {
            while (at < count / 2)
            {
                int child = 2 * at + 1;
                if (child + 1 < count && Earlier(heap[child + 1], heap[child])) child++;
                if (!Earlier(heap[child], id)) break;
                Place(at, heap[child]);
                at = child;
            }
        }
        Place(at, id);
        Volatile.Write(ref earliest, slots[heap[0]].Due);
    }

    int Rent()
    {
        // Expired connection timers remain allocated until dispatch or cancellation.
        if (free == -1)
        {
            int old = slots.Length;
            int size = Math.Max(8, checked(old * 2));
            Array.Resize(ref slots, size);
            Array.Resize(ref heap, size);
            for (int i = size - 1; i >= old; i--)
            {
                slots[i].Position = free;
                free = i;
            }
        }
        int id = free;
        free = slots[id].Position;
        return id;
    }

    // Timer sets are normally tiny (idle, heartbeat, request timeout).
    // A linear ID lookup avoids a per-connection dictionary.
    internal void Schedule(ref int head, long tag, long due, int timerId)
    {
        if (due < 0 || due == long.MaxValue) throw new ArgumentOutOfRangeException(nameof(due));
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(stopped, this);
            bool earlier = due < earliest;
            int link = head;
            while (link != 0 && slots[link - 1].TimerId != timerId) link = slots[link - 1].Next;
            int id;
            if (link == 0)
            {
                id = Rent();
                slots[id] = new Entry { Tag = tag, TimerId = timerId, Next = head, Position = -1 };
                head = id + 1;
            }
            else id = link - 1;
            ref var entry = ref slots[id];
            entry.Due = due;
            entry.Sequence = checked(++sequence);
            int position = entry.Position;
            if (position < 0) position = count++;
            Rebalance(position, id);
            if (earlier && Thread.CurrentThread != worker) poll?.Wake();
        }
    }

    internal bool CancelBound(ref int head, int timerId)
    {
        lock (gate)
        {
            ref int link = ref head;
            while (link != 0)
            {
                int id = link - 1;
                if (slots[id].TimerId == timerId)
                {
                    link = slots[id].Next;
                    Remove(id);
                    return true;
                }
                link = ref slots[id].Next;
            }
            return false;
        }
    }

    internal void CancelAll(ref int head)
    {
        lock (gate)
        {
            while (head != 0)
            {
                int id = head - 1;
                head = slots[id].Next;
                Remove(id);
            }
        }
    }

    // A timer can be cancelled or reset after the poller queued the connection.
    // Claim it only once the worker owns the connection, before invoking user code.
    internal bool TryClaim(ref int head, out int timerId)
    {
        lock (gate)
        {
            int best = -1;
            ref int bestLink = ref head;
            ref int link = ref head;
            while (link != 0)
            {
                int id = link - 1;
                if (slots[id].Position < 0 && (best < 0 || Earlier(id, best)))
                {
                    best = id;
                    bestLink = ref link;
                }
                link = ref slots[id].Next;
            }
            if (best < 0) { timerId = 0; return false; }
            timerId = slots[best].TimerId;
            bestLink = slots[best].Next;
            Remove(best);
            return true;
        }
    }

    internal TimerToken Add(long due, Action callback, Poller? wake)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (due < 0 || due == long.MaxValue) throw new ArgumentOutOfRangeException(nameof(due));
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(stopped, this);
            int id = Rent();
            long order = checked(++sequence);
            slots[id] = new Entry { Due = due, Sequence = order, Invoke = callback };
            bool earlier = due < earliest;
            count++;
            Rebalance(count - 1, id);
            // Also serializes with Stop so the wake descriptor cannot be disposed here.
            if (earlier && wake != null)
            {
                try { wake.Wake(); }
                catch { Remove(id); throw; }
            }
            return new TimerToken(this, id, order);
        }
    }

    void Unheap(int id)
    {
        int pos = slots[id].Position;
        int replacement = heap[--count];
        if (pos != count) Rebalance(pos, replacement);
        else if (count == 0) Volatile.Write(ref earliest, long.MaxValue);
        slots[id].Position = -1;
    }

    void Remove(int id)
    {
        if (slots[id].Position >= 0) Unheap(id);
        slots[id].Invoke = null;
        slots[id].Position = free;
        free = id;
    }

    internal bool Cancel(int id, long order)
    {
        lock (gate)
        {
            if (stopped || slots[id].Invoke == null || slots[id].Sequence != order) return false;
            Remove(id);
            return true;
        }
    }

    internal Action? TakeDue(long now) => TakeDue(now, out _);

    internal Action? TakeDue(long now, out long tag)
    {
        tag = 0;
        lock (gate)
        {
            if (count == 0 || earliest > now) return null;
            int id = heap[0];
            tag = slots[id].Tag;
            if (tag != 0)
            {
                Unheap(id);
                return null;
            }
            var callback = slots[id].Invoke;
            Remove(id);
            return callback;
        }
    }

    internal int Timeout(int maximum)
    {
        long next = Next;
        if (next == long.MaxValue) return maximum;
        long left = next - Stopwatch.GetTimestamp();
        if (left <= 0) return 0;
        if (left >= Stopwatch.Frequency) return maximum;
        return Math.Min(maximum, (int)((left * 1000000 - 1) / Stopwatch.Frequency + 1));
    }

    internal void Stop()
    {
        lock (gate)
        {
            stopped = true;
            slots = [];
            heap = [];
            count = 0;
            Volatile.Write(ref earliest, long.MaxValue);
        }
    }
}
