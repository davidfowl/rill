using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static Rill.Native;
namespace Rill;

// Standard 64-byte SQEs and 16-byte CQEs, Linux x64 and Arm64.
// Own the mappings only. Each driver supplies its own publication,
// completion and buffer lifetime rules.
internal sealed class RingMemory : IDisposable
{
    // Sizing policy for small rings. The kernel returns the actual counts.
    const int MinimumEntries = 64;

    // Linux io_uring ABI for the architectures checked below. Entry sizes
    // are in bytes and describe the standard (non-extended) ring format.
    const int SetupSyscall = 425;
    internal const int EnterSyscall = 426;
    const int ParameterBytes = 120, SubmissionBytes = 64, CompletionBytes = 16;
    const long CompletionMapOffset = 0x08000000, SubmissionMapOffset = 0x10000000;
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
        public InlineArray3<uint> Reserved; // __u32 resv[3] in io_uring_params
        public Offsets Sq, Cq;
    }
    [StructLayout(LayoutKind.Explicit, Size = SubmissionBytes)]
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
    nint sq, cq, entries;
    int sqBytes, cqBytes, entryBytes;

    // mmap is the only source of raw addresses. Borrow the exact mapped
    // range while this driver owns it. Stop all users before Dispose.
    unsafe Span<byte> View(nint address, int bytes)
    {
        ObjectDisposedException.ThrowIf(fd < 0, this);
        return new Span<byte>((void*)address, bytes);
    }

    internal Span<byte> Sq => View(sq, sqBytes);
    internal Span<byte> Cq => View(cq, cqBytes);
    internal Span<Submission> Slots => MemoryMarshal.Cast<byte, Submission>(View(entries, entryBytes));

    // Linux returns aligned byte offsets. Keep true references to mapped
    // head and tail words for acquire/release operations on the shared ring.
    internal static ref uint Word(Span<byte> ring, uint offset) =>
        ref MemoryMarshal.AsRef<uint>(ring[checked((int)offset)..]);
    internal static Span<uint> Indices(Span<byte> ring, Offsets offsets) =>
        MemoryMarshal.Cast<byte, uint>(ring[checked((int)offsets.ArrayOrFlags)..]);
    internal static Span<Completion> Completions(Span<byte> ring, Offsets offsets) =>
        MemoryMarshal.Cast<byte, Completion>(ring[checked((int)offsets.B)..]);

    nint Map(int len, long offset)
    {
        var address = mmap(0, (nuint)len, 3, 1, fd, offset);
        if (address == -1) throw new Win32Exception(Marshal.GetLastPInvokeError());
        return address;
    }

    internal RingMemory(int endpoints, uint flags = 0, uint completionEntries = 0)
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64) ||
           Marshal.SizeOf<Parameters>() != ParameterBytes || Marshal.SizeOf<Completion>() != CompletionBytes) throw new PlatformNotSupportedException();
        p.Flags = flags;
        if (completionEntries != 0)
        {
            p.Flags |= 1u << 3; // IORING_SETUP_CQSIZE
            p.CqCount = completionEntries;
        }
        fd = (int)Setup(SetupSyscall, Math.Max(MinimumEntries, endpoints), ref p);
        if (fd < 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        try
        {
            sqBytes = checked((int)(p.Sq.ArrayOrFlags + sizeof(uint) * p.SqCount));
            cqBytes = checked((int)(p.Cq.B + CompletionBytes * p.CqCount));
            entryBytes = checked((int)(SubmissionBytes * p.SqCount));
            bool single = (p.Features & 1) != 0;
            if (single) sqBytes = Math.Max(sqBytes, cqBytes);
            sq = Map(sqBytes, 0);
            cq = single ? sq : Map(cqBytes, CompletionMapOffset);
            entries = Map(entryBytes, SubmissionMapOffset);
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        if (fd < 0) return;
        if (entries != 0) munmap(entries, (nuint)entryBytes);
        if (cq != 0 && cq != sq) munmap(cq, (nuint)cqBytes);
        if (sq != 0) munmap(sq, (nuint)sqBytes);
        Close(fd);
        fd = -1;
    }
}
