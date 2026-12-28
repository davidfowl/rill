using System.Diagnostics;
using System.Numerics;

namespace Rill;

/// <summary>Per-worker index for connection deadlines. Standalone timers always use the exact heap.</summary>
public enum TimerIndex { Heap, HierarchicalWheel }

internal sealed partial class Timers
{
    // A tickless radix-64 wheel. Each level groups 64 slots from the next
    // finer level. The heap orders the last fraction of a millisecond exactly.
    // Structural changes and promotions run under the existing timer gate.
    sealed class Wheel(long start, bool deferExtensions)
    {
        // One ulong of occupied slots per level. Each digit selects one
        // of those bits. The sign bit is unused by nonnegative deadlines.
        const int DigitBits = 6;
        const int Radix = 1 << DigitBits;
        const int DigitMask = Radix - 1;
        const int DeadlineBits = sizeof(long) * 8 - 1;

        // Round one millisecond down to a power of two in Stopwatch ticks.
        // The heap handles finer deadlines without rounding their expiry.
        internal static readonly int Shift = BitOperations.Log2((ulong)Math.Max(1, Stopwatch.Frequency / 1_000));
        static readonly int Levels = (DeadlineBits - Shift + (DigitBits - 1)) / DigitBits;
        readonly int[] heads = new int[Radix * Levels]; // one based
        readonly ulong[] occupied = new ulong[Levels];
        uint nonempty;
        long cursor = start;
        int draining = -1;

        internal readonly bool DeferExtensions = deferExtensions;

        // For every occupied level the higher digits match the cursor, and
        // the bucket digit exceeds the cursor digit. Thus the lowest nonempty
        // level, then its lowest occupied slot, is the first boundary.
        int First
        {
            get
            {
                int level = BitOperations.TrailingZeroCount(nonempty);
                return Radix * level + BitOperations.TrailingZeroCount(occupied[level]);
            }
        }

        internal long Next
        {
            get
            {
                if (draining >= 0) return cursor;
                if (nonempty == 0) return long.MaxValue;
                int bucket = First;
                int shift = Shift + DigitBits * (bucket >> DigitBits);
                return (((cursor >> shift) & ~(long)DigitMask) | (uint)(bucket & DigitMask)) << shift;
            }
        }

        internal bool Insert(Entry[] slots, int id)
        {
            ref var timer = ref slots[id];
            long due = timer.Due;
            if (due <= cursor || ((due ^ cursor) >> Shift) == 0) return false;
            int level = (BitOperations.Log2((ulong)(due ^ cursor)) - Shift) / DigitBits;
            int digit = (int)(due >> (Shift + DigitBits * level)) & DigitMask;
            int bucket = Radix * level + digit;
            int head = heads[bucket];
            if (head != 0) slots[head - 1].Previous = id;
            else
            {
                occupied[level] |= 1UL << digit;
                nonempty |= 1u << level;
            }
            // A predecessor is either a slot or a complemented bucket number.
            // Position >= 0 is a heap index, -1 is ready, <= -2 encodes the
            // one-based next link. Neither index needs a separate list node.
            timer.Previous = ~bucket;
            timer.Position = -2 - head;
            heads[bucket] = id + 1;
            return true;
        }

        internal void Unlink(Entry[] slots, int id)
        {
            ref var timer = ref slots[id];
            int prev = timer.Previous, next = -2 - timer.Position;
            if (next != 0) slots[next - 1].Previous = prev;
            if (prev >= 0) slots[prev].Position = timer.Position;
            else
            {
                int bucket = ~prev;
                heads[bucket] = next;
                if (next == 0)
                {
                    int level = bucket >> DigitBits;
                    occupied[level] &= ~(1UL << (bucket & DigitMask));
                    if (occupied[level] == 0) nonempty &= ~(1u << level);
                    if (bucket == draining) draining = -1;
                }
            }
            timer.Position = -1;
        }

        // Keep the current boundary published across batches. No later bucket
        // or equal-deadline heap entry can overtake a partially drained bucket.
        internal int Promote(Entry[] slots)
        {
            if (draining < 0)
            {
                cursor = Next;
                draining = First;
            }
            int id = heads[draining] - 1;
            Unlink(slots, id);
            return id;
        }
    }

    void Index(int id)
    {
        if (wheel != null && wheel.Insert(slots, id)) return;
        Rebalance(count++, id);
    }

    long HeapNext => count == 0 ? long.MaxValue : slots[heap[0]].Due;
    void PublishNext() => Volatile.Write(ref earliest, wheel == null ? HeapNext : Math.Min(HeapNext, wheel.Next));

    // A full bucket can contain every connection in the shard. Return to
    // the I/O loop after a bounded batch even if no callback was ready yet.
    bool Advance(long now, ref int budget)
    {
        long next;
        while ((next = wheel!.Next) != long.MaxValue && next <= now && next <= HeapNext)
        {
            if (budget == 0) { PublishNext(); return false; }
            budget--;
            Index(wheel.Promote(slots));
        }
        PublishNext();
        return true;
    }
}
