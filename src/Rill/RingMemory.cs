using System.Runtime.InteropServices;
using System.ComponentModel;
using static Rill.Native;
namespace Rill;

// Standard 64-byte SQEs and 16-byte CQEs, Linux x64 and Arm64.
// Own the mappings only. Each driver supplies its own publication,
// completion and buffer lifetime rules.
internal sealed unsafe class RingMemory : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Offsets
    {
        public uint Head, Tail, Mask, Entries, A, B, ArrayOrFlags, Reserved;
        public ulong User;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Parameters
    {
        public uint SqCount, CqCount, Flags, Cpu, Idle, Features, Wq;
        public fixed uint Reserved[3];
        public Offsets Sq, Cq;
    }
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    internal struct Submission
    {
        [FieldOffset(0)] public byte Opcode;
        [FieldOffset(4)] public int Fd;
        [FieldOffset(16)] public ulong Address;
        [FieldOffset(24)] public uint Length;
        [FieldOffset(28)] public uint OperationFlags;
        [FieldOffset(32)] public ulong Id;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Completion { public ulong Id; public int Result; public uint Flags; }
    [DllImport("libc", EntryPoint = "syscall", SetLastError = true)]
    static extern long Setup(long syscall, long count, ref Parameters parameters);
    [DllImport("libc", EntryPoint = "syscall", SetLastError = true)]
    internal static extern long Enter(long syscall, long ring, long submit, long min, long flags, nint sig, long size);
    [DllImport("libc", SetLastError = true)] static extern nint mmap(nint addr, nuint len, int prot, int flags, int fd, long off);
    [DllImport("libc")] static extern int munmap(nint addr, nuint len);
    internal Parameters p;
    internal int fd = -1;
    internal byte* sq;
    internal byte* cq;
    internal Submission* entries;
    nuint sqBytes, cqBytes, entryBytes;

    byte* Map(nuint len, long offset)
    {
        var address = mmap(0, len, 3, 1, fd, offset);
        if (address == -1) throw new Win32Exception(Marshal.GetLastPInvokeError());
        return (byte*)address;
    }

    internal RingMemory(int endpoints, uint flags = 0)
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64) ||
           sizeof(Parameters) != 120 || sizeof(Completion) != 16) throw new PlatformNotSupportedException();
        p.Flags = flags;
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
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        if (fd < 0) return;
        if (entries != null) munmap((nint)entries, entryBytes);
        if (cq != null && cq != sq) munmap((nint)cq, cqBytes);
        if (sq != null) munmap((nint)sq, sqBytes);
        Close(fd);
        fd = -1;
    }
}
