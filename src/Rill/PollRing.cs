using static Rill.RingMemory;
namespace Rill;

// The producer is serialized and io_uring_enter consumes a single SQE
// before the next producer enters. Indices are the identity mapping.
// Keep the ring arithmetic independent of the driver for wraparound tests.
internal static class PollRing
{
    internal static uint Publish(Span<byte> sq, in Offsets offsets, Span<Submission> slots, in Submission request)
    {
        ref uint tail = ref Word(sq, offsets.Tail);
        uint start = tail;
        if (Volatile.Read(ref Word(sq, offsets.Head)) != start)
            throw new IOException("Unsubmitted io_uring request");
        slots[(int)(start & (uint)(slots.Length - 1))] = request;
        Volatile.Write(ref tail, unchecked(start + 1));
        return start;
    }

    internal static Completion Read(Span<Completion> entries, uint head, uint capacity) =>
        entries[(int)(head & (capacity - 1))];
}
