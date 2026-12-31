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

    /// <summary>True if this call prevented dispatch. Safe to call from any thread.
    /// False does not guarantee that the callback has finished.</summary>
    public bool Cancel() => owner?.Cancel(index, sequence) ?? false;
}

// One deadline index per event loop. The worker reads the next wake without a lock.
// Heap elements are indices, so moving an entry never invalidates its token.
internal sealed partial class Timers
{
    struct Entry
    {
        internal long Due, Sequence;
        // Tag zero denotes a standalone worker callback. Bound entries are linked
        // from the connection using one-based indices, including after expiry.
        internal long Tag;
        internal int Position, TimerId, Next, Previous;
    }

    internal static int EntryBytes => System.Runtime.CompilerServices.Unsafe.SizeOf<Entry>();
    // Connection timers contain only value types. Avoid a delegate reference
    // and GC scanning in every slot on servers with no standalone callbacks.
    Entry[] slots = [];
    Action?[] callbacks = [];
    int[] heap = [];
    // Keep the static type. C# uses Lock.EnterScope here, avoiding monitor
    // inflation on the worker when Add wakes it before releasing the gate.
    // Long contention can still allocate a wait handle. See docs/timer-gate.md.
    readonly System.Threading.Lock gate = new();
    int count, free = -1;
    long sequence;
    long earliest = long.MaxValue;
    bool stopped;

    // The worker's inbox, shared with admission. Timers already reaches every
    // context, so a waker adds no field to that struct.
    internal System.Collections.Concurrent.ConcurrentQueue<long>? Wakes { get; init; }
    // Reaches handles the same way.
    internal ConnectionTable? Table { get; init; }

    internal void Wake(long tag)
    {
        // The worker checks its inbox before it can sleep.
        if (Thread.CurrentThread == worker) { Wakes?.Enqueue(tag); return; }
        lock (gate)
        {
            // Serializes with Stop so the wake descriptor cannot be disposed here.
            if (stopped) return;
            Wakes?.Enqueue(tag);
            poll?.Wake();
        }
    }

    // Sockets on a completion backend are written to only through its queue.
    internal bool CallerCanSend => poll is not CompletionPoller;

    readonly Poller? poll;
    readonly Thread? worker;

    readonly Wheel? wheel;
    // Without theft the home thread owns every bound timer. Keep external
    // callbacks on a separate index so Add cannot resize slots during an
    // owner-only extension. Shutdown joins the owner before clearing storage.
    readonly Timers? standalone;
    bool preferStandalone;

    internal Timers(TimerIndex index = TimerIndex.Heap, long start = 0, bool deferExtensions = true, bool ownerOnly = false)
    {
        if (index == TimerIndex.HierarchicalWheel)
        {
            wheel = new Wheel(start, deferExtensions);
            if (ownerOnly) standalone = new Timers();
        }
    }

    internal Timers(Poller poll, Thread worker, TimerIndex index, bool ownerOnly)
        : this(index, Stopwatch.GetTimestamp(), ownerOnly: ownerOnly)
    {
        this.poll = poll;
        this.worker = worker;
    }

