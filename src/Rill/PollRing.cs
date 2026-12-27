using System.Runtime.InteropServices;
using System.ComponentModel;
using static Rill.Native;
namespace Rill;

// Linux x86-64, standard 64-byte SQEs and 16-byte CQEs. Submitters serialize
// publication and enter. The dedicated polling thread alone consumes the CQ.
internal sealed unsafe class PollRing : Poller
{
    const int Interrupted = 4, In = 1, Out = 4;
    [StructLayout(LayoutKind.Sequential)]
    struct Offsets
    {
        public uint Head, Tail, Mask, Entries, A, B, ArrayOrFlags, Reserved;
        public ulong User;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Parameters
    {
        public uint SqCount, CqCount, Flags, Cpu, Idle, Features, Wq;
        public fixed uint Reserved[3];
        public Offsets Sq, Cq;
    }
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    struct Submission
    {
        [FieldOffset(0)] public byte Opcode;
        [FieldOffset(4)] public int Fd;
        [FieldOffset(28)] public uint PollMask;
        [FieldOffset(32)] public ulong Id;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Completion { public ulong Id; public int Result; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)]
    struct PollFd { public int Fd; public short Events, Returned; }
    [DllImport("libc", EntryPoint = "syscall", SetLastError = true)]
    static extern long Setup(long syscall, long count, ref Parameters parameters);
    [DllImport("libc", EntryPoint = "syscall", SetLastError = true)]
    static extern long Enter(long syscall, long ring, long submit, long min, long flags, nint sig, long size);
    [DllImport("libc", SetLastError = true)] static extern nint mmap(nint addr, nuint len, int prot, int flags, int fd, long off);
    [DllImport("libc")] static extern int munmap(nint addr, nuint len);
    [DllImport("libc", SetLastError = true)] static extern int poll(ref PollFd fd, nuint count, int timeout);

    readonly object producer = new();
    Parameters p;
    int fd = -1, signal = -1;
    byte* sq;
    byte* cq;
    Submission* entries;
    nuint sqBytes, cqBytes, entryBytes;

    byte* Map(nuint len, long offset)
    {
        var address = mmap(0, len, 3, 1, fd, offset);
        if (address == -1) throw new Win32Exception(Marshal.GetLastPInvokeError());
        return (byte*)address;
    }

    internal PollRing(int endpoints)
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
           sizeof(Parameters) != 120 || sizeof(Completion) != 16) throw new PlatformNotSupportedException();
        fd = (int)Setup(425, Math.Max(64, endpoints), ref p);
        if (fd < 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        try
        {
            sqBytes = p.Sq.ArrayOrFlags + 4 * p.SqCount;
            cqBytes = p.Cq.B + 16 * p.CqCount;
            entryBytes = 64 * p.SqCount;
            bool single = (p.Features & 1) != 0;
            if (single) sqBytes = Math.Max(sqBytes, cqBytes);
            sq = Map(sqBytes, 0);
            cq = single ? sq : Map(cqBytes, 0x8000000);
            entries = (Submission*)Map(entryBytes, 0x10000000);
            signal = NewWake();
            Arm(signal, false, true, -1);
        }
        catch { Dispose(); throw; }
    }

    static void Publish(byte* ring, Offsets offsets, Submission* slots, int socketFd, uint mask, ulong id)
    {
        uint tail = *(uint*)(ring + offsets.Tail);
        if (tail - Volatile.Read(ref *(uint*)(ring + offsets.Head)) >= *(uint*)(ring + offsets.Entries))
            throw new IOException("Submission queue full");
        uint index = tail & *(uint*)(ring + offsets.Mask);
        slots[index] = new Submission { Opcode = 6, Fd = socketFd, PollMask = mask, Id = id };
        ((uint*)(ring + offsets.ArrayOrFlags))[index] = index;
        Volatile.Write(ref *(uint*)(ring + offsets.Tail), tail + 1);
    }

    internal override void Arm(nint fdValue, bool write, bool first = false, long key = 0)
    {
        lock (producer)
        {
            Publish(sq, p.Sq, entries, (int)fdValue, write ? 4u : 1u, unchecked((ulong)key));
            long result;
            do { result = Enter(426, fd, 1, 0, 0, 0, 0); }
            while (result < 0 && Marshal.GetLastPInvokeError() == Interrupted);
            if (result < 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
            if (result != 1) throw new IOException("Incomplete io_uring submission");
        }
    }

    static int Drain(byte* ring, Offsets offsets, Span<long> output)
    {
        uint head = *(uint*)(ring + offsets.Head);
        uint tail = Volatile.Read(ref *(uint*)(ring + offsets.Tail));
        int n = 0;
        while (head != tail && n < output.Length)
        {
            var c = ((Completion*)(ring + offsets.B))[head & *(uint*)(ring + offsets.Mask)];
            if (c.Result < 0) throw new Win32Exception(-c.Result);
            output[n++] = (long)c.Id;
            head++;
        }
        Volatile.Write(ref *(uint*)(ring + offsets.Head), head);
        return n;
    }

    int Receive(Span<long> output, int timeout)
    {
        int count = Drain(cq, p.Cq, output);
        if (count != 0 || timeout == 0) return count;
        var wait = new PollFd { Fd = fd, Events = In };
        int result = poll(ref wait, 1, timeout);
        if (result < 0 && Marshal.GetLastPInvokeError() == Interrupted) return 0;
        Check(result);
        if ((wait.Returned & 56) != 0) throw new IOException("Error polling io_uring fd");
        return Drain(cq, p.Cq, output);
    }

    internal override void Wake() => Signal(signal, true);
    internal override int Wait(Span<long> output, int timeout)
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
        if (fd < 0) return;
        if (entries != null) munmap((nint)entries, entryBytes);
        if (cq != null && cq != sq) munmap((nint)cq, cqBytes);
        if (sq != null) munmap((nint)sq, sqBytes);
        Close(fd);
        if (signal >= 0) Close(signal);
        fd = -1;
    }

    public static void LayoutTest()
    {
        byte* ring = stackalloc byte[128];
        new Span<byte>(ring, 128).Clear();
        var offsets = new Offsets { Head = 0, Tail = 4, Mask = 8, Entries = 12, ArrayOrFlags = 32, B = 48 };
        ((uint*)ring)[2] = 1;
        ((uint*)ring)[3] = 2;
        Submission* slots = stackalloc Submission[2];
        for (int i = 0; i < 6; i++)
        {
            ulong key = 0xabc1234500000000UL | (uint)i;
            Publish(ring, offsets, slots, 42, Out, key);
            var item = slots[i % 2];
            if (item.Opcode != 6 || item.Fd != 42 || item.Id != key || item.PollMask != Out ||
                ((uint*)(ring + 32))[i % 2] != i % 2) throw new Exception("Bad SQ entry");
            ((Completion*)(ring + 48))[i % 2] = new Completion { Id = item.Id, Result = In };
            Span<long> result = new long[1];
            if (Drain(ring, offsets, result) != 1 || result[0] != (long)item.Id)
                throw new Exception("Bad CQ entry");
        }
        Console.WriteLine("Synthetic io_uring queue wraparound passed.");
    }
}
