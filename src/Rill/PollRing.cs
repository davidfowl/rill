using System.Runtime.InteropServices;
using System.ComponentModel;
using static Rill.Native;
using static Rill.RingMemory;
namespace Rill;

// Linux x86-64, standard 64-byte SQEs and 16-byte CQEs. Submitters serialize
// publication and enter. The dedicated polling thread alone consumes the CQ.
internal sealed class PollRing : Poller
{
    const int Interrupted = 4, In = 1, Out = 4;
    const byte PollAdd = 6; // IORING_OP_POLL_ADD
    const int PollErrors = 0x08 | 0x10 | 0x20; // POLLERR | POLLHUP | POLLNVAL
    [StructLayout(LayoutKind.Sequential)]
    struct PollFd { public int Fd; public short Events, Returned; }
    [DllImport("libc", SetLastError = true)] static extern int poll(ref PollFd fd, nuint count, int timeout);

    readonly object producer = new();
    readonly RingMemory ring;
    int signal = -1;

    internal PollRing(int endpoints)
    {
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException();
        ring = new RingMemory(endpoints);
        try
        {
            signal = NewWake();
            Arm(signal, false, true, -1);
        }
        catch { Dispose(); throw; }
    }

    static void Publish(Span<byte> ring, Offsets offsets, Span<Submission> slots, int socketFd, uint mask, ulong id)
    {
        uint tail = Word(ring, offsets.Tail);
        if (tail - Volatile.Read(ref Word(ring, offsets.Head)) >= Word(ring, offsets.Entries))
            throw new IOException("Submission queue full");
        int index = checked((int)(tail & Word(ring, offsets.Mask)));
        slots[index] = new Submission { Opcode = PollAdd, Fd = socketFd, OperationFlags = mask, Id = id };
        Indices(ring, offsets)[index] = (uint)index;
        Volatile.Write(ref Word(ring, offsets.Tail), tail + 1);
    }

    internal override void Arm(nint fdValue, bool write, bool first = false, long key = 0)
    {
        lock (producer)
        {
            Publish(ring.Sq, ring.p.Sq, ring.Slots, (int)fdValue, write ? (uint)Out : In, unchecked((ulong)key));
            long result;
            do { result = Enter(EnterSyscall, ring.fd, 1, 0, 0, 0, 0); }
            while (result < 0 && Marshal.GetLastPInvokeError() == Interrupted);
            if (result < 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
            if (result != 1) throw new IOException("Incomplete io_uring submission");
        }
    }

    static int Drain(Span<byte> ring, Offsets offsets, Span<long> output)
    {
        uint head = Word(ring, offsets.Head);
        uint tail = Volatile.Read(ref Word(ring, offsets.Tail));
        var entries = Completions(ring, offsets);
        uint mask = Word(ring, offsets.Mask);
        int n = 0;
        while (head != tail && n < output.Length)
        {
            var c = entries[(int)(head & mask)];
            if (c.Result < 0) throw new Win32Exception(-c.Result);
            output[n++] = (long)c.Id;
            head++;
        }
        Volatile.Write(ref Word(ring, offsets.Head), head);
        return n;
    }

    int Receive(Span<long> output, int timeout)
    {
        int count = Drain(ring.Cq, ring.p.Cq, output);
        if (count != 0 || timeout == 0) return count;
        var wait = new PollFd { Fd = ring.fd, Events = In };
        int result = poll(ref wait, 1, timeout);
        if (result < 0 && Marshal.GetLastPInvokeError() == Interrupted) return 0;
        Check(result);
        if ((wait.Returned & PollErrors) != 0) throw new IOException("Error polling io_uring fd");
        return Drain(ring.Cq, ring.p.Cq, output);
    }

    internal override void Wake() => Signal(signal, true);
    internal override int Wait(Span<long> output, int timeout, Span<byte> scratch)
    {
        int n = Receive(output, Ms(timeout)), ready = 0;
        for (int i = 0; i < n; i++)
        {
            if (output[i] != -1) output[ready++] = output[i];
            else { Signal(signal, false); Arm(signal, false, true, -1); }
        }
        return ready;
    }

    public override void Dispose()
    {
        ring.Dispose();
        if (signal >= 0) Close(signal);
        signal = -1;
    }

    public static void LayoutTest()
    {
        // Synthetic layout with two entries so three passes force wraparound.
        const int RingBytes = 128, Capacity = 2;
        Span<byte> ring = stackalloc byte[RingBytes];
        ring.Clear();
        var offsets = new Offsets { Head = 0, Tail = 4, Mask = 8, Entries = 12, ArrayOrFlags = 32, B = 48 };
        Word(ring, offsets.Mask) = Capacity - 1;
        Word(ring, offsets.Entries) = Capacity;
        Span<Submission> slots = stackalloc Submission[Capacity];
        Span<long> result = stackalloc long[1];
        for (int i = 0; i < 3 * Capacity; i++)
        {
            ulong key = 0xabc1234500000000UL | (uint)i;
            Publish(ring, offsets, slots, 42, Out, key);
            int index = i % Capacity;
            var item = slots[index];
            if (item.Opcode != 6 || item.Fd != 42 || item.Id != key || item.OperationFlags != Out ||
                Indices(ring, offsets)[index] != index) throw new Exception("Bad SQ entry");
            Completions(ring, offsets)[index] = new Completion { Id = item.Id, Result = In };
            if (Drain(ring, offsets, result) != 1 || result[0] != (long)item.Id)
                throw new Exception("Bad CQ entry");
        }
        Console.WriteLine("Synthetic io_uring queue wraparound passed.");
    }
}