    internal long Next
    {
        get
        {
            long local = Volatile.Read(ref earliest);
            return standalone == null ? local : Math.Min(local, Volatile.Read(ref standalone.earliest));
        }
    }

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
    }

    // Lazy starting capacity per timer index. Both arrays double on demand.
    const int InitialCapacity = 8;

    int Rent()
    {
        // Expired connection timers remain allocated until dispatch or cancellation.
        if (free == -1)
        {
            int old = slots.Length;
            int size = Math.Max(InitialCapacity, checked(old * 2));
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
        // The common one-ID idle refresh changes no links or wake time.
        if (standalone != null && head != 0 && wheel!.DeferExtensions)
        {
            ref var current = ref slots[head - 1];
            if (current.TimerId == timerId && current.Position < -1 && due >= current.Due)
            {
                current.Due = due;
                current.Sequence = checked(++sequence);
                return;
            }
        }
        ScheduleLocked(ref head, tag, due, timerId);
    }

    void ScheduleLocked(ref int head, long tag, long due, int timerId)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(stopped, this);
            long before = earliest;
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
            long previousDue = entry.Due;
            entry.Due = due;
            entry.Sequence = checked(++sequence);
            int position = entry.Position;
            if (wheel == null)
            {
                Rebalance(position < 0 ? count++ : position, id);
            }
            else
            {
                // A wheel bucket is a lower bound on the true deadline. A
                // refresh that only extends it can leave the links untouched.
                if (position < -1 && due >= previousDue && wheel.DeferExtensions) return;
                if (position < -1) wheel.Unlink(slots, id);
                else if (position >= 0) Unheap(id);
                Index(id);
            }
            PublishNext();
            if (earliest < before && Thread.CurrentThread != worker) poll?.Wake();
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
                if (slots[id].Position == -1 && (best < 0 || Earlier(id, best)))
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
        if (standalone != null) return standalone.Add(due, callback, wake);
        ArgumentNullException.ThrowIfNull(callback);
        if (due < 0 || due == long.MaxValue) throw new ArgumentOutOfRangeException(nameof(due));
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(stopped, this);
            int id = Rent();
            long order = checked(++sequence);
            if (id >= callbacks.Length) Array.Resize(ref callbacks, slots.Length);
            callbacks[id] = callback;
            slots[id] = new Entry { Due = due, Sequence = order };
            bool earlier = due < earliest;
            count++;
            Rebalance(count - 1, id);
            PublishNext();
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
        slots[id].Position = -1;
    }

    void Remove(int id)
    {
        int position = slots[id].Position;
        if (position >= 0) Unheap(id);
        else if (position < -1) wheel!.Unlink(slots, id);
        if (position != -1) PublishNext();
        if (slots[id].Tag == 0) callbacks[id] = null;
        slots[id].Position = free;
        free = id;
    }

    internal bool Cancel(int id, long order)
    {
        lock (gate)
        {
            if (stopped || callbacks[id] == null || slots[id].Sequence != order) return false;
            Remove(id);
            return true;
        }
    }

    internal Action? TakeDue(long now) => TakeDue(now, out _);

    internal Action? TakeDue(long now, out long tag)
    {
        int budget = int.MaxValue;
        return TakeDue(now, out tag, ref budget);
    }

    internal Action? TakeDue(long now, out long tag, ref int promotions)
    {
        tag = 0;
        if (standalone != null)
        {
            long other = standalone.Next;
            // Alternate ties so a stream of immediate callbacks cannot
            // monopolize the shared dispatch budget.
            if (other == earliest) preferStandalone = !preferStandalone;
            if (other < earliest || (other == earliest && preferStandalone))
                return standalone.TakeDue(now);
        }
        lock (gate)
        {
            if (earliest == long.MaxValue || earliest > now) return null;
            if (wheel != null && !Advance(now, ref promotions)) return null;
            if (count == 0 || HeapNext > now) return null;
            int id = heap[0];
            tag = slots[id].Tag;
            if (tag != 0)
            {
                Unheap(id);
                PublishNext();
                return null;
            }
            var callback = callbacks[id];
            Remove(id);
            return callback;
        }
    }

    // Wait limits and results are in microseconds. The one-second ceiling
    // lets us clamp before multiplying a distant deadline by the clock scale.
    const int MicrosecondsPerSecond = 1_000_000;
    internal const int MaxWaitUs = MicrosecondsPerSecond;

    internal int Timeout(int maximum)
    {
        long next = Next;
        if (next == long.MaxValue) return maximum;
        long left = next - Stopwatch.GetTimestamp();
        if (left <= 0) return 0;
        if (left >= Stopwatch.Frequency) return maximum;
        return Math.Min(maximum, (int)((left * MicrosecondsPerSecond - 1) / Stopwatch.Frequency + 1));
    }

    internal void Stop()
    {
        standalone?.Stop();
        lock (gate)
        {
            stopped = true;
            slots = [];
            callbacks = [];
            heap = [];
            count = 0;
            Volatile.Write(ref earliest, long.MaxValue);
        }
    }
}
