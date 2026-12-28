using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Buffers.Binary;
namespace Rill;

// Only the IPv4 stream subset. All accepted descriptors are nonblocking.
// SOCKET is pointer-sized on Windows, while POSIX file descriptors are int.
internal static unsafe class Native
{
    internal static readonly bool Win = OperatingSystem.IsWindows();
    internal static readonly bool Mac = OperatingSystem.IsMacOS();
    const string Lib = "rill-sockets";
    const int LinuxCloseOnExec = 0x80000;
    const int LinuxFlags = 0x800 | LinuxCloseOnExec; // SOCK_NONBLOCK | SOCK_CLOEXEC

    [StructLayout(LayoutKind.Sequential)]
    internal struct Address
    {
        public ushort Family, Port;
        public uint Ip;
        public ulong Padding;
        public Address(int port, bool any = false)
        {
            Family = Mac ? (ushort)0x210 : (ushort)2;
            Port = BinaryPrimitives.ReverseEndianness(checked((ushort)port));
            Ip = any ? 0u : 0x0100007fu;
        }
    }
    static Native()
    {
        if (!BitConverter.IsLittleEndian || !Environment.Is64BitProcess ||
            !(Win || Mac || OperatingSystem.IsLinux())) throw new PlatformNotSupportedException();
        nint handle = NativeLibrary.Load(Win ? "ws2_32.dll" : Mac ? "/usr/lib/libSystem.B.dylib" : "libc.so.6");
        NativeLibrary.SetDllImportResolver(typeof(Native).Assembly, (name, _, _) => name == Lib ? handle : 0);
        if (Win)
        {
            byte* data = stackalloc byte[512];
            int error = WSAStartup(0x202, data);
            if (error != 0) throw new Win32Exception(error);
        }
    }
    [DllImport(Lib)] static extern int WSAStartup(ushort version, byte* data);
    [DllImport(Lib, SetLastError = true)] static extern nint socket(int af, int type, int protocol);
    [DllImport(Lib, SetLastError = true)] static extern int bind(nint s, ref Address address, int size);
    [DllImport(Lib, SetLastError = true)] static extern int listen(nint s, int backlog);
    [DllImport(Lib, SetLastError = true)] static extern nint accept(nint s, nint address, nint length);
    [DllImport(Lib, SetLastError = true)] static extern int accept4(int s, nint address, nint length, int flags);
    [DllImport(Lib, SetLastError = true)] static extern int connect(nint s, ref Address address, int size);
    [StructLayout(LayoutKind.Sequential)]
    struct PollFd { public int Fd; public short Events, Returned; }
    [DllImport(Lib, SetLastError = true)] static extern int poll(ref PollFd fd, nuint count, int timeout);
    [DllImport(Lib, SetLastError = true)] static extern int getsockopt(int s, int level, int key, out int value, ref int len);
    [DllImport(Lib, SetLastError = true)] static extern int getsockname(nint s, ref Address address, ref int len);
    [DllImport(Lib, SetLastError = true)] static extern int setsockopt(nint s, int level, int key, void* value, int len);
    [DllImport(Lib, SetLastError = true)] static extern int ioctlsocket(nint s, uint code, ref uint mode);
    [DllImport(Lib, SetLastError = true)] static extern int ioctl(int s, nuint code, ref uint mode);
    [DllImport(Lib, SetLastError = true)] static extern int fcntl(int s, int cmd, int arg);
    // Darwin arm64 passes variadic arguments on the stack after the fixed arguments.
    [DllImport(Lib, EntryPoint = "fcntl", SetLastError = true)]
    static extern int DarwinFcntl(int s, int cmd, nint a, nint b, nint c, nint d, nint e, nint f, int arg);
    [DllImport(Lib, EntryPoint = "ioctl", SetLastError = true)]
    static extern int DarwinIoctl(int s, nuint cmd, nint a, nint b, nint c, nint d, nint e, nint f, ref uint mode);
    [DllImport(Lib, SetLastError = true)] static extern int recv(nint s, byte* p, nuint len, int flags);
    [DllImport(Lib, SetLastError = true)] static extern int send(nint s, byte* p, nuint len, int flags);
    [DllImport(Lib, SetLastError = true)] internal static extern int shutdown(nint fd, int how);
    [DllImport(Lib)] static extern int closesocket(nint s);
    [DllImport(Lib)] static extern int close(int s);

    internal static int Error => Marshal.GetLastPInvokeError();
    internal static int Check(int value)
    {
        if (value < 0) throw new Win32Exception(Error);
        return value;
    }
    internal static void Close(nint s)
    {
        if (Win) closesocket(s); else close((int)s);
    }
    static nint Handle(nint value) => Win ? value : (nint)(int)value;
    internal static bool Again(int code) => code == (Win ? 10035 : Mac ? 35 : 11);
    internal static void Option(nint fd, int level, int key, int value) =>
        Check(setsockopt(fd, level, key, &value, 4));

