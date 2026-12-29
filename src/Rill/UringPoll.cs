using System.ComponentModel;
using System.Runtime.InteropServices;
using static Rill.Native;
using static Rill.RingMemory;

namespace Rill;

// A home worker drains its own CQ. A thief can submit on behalf of that
// worker, so SQ publication and io_uring_enter share a producer gate.
internal sealed class UringPoll : CompletionPoller, IReceiveIssuer
{
    // Linux UAPI. Data tokens are positive and fit in a signed 64-bit word.
    const byte PollAdd = 6, AsyncCancel = 14, Send = 26, Recv = 27;
    const ulong WakeId = 0, CancelId = ulong.MaxValue;
    const uint NoDrop = 1 << 1, FastPoll = 1 << 5; // io_uring_params.features
    const uint CqOverflow = 1 << 1; // sq.flags
    const uint GetEvents = 1; // IORING_ENTER_GETEVENTS
    const uint More = 1 << 1; // IORING_CQE_F_MORE
    const uint NoSignal = 0x4000; // MSG_NOSIGNAL
    const short Readable = 1, Writable = 4, PollErrors = 8 | 16 | 32;
    const int NoEntry = 2, WouldBlock = 11, Already = 114, Canceled = 125;
    const int Busy = 16, MaxBusyRetries = 1000;
    const int MicrosecondsPerSecond = 1_000_000, NanosecondsPerMicrosecond = 1_000;

    // SQ size is independent of outstanding operations. Reserve CQ space
    // for a read and write per connection up to the kernel's CQ limit.
    const int SubmissionEntries = 64, MaxCompletionEntries = 65_536;
    readonly RingMemory ring;
    readonly object producer = new();
    readonly bool batchReads;
    ReceiveBatch pending;
#if RILL_RING_COUNTS
    long reads, enters, waits, groups;
    uint largest;
#endif
    int signal = -1, wakePosted;
    bool wakeArmed;

    [StructLayout(LayoutKind.Sequential)]
    struct PollFd { public int Fd; public short Events, Returned; }
    [StructLayout(LayoutKind.Sequential)]
    struct Timespec { public long Seconds, Nanoseconds; }
    [DllImport("libc", SetLastError = true)]
    static extern int ppoll(ref PollFd fd, nuint count, in Timespec timeout, nint sigmask);

    internal UringPoll(CompletionPool pool, int endpoints, bool batchReads = false) : base(pool)
    {
        this.batchReads = batchReads;
        uint capacity = (uint)Math.Clamp(2L * endpoints, SubmissionEntries, MaxCompletionEntries);
        ring = new RingMemory(SubmissionEntries, completionEntries: capacity);
        try
        {
            if ((ring.p.Features & (NoDrop | FastPoll)) != (NoDrop | FastPoll))
                throw new PlatformNotSupportedException("io_uring needs FAST_POLL and NODROP.");
            signal = NewWake();
            var indices = Indices(ring.Sq, ring.p.Sq);
            for (int i = 0; i < ring.p.SqCount; i++) indices[i] = (uint)i;
        }
        catch { Dispose(); throw; }
    }

    protected override void Submit(nint fd, bool first, ulong token, CompletionKind kind, nint address, int length)
    {
        // A blocked socket parks via FAST_POLL. MSG_DONTWAIT would force
        // an immediate -EAGAIN completion and repeated empty submissions.
        var request = new Submission { Fd = checked((int)fd), Id = token };
        if (kind == CompletionKind.PollWrite)
        {
            request.Opcode = PollAdd;
            request.OperationFlags = (uint)Writable;
        }
        else
        {
            bool send = kind == CompletionKind.Send;
            request.Opcode = send ? Send : Recv;
            request.Address = (ulong)address;
            request.Length = (uint)length;
            request.OperationFlags = send ? NoSignal : 0;
        }
        if (request.Opcode == Recv)
        {
#if RILL_RING_COUNTS
            reads++;
#endif
            if (batchReads)
            {
                // No thieves in this mode. Flush *before* accepting a new
                // target so a failed Start never rolls back a live read.
                if (pending.Count == ring.p.SqCount) FlushReads();
                pending.Stage(Word(ring.Sq, ring.p.Sq.Tail), ring.Slots, in request);
                return;
            }
        }
        Issue(in request);
    }

    void FlushReads()
    {
        if (pending.Count == 0) return;
#if RILL_RING_COUNTS
        groups++;
        largest = Math.Max(largest, pending.Count);
#endif
        pending.Flush(this, ring.Sq, in ring.p.Sq, ring.Slots);
    }

    long IReceiveIssuer.SubmitReads(uint count, out int error)
    {
#if RILL_RING_COUNTS
        enters++;
#endif
        long n = Enter(EnterSyscall, ring.fd, count, 0, 0, 0, 0);
        error = n < 0 ? Marshal.GetLastPInvokeError() : 0;
        return n;
    }

    void IReceiveIssuer.RejectRead(ulong token) => Complete(token, -1);

    protected override void Cancel(nint fd, ulong token, nint address) =>
        Issue(new Submission { Opcode = AsyncCancel, Fd = -1, Address = token, Id = CancelId });

