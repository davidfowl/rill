using System.ComponentModel;
using System.Runtime.InteropServices;
using Rill;
using static Rill.RingMemory;

namespace Lab;

// Benchmark client only. One issuer, one drained group at a time. The
// handle roots every buffer even across an interrupted io_uring_enter.
internal sealed class RingBatch : IDisposable
{
    const int SendBytes = 22, ReplyBytes = 18, Stride = SendBytes + ReplyBytes;
    const int Again = -11, Interrupted = -4;
    const uint DontWait = 0x40, NoSignal = 0x4000, GetEvents = 1;
    const uint SingleIssuer = 1 << 12, DeferTaskRun = 1 << 13;
    const byte Send = 26, Receive = 27;
    readonly RingMemory? ring;
    readonly bool readAhead;
    readonly int[] results;
    readonly Peer[] peers;
    readonly byte[] frames;
    GCHandle pin;
    int count, next;
    uint generation;
    bool outstanding;
    long groups, updates, enters, writeFallbacks, hits, partial, misses;

    internal RingBatch(int capacity, string driver)
    {
        if (capacity is < 1 or > 32) throw new ArgumentOutOfRangeException(nameof(capacity));
        peers = new Peer[capacity];
        results = new int[capacity * 2];
        frames = new byte[capacity * Stride];
        if (driver == "staged") return;
        readAhead = driver == "duplex";
        ring = new RingMemory(64, SingleIssuer | DeferTaskRun);
        try
        {
            pin = GCHandle.Alloc(frames, GCHandleType.Pinned);
            // Only this issuer writes the SQ. Identity mapping never changes.
            var indices = Indices(ring.Sq, ring.p.Sq);
            for (int i = 0; i < ring.p.SqCount; i++) indices[i] = (uint)i;
        }
        catch { ring.Dispose(); if (pin.IsAllocated) pin.Free(); throw; }
    }

    internal void Stage(Peer peer, long delta, ReadOnlySpan<byte> mask)
    {
        peers[count] = peer;
        peer.EncodeUpdate(frames.AsSpan(count * Stride, SendBytes), delta, mask);
        count++;
    }

    internal void Flush()
    {
        if (count == 0) return;
        groups++;
        updates += count;
        if (ring == null)
        {
            for (int i = 0; i < count; i++)
                peers[i].Send(frames.AsSpan(i * Stride, SendBytes));
            return;
        }

        int operations = readAhead ? 2 * count : count;
        ref var p = ref ring.p;
        var sq = ring.Sq;
        var cq = ring.Cq;
        var slots = ring.Slots;
        ref uint tail = ref Word(sq, p.Sq.Tail);
        uint start = tail;
        if (start != Volatile.Read(ref Word(sq, p.Sq.Head)))
            throw new IOException("Undrained submission queue");
        ulong tag = (ulong)++generation << 32;
        ulong address = (ulong)pin.AddrOfPinnedObject();
        for (int i = 0; i < operations; i++)
        {
            bool read = i >= count;
            int index = read ? i - count : i;
            slots[(int)((start + (uint)i) & (p.SqCount - 1))] = new Submission
            {
                Opcode = read ? Receive : Send,
                Fd = checked((int)peers[index].Fd),
                Address = address + (uint)(index * Stride + (read ? SendBytes : 0)),
                Length = (uint)(read ? ReplyBytes : SendBytes),
                OperationFlags = read ? DontWait : DontWait | NoSignal,
                Id = tag | (uint)i
            };
        }
        outstanding = true;
        Volatile.Write(ref tail, start + (uint)operations);
        ref uint cqHead = ref Word(cq, p.Cq.Head);
        ref uint cqTail = ref Word(cq, p.Cq.Tail);
        uint head = cqHead;
        // No cross-operation dependency. A premature receive may report
        // EAGAIN. Waiting on it here would deadlock a short write.
        do
        {
            uint pending = tail - Volatile.Read(ref Word(sq, p.Sq.Head));
            if (pending > operations) throw new IOException("Invalid submission head");
            enters++;
            long n = Enter(EnterSyscall, ring.fd, pending, operations, GetEvents, 0, 0);
            if (n < 0 && Marshal.GetLastPInvokeError() != -Interrupted)
                throw new Win32Exception(Marshal.GetLastPInvokeError());
        } while (Volatile.Read(ref cqTail) - head < operations);
        if (Volatile.Read(ref cqTail) - head != operations)
            throw new IOException("Unexpected completion count");
        var entries = Completions(cq, p.Cq);
        ulong seen = 0;
        for (int i = 0; i < operations; i++)
            Accept(entries[(int)((head + (uint)i) & (p.CqCount - 1))], tag, results.AsSpan(0, operations), ref seen);
        Volatile.Write(ref cqHead, head + (uint)operations);
        outstanding = false;

        for (int i = 0; i < count; i++)
        {
            int sent = results[i];
            if (sent == SendBytes) continue;
            writeFallbacks++;
            int offset = Progress(sent, SendBytes);
            peers[i].Send(frames.AsSpan(i * Stride + offset, SendBytes - offset));
        }
    }

    internal static void Accept(Completion c, ulong tag, Span<int> results, ref ulong seen)
    {
        ulong index = c.Id ^ tag;
        if (index >= (ulong)results.Length || c.Flags != 0 || (seen & (1UL << (int)index)) != 0)
            throw new IOException("Unexpected ring completion");
        seen |= 1UL << (int)index;
        results[(int)index] = c.Result;
    }

    internal static int Progress(int n, int length)
    {
        if (n is Again or Interrupted) return 0;
        if (n < 0) throw new Win32Exception(-n);
        if (n == 0) throw new EndOfStreamException();
        if (n > length) throw new IOException("Oversized ring result");
        return n;
    }

    internal void Verify(Peer peer)
    {
        if (next >= count || peer != peers[next]) throw new IOException("Batch FIFO mismatch");
        if (readAhead)
        {
            var reply = frames.AsSpan(next * Stride + SendBytes, ReplyBytes);
            int n = Progress(results[count + next], ReplyBytes);
            if (n == ReplyBytes) hits++;
            else
            {
                if (n == 0) misses++;
                else partial++;
                peer.Read(reply[n..]);
            }
            peer.CheckState(reply);
        }
        else peer.Verify();
        if (++next == count) count = next = 0;
    }

    internal void Reset()
    {
        if (count != 0 || outstanding) throw new IOException("Incomplete batch");
        groups = updates = enters = writeFallbacks = hits = partial = misses = 0;
    }

    internal void Report(int lane, long verified)
    {
        if (count != 0 || outstanding || updates != verified ||
            hits + partial + misses != (readAhead ? updates : 0))
            throw new IOException("Unverified ring operations");
        Console.Error.WriteLine(string.Join(",", "BATCH", lane, groups, updates, enters,
            writeFallbacks, hits, partial, misses));
    }

    public void Dispose()
    {
        ring?.Dispose();
        // A fatal submission error aborts the benchmark. A close can
        // retire outstanding I/O asynchronously, so on that path keep
        // the bounded pin alive until the failing process exits.
        if (pin.IsAllocated && !outstanding) pin.Free();
    }
}