    static void Configure(nint fd, bool async)
    {
        bool armMac = Mac && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        if (armMac) Check(DarwinFcntl((int)fd, 2, 0, 0, 0, 0, 0, 0, 1));
        else if (!Win) Check(fcntl((int)fd, 2, 1)); // FD_CLOEXEC
        if (Mac) Option(fd, 65535, 0x1022, 1); // SO_NOSIGPIPE
        if (!async) return;
        uint mode = 1;
        if (Win) Check(ioctlsocket(fd, 0x8004667e, ref mode));
        else if (armMac) Check(DarwinIoctl((int)fd, 0x8004667eu, 0, 0, 0, 0, 0, 0, ref mode));
        else Check(ioctl((int)fd, Mac ? 0x8004667eu : 0x5421u, ref mode));
    }
    internal static nint Listen(int port, bool any, out int actual)
    {
        var addr = new Address(port, any);
        nint fd = Handle(socket(2, OperatingSystem.IsLinux() ? 1 | LinuxFlags : 1, 6));
        if (fd == -1) throw new Win32Exception(Error);
        try
        {
            // Linux copies TCP_NODELAY into each child. Configure it before
            // the first SYN so even the first accepted stream inherits it.
            if (OperatingSystem.IsLinux()) Option(fd, 6, 1, 1);
            else Configure(fd, true);
            if (!Win) Option(fd, Mac ? 65535 : 1, Mac ? 4 : 2, 1);
            Check(bind(fd, ref addr, 16));
            Check(listen(fd, 512));
            int len = 16;
            Check(getsockname(fd, ref addr, ref len));
            actual = BinaryPrimitives.ReverseEndianness(addr.Port);
            return fd;
        }
        catch { Close(fd); throw; }
    }
    // Linux can surface a pending network error on the new connection at
    // accept time. Let the acceptor rearm. Keep listener and resource errors fatal.
    internal static bool RetryAccept(int code)
    {
        if (Win) return code is 10035 or 10053 or 10054;
        if (Mac) return code is 4 or 35 or 53;
        return code is 4 or 11 or 103 or 104 // EINTR, EAGAIN, ECONNABORTED, ECONNRESET
            or 100 or 71 or 92 or 112      // ENETDOWN, EPROTO, ENOPROTOOPT, EHOSTDOWN
            or 64 or 113 or 95 or 101;      // ENONET, EHOSTUNREACH, EOPNOTSUPP, ENETUNREACH
    }

    internal static nint Accept(nint listener)
    {
        // Accepted sockets do not inherit O_NONBLOCK on Linux. Set both
        // descriptor flags at creation, including across a concurrent exec.
        nint fd = OperatingSystem.IsLinux()
            ? accept4((int)listener, 0, 0, LinuxFlags)
            : Handle(accept(listener, 0, 0));
        if (fd == -1)
        {
            int code = Error;
            if (RetryAccept(code)) return -1;
            throw new Win32Exception(code);
        }
        if (OperatingSystem.IsLinux()) return fd;
        try
        {
            Configure(fd, true);
            Option(fd, 6, 1, 1); // TCP_NODELAY
            return fd;
        }
        catch { Close(fd); throw; }
    }

    // Blocking loopback peer for the external load generator and protocol tests.
    internal static nint Connect(int port)
    {
        var addr = new Address(port);
        nint fd = Handle(socket(2, OperatingSystem.IsLinux() ? 1 | LinuxCloseOnExec : 1, 6));
        if (fd == -1) throw new Win32Exception(Error);
        try
        {
            if (!OperatingSystem.IsLinux()) Configure(fd, false);
            if (Win)
            {
                Option(fd, 65535, 0x1005, 15000);
                Option(fd, 65535, 0x1006, 15000);
            }
            else
            {
                long* tv = stackalloc long[2] { 15, 0 };
                Check(setsockopt(fd, Mac ? 65535 : 1, Mac ? 0x1005 : 21, tv, 16));
                Check(setsockopt(fd, Mac ? 65535 : 1, Mac ? 0x1006 : 20, tv, 16));
            }
            long deadline = Environment.TickCount64 + 15_000;
            if (connect(fd, ref addr, 16) < 0)
            {
                int code = Error;
                if (Win || code != 4) throw new Win32Exception(code);
                FinishConnect((int)fd, deadline);
            }
            Option(fd, 6, 1, 1);
            return fd;
        }
        catch { Close(fd); throw; }
    }
    // POSIX leaves the connection attempt in progress after EINTR. Retrying
    // connect or creating a second socket can duplicate a peer admission.
    internal static void FinishConnect(int fd, long deadline)
    {
        var wait = new PollFd { Fd = fd, Events = 4 }; // POLLOUT
        while (true)
        {
            long remaining = deadline - Environment.TickCount64;
            if (remaining <= 0) throw new TimeoutException("Loopback connect timed out");
            int result = poll(ref wait, 1, (int)remaining);
            if (result < 0 && Error == 4) continue;
            if (Check(result) == 0) throw new TimeoutException("Loopback connect timed out");
            // A failed connection can also become writable. Read SO_ERROR.
            int len = sizeof(int);
            int rc = getsockopt(fd, Mac ? 65535 : 1, Mac ? 0x1007 : 4, out int error, ref len);
            if (rc < 0 && Error == 4) continue;
            Check(rc);
            if (error != 0) throw new Win32Exception(error);
            return;
        }
    }
    internal static int Read(nint fd, Span<byte> bytes, int flags = 0)
    {
        fixed (byte* p = bytes)
        {
#if RILL_TIMING
            var stamp = CallTiming.Begin();
#endif
            int n;
            do { n = recv(fd, p, (nuint)bytes.Length, flags); } while (n < 0 && Error == 4);
#if RILL_TIMING
            CallTiming.End(stamp, CallTiming.Kind.Receive);
#endif
            return n;
        }
    }
    internal static int Write(nint fd, ReadOnlySpan<byte> bytes)
    {
        fixed (byte* p = bytes)
        {
#if RILL_TIMING
            var stamp = CallTiming.Begin();
#endif
            int n;
            do { n = send(fd, p, (nuint)bytes.Length, Win || Mac ? 0 : 0x4000); } while (n < 0 && Error == 4);
#if RILL_TIMING
            CallTiming.End(stamp, CallTiming.Kind.Send);
#endif
            return n;
        }
    }
}
