using System.Runtime.InteropServices;
using Rill;
using static System.Diagnostics.Stopwatch;

static partial class PollerStudy
{
    // Linux. Compare the work done after the handshake. The last case
    // moves TCP_NODELAY to the listener before establishing connections.
    [DllImport("libc", SetLastError = true)] static extern int accept(int fd, nint addr, nint len);
    [DllImport("libc", SetLastError = true)] static extern int fcntl(int fd, int cmd, int value);
    [DllImport("libc", SetLastError = true)] static extern int ioctl(int fd, nuint cmd, ref uint value);
    [DllImport("libc", SetLastError = true)] static extern int fcntl(int fd, int cmd);
    [DllImport("libc", SetLastError = true)] static extern int getsockopt(int fd, int level, int name, out int value, ref int len);

    // Preserve the original accept + fcntl + ioctl control.
    static int SeparateAccept(int listener)
    {
        int fd = Native.Check(accept(listener, 0, 0));
        try
        {
            Native.Check(fcntl(fd, 2, 1));
            uint mode = 1;
            Native.Check(ioctl(fd, 0x5421, ref mode));
            Native.Option(fd, 6, 1, 1);
            return fd;
        }
        catch { Native.Close(fd); throw; }
    }

    static void CompareAccept(int run)
    {
        const int Count = 16;
        nint listener = Native.Listen(0, false, out int port);
        const int NonBlocking = 0x800;
        long[][] ticks = [new long[Samples], new long[Samples], new long[Samples]];
        try
        {
            for (int i = -Warm; i < Samples; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    int method = (i + Warm + j + run) % 3;
                    Native.Option(listener, 6, 1, method == 2 ? 1 : 0);
                    var clients = new List<nint>(Count);
                    var sockets = new List<nint>(Count);
                    try
                    {
                        for (int k = 0; k < Count; k++) clients.Add(Native.Connect(port));
                        long start = GetTimestamp();
                        for (int k = 0; k < Count; k++)
                        {
                            nint fd = method == 0 ? SeparateAccept((int)listener) : Native.Accept(listener);
                            Check(fd != -1);
                            sockets.Add(fd);
                            if (method == 1) Native.Option(fd, 6, 1, 1);
                        }
                        if (i >= 0) ticks[method][i] = GetTimestamp() - start;
                        foreach (nint socket in sockets)
                        {
                            int fd = (int)socket;
                            Check((Native.Check(fcntl(fd, 1)) & 1) != 0);
                            Check((Native.Check(fcntl(fd, 3)) & NonBlocking) != 0);
                            int len = 4;
                            Check(getsockopt(fd, 6, 1, out int value, ref len) == 0 && len == 4 && value == 1);
                        }
                    }
                    finally
                    {
                        foreach (var fd in clients) Native.Close(fd);
                        foreach (var fd in sockets) Native.Close(fd);
                    }
                }
            }
        }
        finally { Native.Close(listener); }
        Print("accept", Count, run, Count, 0, ticks[0]);
        Print("accept4", Count, run, Count, 0, ticks[1]);
        Print("accept4-inherit", Count, run, Count, 0, ticks[2]);
    }

    // Darwin. Replay the same one-shot read registrations, changing only
    // whether they travel individually or in the wait's changelist.
    [StructLayout(LayoutKind.Sequential)]
    struct Change
    {
        public nint Ident;
        public short Filter;
        public ushort Flags;
        public uint FilterFlags;
        public nint Data, Token;
    }

    [DllImport("libc", SetLastError = true)] static extern int kqueue();
    [StructLayout(LayoutKind.Sequential)]
    struct Timeout { public long Seconds, Nanoseconds; }

    // A null list is distinct from a borrowed span. Keep those native
    // signatures separate so a missing list never needs a dummy reference.
    [DllImport("libc", SetLastError = true)]
    static extern int kevent(int kq, nint changes, int n, ref Change events, int max, in Timeout timeout);
    [DllImport("libc", SetLastError = true)]
    static extern int kevent(int kq, in Change changes, int n, nint events, int max, nint timeout);
    [DllImport("libc", SetLastError = true)]
    static extern int kevent(int kq, in Change changes, int n, ref Change events, int max, in Timeout timeout);

    [StructLayout(LayoutKind.Sequential)]
    struct Change64
    {
        public Change Standard;
        public ulong Ext0, Ext1;
    }

    [DllImport("libc", SetLastError = true)]
    static extern int kevent64(int kq, nint changes, int n, ref Change64 events, int max, uint flags, in Timeout timeout);
    [DllImport("libc", SetLastError = true)]
    static extern int kevent64(int kq, nint changes, int n, ref Change64 events, int max, uint flags, nint timeout);
    [DllImport("libc", SetLastError = true)]
    static extern int kevent64(int kq, in Change64 changes, int n, nint events, int max, uint flags, nint timeout);
    [DllImport("libc", SetLastError = true)]
    static extern int kevent64(int kq, in Change64 changes, int n, ref Change64 events, int max, uint flags, nint timeout);

    static void CompareImmediate(int run)
    {
        const int Ops = 32;
        const uint Immediate = 1;
        Check(Marshal.SizeOf<Change>() == 32 && Marshal.SizeOf<Change64>() == 48);
        long[][] ticks = [new long[Samples], new long[Samples], new long[Samples]];
        Timeout zero = default;
        Span<Change> events = stackalloc Change[64];
        Span<Change64> wide = stackalloc Change64[64];
        int legacy = Native.Check(kqueue()), modern = -1;
        try
        {
            modern = Native.Check(kqueue());
            for (int i = -Warm; i < Samples; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    int method = (i + Warm + j + run) % 3;
                    long start = GetTimestamp();
                    for (int k = 0; k < Ops; k++)
                    {
                        int n = method switch
                        {
                            0 => kevent(legacy, 0, 0, ref events[0], 64, in zero),
                            1 => kevent64(modern, 0, 0, ref wide[0], 64, 0, in zero),
                            _ => kevent64(modern, 0, 0, ref wide[0], 64, Immediate, 0)
                        };
                        Check(n == 0);
                    }
                    if (i >= 0) ticks[method][i] = GetTimestamp() - start;
                }
            }
            // Verify that the immediate wait can actually return a ready event.
            Change64 user = new() { Standard = new Change { Filter = -10, Flags = 0x21, Token = 7 } };
            Check(kevent64(modern, in user, 1, 0, 0, 0, 0) == 0);
            user.Standard.Flags = 0;
            user.Standard.FilterFlags = 0x01000000;
            Check(kevent64(modern, in user, 1, ref wide[0], 64, Immediate, 0) == 1);
            Check(wide[0].Standard.Filter == -10 && wide[0].Standard.Token == 7 && (wide[0].Standard.Flags & 0x4000) == 0);
        }
        finally
        {
            Native.Close(legacy);
            if (modern >= 0) Native.Close(modern);
        }
        Print("kevent-zero", 0, run, Ops, 0, ticks[0]);
        Print("kevent64-zero", 0, run, Ops, 0, ticks[1]);
        Print("kevent64-now", 0, run, Ops, 0, ticks[2]);
    }

    static void CompareChanges(int run)
    {
        const int Count = 64;
        using var pairs = new Pairs(Count);
        Span<Change> changes = stackalloc Change[Count];
        Span<Change> events = stackalloc Change[Count];
        Timeout zero = default;
        long[][] ticks = [new long[Samples], new long[Samples]];
        for (int i = 0; i < Count; i++)
        {
            changes[i] = new Change { Ident = pairs.Servers[i], Filter = -1, Flags = 0x11, Token = (nint)Key(i) };
            Check(Native.Write(pairs.Clients[i], "x"u8) == 1);
        }
        int queue = Native.Check(kqueue());
        try
        {
            // All sockets must stay readable across both variants.
            Span<byte> data = stackalloc byte[1];
            foreach (var fd in pairs.Servers)
            {
                long deadline = GetTimestamp() + Frequency;
                while (Native.Read(fd, data, 2) != 1)
                    Check(Native.Again(Native.Error) && GetTimestamp() < deadline);
            }
            for (int i = -Warm; i < Samples; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    int method = (i + j + run) & 1;
                    long start = GetTimestamp();
                    if (method == 0)
                        for (int k = 0; k < Count; k++)
                            Check(kevent(queue, in changes[k], 1, 0, 0, 0) == 0);
                    int n = Native.Check(method == 0
                        ? kevent(queue, 0, 0, ref events[0], Count, in zero)
                        : kevent(queue, in changes[0], Count, ref events[0], Count, in zero));
                    if (i >= 0) ticks[method][i] = GetTimestamp() - start;
                    Check(n == Count);
                    ulong seen = 0;
                    for (int k = 0; k < n; k++)
                    {
                        int index = (int)events[k].Token - 1;
                        Check((uint)index < Count && events[k].Token == Key(index) &&
                              events[k].Ident == pairs.Servers[index] && events[k].Filter == -1 &&
                              (events[k].Flags & 0x4000) == 0 && events[k].Data > 0);
                        seen |= 1UL << index;
                    }
                    Check(seen == ulong.MaxValue);
                }
            }
        }
        finally { Native.Close(queue); }
        Print("kevent-single", Count, run, Count, 0, ticks[0]);
        Print("kevent-batch", Count, run, Count, 0, ticks[1]);
    }
}
