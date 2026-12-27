using System.Buffers;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Rill;

/// <summary>An immutable snapshot for repeated sends. Prepare off the event loop.
/// Keep alive until all sends complete. Linux can send directly from anonymous
/// file pages. Other hosts use a single owned array.</summary>
public sealed class SharedPayload : IDisposable
{
    readonly SafeFileHandle? file;
    readonly byte[]? bytes;
    volatile bool disposed;
    public int Length { get; }
    public bool UsesSendFile => file != null;

    public SharedPayload(ReadOnlySpan<byte> data) : this(data, OperatingSystem.IsLinux()) { }

    internal SharedPayload(ReadOnlySpan<byte> data, bool useFile)
    {
        ArgumentOutOfRangeException.ThrowIfZero(data.Length);
        Length = data.Length;
        if (useFile) file = CreateFile(data);
        if (file == null) bytes = data.ToArray();
    }

    // No public descriptor or disk I/O. Each send supplies its own offset.
    [DllImport("libc", SetLastError = true)]
    static extern int memfd_create(string name, uint flags);
    [DllImport("libc", SetLastError = true)]
    static extern unsafe nint write(SafeFileHandle fd, byte* data, nuint length);
    [DllImport("libc", SetLastError = true)]
    static extern nint sendfile(int socket, SafeFileHandle source, ref long offset, nuint count);

    static unsafe SafeFileHandle? CreateFile(ReadOnlySpan<byte> data)
    {
        int fd;
        try { fd = memfd_create("rill-payload", 1); } // MFD_CLOEXEC
        catch (EntryPointNotFoundException) { return null; }
        if (fd < 0)
        {
            if (Native.Error is 1 or 38) return null; // Policy or kernel without memfd.
            Native.Check(fd);
        }
        var handle = new SafeFileHandle(fd, ownsHandle: true);
        try
        {
            fixed (byte* start = data)
            {
                int index = 0;
                while (index < data.Length)
                {
                    int n = (int)write(handle, start + index, (nuint)(data.Length - index));
                    if (n < 0 && Native.Error == 4) continue;
                    if (Native.Check(n) == 0) throw new IOException("Short payload write");
                    index += n;
                }
            }
            return handle;
        }
        catch { handle.Dispose(); throw; }
    }

    internal object Storage
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return file != null ? file : bytes!;
        }
    }

    internal static int Send(nint socket, SafeFileHandle source, int start, int count)
    {
        long offset = start;
        int n;
        do { n = (int)sendfile((int)socket, source, ref offset, (nuint)count); }
        while (n < 0 && Native.Error == 4);
        return n;
    }

    public void Dispose()
    {
        disposed = true;
        file?.Dispose();
    }
}

// A byte array, memory manager or file handle plus a range. Same size as
// ReadOnlyMemory<byte>. Preserve the original manager for the whole borrow.
internal struct PendingWrite
{
    object? source;
    int start;
    internal int Length { readonly get; private set; }
    internal readonly bool IsEmpty => Length == 0;

    internal void Set(ReadOnlyMemory<byte> memory)
    {
        if (MemoryMarshal.TryGetMemoryManager<byte, MemoryManager<byte>>(memory, out var manager, out start, out int length))
        {
            source = manager;
            Length = length;
        }
        else if (MemoryMarshal.TryGetArray(memory, out var array))
        {
            Set(array.Array!, array.Offset, array.Count);
        }
        else throw new ArgumentException("Unsupported byte memory.", nameof(memory));
    }

    internal void Set(byte[] bytes, int offset, int length)
    {
        source = bytes;
        start = offset;
        Length = length;
    }

    internal void Set(SharedPayload payload, int offset, int length)
    {
        source = payload.Storage;
        start = offset;
        Length = length;
    }

    internal readonly ReadOnlySpan<byte> Span => source is byte[] a
        ? a.AsSpan(start, Length)
        : ((MemoryManager<byte>)source!).GetSpan().Slice(start, Length);

    internal readonly int Send(nint socket, int size)
    {
        if (source is byte[] a) return Native.Write(socket, a.AsSpan(start, size));
        if (source is SafeFileHandle fd) return SharedPayload.Send(socket, fd, start, size);
        return Native.Write(socket, Span[..size]);
    }

    internal void Advance(int count)
    {
        if (count == Length) { this = default; return; }
        start += count;
        Length -= count;
    }
}
