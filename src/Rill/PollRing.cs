using System.ComponentModel;
using static Rill.RingMemory;
#if RILL_RING_SUBMIT
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("RillAot")]
#endif
namespace Rill;

// The producer is serialized and drains the SQ before the next publication.
// Indices are the identity mapping. No SQPOLL thread can consume a suffix.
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

// Separate the syscall from the ring arithmetic so tests can force
// interrupts and partial submissions at every point, including wrap.
internal interface IReceiveIssuer
{
    long SubmitReads(uint count, out int error);
    void RejectRead(ulong token);
}

internal struct ReceiveBatch
{
    internal uint Count { get; private set; }

    // Borrow unused SQ slots in place. Do not publish the tail until Flush.
    internal void Stage(uint tail, Span<Submission> slots, in Submission request)
    {
        if (Count >= slots.Length) throw new IOException("Full io_uring receive batch");
        slots[(int)(unchecked(tail + Count) & (uint)(slots.Length - 1))] = request;
        Count++;
    }

    internal void Flush<T>(T issuer, Span<byte> sq, in Offsets offsets, Span<Submission> slots)
        where T : IReceiveIssuer
    {
        ref uint head = ref Word(sq, offsets.Head);
        ref uint tail = ref Word(sq, offsets.Tail);
        uint start = tail, end = unchecked(start + Count);
        Count = 0;
        Volatile.Write(ref tail, end);
        int busy = 0;
        while (start != end)
        {
            uint left = unchecked(end - start);
            long n = issuer.SubmitReads(left, out int error);
            if (n == left) return;
            // An interrupted call may already have consumed a prefix. Only
            // the SQ head determines which buffers the kernel now owns.
            uint next = Volatile.Read(ref head);
            if (next == end) return;
            if ((n > 0 && next != start) || (n < 0 && error == Native.PosixInterrupted))
            {
                start = next;
                continue;
            }
            // EBUSY (completions on the overflow list) and EAGAIN (short of
            // memory) pass. Retry a bounded number of times before failing.
            if (n < 0 && error is 16 or 11 && ++busy <= 1000)
            {
                start = next;
                if (busy > 16) Thread.Sleep(1); else Thread.Yield();
                continue;
            }
            // The caller has already returned from Start for these reads.
            // Retire only the unconsumed suffix locally before failing the
            // worker. Every consumed target still owes its own CQE at drain.
            Volatile.Write(ref tail, next);
            for (; next != end; next = unchecked(next + 1))
                issuer.RejectRead(slots[(int)(next & (uint)(slots.Length - 1))].Id);
            if (n < 0) throw new Win32Exception(error);
            throw new IOException("Incomplete io_uring receive batch");
        }
    }
}