    void Issue(in Submission request)
    {
        lock (producer)
        {
            // Includes close during shutdown after joining the worker.
            // Never issue a cancel or release an fd ahead of a staged read.
            if (batchReads) FlushReads();
            var sq = ring.Sq;
            ref var offsets = ref ring.p.Sq;
            ref uint head = ref Word(sq, offsets.Head);
            ref uint tail = ref Word(sq, offsets.Tail);
            uint start = PollRing.Publish(sq, in offsets, ring.Slots, in request);
            int busy = 0;
            while (true)
            {
#if RILL_RING_COUNTS
                enters++;
#endif
                long n = Enter(EnterSyscall, ring.fd, 1, 0, 0, 0, 0);
                if (n == 1) return;
                int error = Marshal.GetLastPInvokeError();
                // Never submit the same operation twice after an interrupt.
                if (Volatile.Read(ref head) != start) return;
                if (n < 0 && error == PosixInterrupted) continue;
                // EBUSY means completions wait on the overflow list and EAGAIN
                // that the kernel is short of memory. Both pass. Flush the
                // overflow, give the kernel a moment and submit again.
                if (n < 0 && error is Busy or WouldBlock && ++busy <= MaxBusyRetries)
                {
                    Enter(EnterSyscall, ring.fd, 0, 0, GetEvents, 0, 0);
                    if (busy > 16) Thread.Sleep(1); else Thread.Yield();
                    continue;
                }
                // No SQPOLL and no other issuer can enter. Retract the
                // unconsumed entry before the caller releases its pin.
                Volatile.Write(ref tail, start);
                if (n < 0) throw new Win32Exception(error);
                throw new IOException("Incomplete io_uring submission");
            }
        }
    }

    internal override void Wake()
    {
        if (Interlocked.Exchange(ref wakePosted, 1) == 0)
        {
            try { Signal(signal, true); }
            catch { Volatile.Write(ref wakePosted, 0); throw; }
        }
    }

    void WaitForCq(int timeoutUs)
    {
        // SQ offset A is flags. NODROP keeps excess CQEs on an overflow
        // list. Move them into the mapped CQ before waiting for new I/O.
        if ((Volatile.Read(ref Word(ring.Sq, ring.p.Sq.A)) & CqOverflow) != 0)
        {
            lock (producer)
            {
#if RILL_RING_COUNTS
                enters++;
#endif
                long n = Enter(EnterSyscall, ring.fd, 0, 0, GetEvents, 0, 0);
                if (n < 0 && Error != PosixInterrupted) throw new Win32Exception(Error);
            }
            return;
        }
        if (timeoutUs <= 0) return;
        var fd = new PollFd { Fd = ring.fd, Events = Readable };
        var ts = new Timespec
        {
            Seconds = timeoutUs / MicrosecondsPerSecond,
            Nanoseconds = timeoutUs % MicrosecondsPerSecond * NanosecondsPerMicrosecond
        };
#if RILL_RING_COUNTS
        waits++;
#endif
        int ready = ppoll(ref fd, 1, in ts, 0);
        if (ready < 0 && Error == PosixInterrupted) return;
        Check(ready);
        if ((fd.Returned & PollErrors) != 0) throw new IOException("Error waiting for the io_uring CQ");
    }

    protected override int Receive(Span<long> output, int timeoutUs)
    {
        if (batchReads) FlushReads();
        if (!wakeArmed)
        {
            Issue(new Submission { Opcode = PollAdd, Fd = signal, OperationFlags = (uint)Readable, Id = WakeId });
            wakeArmed = true;
        }
        var cq = ring.Cq;
        ref var offsets = ref ring.p.Cq;
        ref uint head = ref Word(cq, offsets.Head);
        ref uint tail = ref Word(cq, offsets.Tail);
        uint start = head;
        if (start == Volatile.Read(ref tail)) WaitForCq(timeoutUs);
        // CQ offset A is the dropped-completion counter. A lost target
        // makes buffer retirement impossible, even with valid slot tags.
        if (Volatile.Read(ref Word(cq, offsets.A)) != 0) throw new IOException("Lost io_uring completion");
        var entries = Completions(cq, offsets);
        uint count = Math.Min(Volatile.Read(ref tail) - start, (uint)output.Length);
        int ready = 0;
        uint taken = 0;
        try
        {
            while (taken < count)
            {
                var c = PollRing.Read(entries, unchecked(start + taken), ring.p.CqCount);
                taken++;
                if ((c.Flags & More) != 0) throw new IOException("Unexpected multishot completion");
                if (c.Id == WakeId)
                {
                    if (c.Result < 0 && c.Result != -Canceled) throw new Win32Exception(-c.Result);
                    wakeArmed = false;
                    Signal(signal, false);
                    Volatile.Write(ref wakePosted, 0);
                }
                else if (c.Id == CancelId)
                {
                    // A cancel can race a successful operation. Only its target
                    // CQE retires the buffer, irrespective of completion order.
                    if (c.Result is not (0 or -NoEntry or -Already or -Canceled))
                        throw new Win32Exception(-c.Result);
                }
                else
                {
                    int result = c.Result switch
                    {
                        -Canceled or -WouldBlock or -PosixInterrupted => Retry,
                        < 0 => -1,
                        _ => c.Result
                    };
                    output[ready++] = Complete(c.Id, result);
                }
            }
        }
        finally
        {
            // Even a diagnostic failure must not replay earlier completions.
            Volatile.Write(ref head, unchecked(start + taken));
        }
        return ready;
    }

    public override void Dispose()
    {
#if RILL_RING_COUNTS
        Console.Error.WriteLine($"RING,{reads},{enters},{waits},{groups},{largest}");
#endif
        // The owner has drained every target before releasing the mappings.
        // Remaining eventfd and cancel CQEs hold no managed addresses.
        ring.Dispose();
        if (signal >= 0) Close(signal);
        signal = -1;
    }
}
