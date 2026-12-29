using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Buffers.Binary;
namespace Rill;

// IPv4 streams. Readiness paths use nonblocking descriptors. Registered
// sockets only use posted operations and must never be set to FIONBIO.
// SOCKET is pointer-sized on Windows, while POSIX file descriptors are int.
internal static class Native
{
    internal static readonly bool Win = OperatingSystem.IsWindows();
    internal static readonly bool Mac = OperatingSystem.IsMacOS();

    // Listener policy. This is a request to the OS for pending accepts.
    // The OS may clamp it. Options.MaxConnections applies after accept.
    const int ListenBacklog = 512;

    // Socket ABI values for the supported platforms. Keep platform-specific
    // flags separate even when their numeric values happen to coincide.
    const string Lib = "rill-sockets";
    const ushort AddressFamilyInet = 2;
    const int StreamSocket = 1, Tcp = 6, TcpNoDelay = 1;
    const int LinuxNoSignal = 0x4000;
    const int LinuxSocketLevel = 1, BsdSocketLevel = 0xffff;
    internal const int PosixInterrupted = 4; // EINTR
    const int LinuxAgain = 11, MacAgain = 35, WsaWouldBlock = 10035;
    const uint BsdFionbio = 0x8004667e, LinuxFionbio = 0x5421;
    const int LinuxCloseOnExec = 0x80000;
    const int LinuxFlags = 0x800 | LinuxCloseOnExec; // SOCK_NONBLOCK | SOCK_CLOEXEC

    static readonly int AddressBytes = Marshal.SizeOf<Address>();

    [StructLayout(LayoutKind.Sequential)]
    internal struct Address
    {
        public ushort Family, Port;
        public uint Ip;
        public ulong Padding;
        public Address(int port, bool any = false)
        {
            // Darwin packs sin_len and sin_family into the first two bytes.
            Family = Mac ? (ushort)((AddressFamilyInet << 8) | AddressBytes) : AddressFamilyInet;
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
            const int WsaDataBufferBytes = 512; // Space for the native WSADATA structure.
            const ushort WinsockVersion22 = 0x0202;
            Span<byte> data = stackalloc byte[WsaDataBufferBytes];
            int error = WSAStartup(WinsockVersion22, ref data[0]);
            if (error != 0) throw new Win32Exception(error);
        }
    }
    [DllImport(Lib)] static extern int WSAStartup(ushort version, ref byte data);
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
    [DllImport(Lib, SetLastError = true)] static extern int setsockopt(nint s, int level, int key, in int value, int len);
    [StructLayout(LayoutKind.Sequential)]
    struct Timeval { public long Seconds, Microseconds; }
    [DllImport(Lib, SetLastError = true)] static extern int setsockopt(nint s, int level, int key, in Timeval value, int len);
    [DllImport(Lib, SetLastError = true)] static extern int ioctlsocket(nint s, uint code, ref uint mode);
    [DllImport(Lib, SetLastError = true)] static extern int ioctl(int s, nuint code, ref uint mode);
    [DllImport(Lib, SetLastError = true)] static extern int fcntl(int s, int cmd, int arg);
    // Darwin arm64 passes variadic arguments on the stack after the fixed arguments.
    [DllImport(Lib, EntryPoint = "fcntl", SetLastError = true)]
    static extern int DarwinFcntl(int s, int cmd, nint a, nint b, nint c, nint d, nint e, nint f, int arg);
    [DllImport(Lib, EntryPoint = "ioctl", SetLastError = true)]
    static extern int DarwinIoctl(int s, nuint cmd, nint a, nint b, nint c, nint d, nint e, nint f, ref uint mode);
    [DllImport(Lib, SetLastError = true)] static extern int recv(nint s, ref byte p, nuint len, int flags);
    [DllImport(Lib, SetLastError = true)] static extern int send(nint s, in byte p, nuint len, int flags);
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
    [StructLayout(LayoutKind.Sequential)]
    struct Linger { public int On, Seconds; }
    [StructLayout(LayoutKind.Sequential)]
    struct WinLinger { public ushort On, Seconds; }
    [DllImport(Lib, SetLastError = true)] static extern int setsockopt(nint s, int level, int key, in Linger value, int len);
    [DllImport(Lib, SetLastError = true)] static extern int setsockopt(nint s, int level, int key, in WinLinger value, int len);
    // Close with a reset. Zero linger discards unsent data. Test peers use this.
    internal static void Abort(nint s)
    {
        if (Win) setsockopt(s, BsdSocketLevel, 0x80, new WinLinger { On = 1 }, 4);
        else setsockopt(s, Mac ? BsdSocketLevel : LinuxSocketLevel, Mac ? 0x80 : 13, new Linger { On = 1 }, 8);
        Close(s);
    }
    static nint Handle(nint value) => Win ? value : (nint)(int)value;
    internal static bool Again(int code) => code == (Win ? WsaWouldBlock : Mac ? MacAgain : LinuxAgain);
    internal static void Option(nint fd, int level, int key, int value) =>
        Check(setsockopt(fd, level, key, in value, sizeof(int)));

    static void Configure(nint fd, bool async)
    {
        bool armMac = Mac && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        if (armMac) Check(DarwinFcntl((int)fd, 2, 0, 0, 0, 0, 0, 0, 1));
        else if (!Win) Check(fcntl((int)fd, 2, 1)); // FD_CLOEXEC
        if (Mac) Option(fd, BsdSocketLevel, 0x1022, 1); // SO_NOSIGPIPE
        if (!async) return;
        uint mode = 1;
        if (Win) Check(ioctlsocket(fd, BsdFionbio, ref mode));
        else if (armMac) Check(DarwinIoctl((int)fd, BsdFionbio, 0, 0, 0, 0, 0, 0, ref mode));
        else Check(ioctl((int)fd, Mac ? BsdFionbio : LinuxFionbio, ref mode));
    }
    internal static nint Listen(int port, bool any, out int actual, bool registered = false, int keepAliveSeconds = 0)
    {
        var addr = new Address(port, any);
        nint fd = registered ? RioQueue.Socket() :
            Handle(socket(AddressFamilyInet, OperatingSystem.IsLinux() ? StreamSocket | LinuxFlags : StreamSocket, Tcp));
        if (fd == -1) throw new Win32Exception(Error);
        try
        {
            // Linux copies TCP_NODELAY into each child. Configure it before
            // the first SYN so even the first accepted stream inherits it.
            if (OperatingSystem.IsLinux())
            {
                Option(fd, Tcp, TcpNoDelay, 1);
                KeepAlive(fd, keepAliveSeconds);
            }
            else if (!registered) Configure(fd, true);
            if (!Win) Option(fd, Mac ? BsdSocketLevel : LinuxSocketLevel, Mac ? 4 : 2, 1); // SO_REUSEADDR
            // On Windows another process could bind the same port with
            // SO_REUSEADDR and take connections. Claim the port exclusively.
            else Option(fd, BsdSocketLevel, ~4, 1); // SO_EXCLUSIVEADDRUSE
            Check(bind(fd, ref addr, AddressBytes));
            Check(listen(fd, ListenBacklog));
            int len = AddressBytes;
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
        if (Win) return code is WsaWouldBlock or 10053 or 10054; // WSAECONNABORTED, WSAECONNRESET
        if (Mac) return code is PosixInterrupted or MacAgain or 53; // ECONNABORTED
        return code is PosixInterrupted or LinuxAgain or 103 or 104 // ECONNABORTED, ECONNRESET
            or 100 or 71 or 92 or 112      // ENETDOWN, EPROTO, ENOPROTOOPT, EHOSTDOWN
            or 64 or 113 or 95 or 101;      // ENONET, EHOSTUNREACH, EOPNOTSUPP, ENETUNREACH
    }

    // The process or system is out of descriptors or socket memory. The
    // pending connection stays queued, so a level-triggered listener is ready
    // again at once. The acceptor must pause instead of spinning or stopping.
    internal static bool Exhausted(int code)
    {
        if (Win) return code is 10024 or 10055 or 8 or 1450; // WSAEMFILE, WSAENOBUFS, NOT_ENOUGH_MEMORY, NO_SYSTEM_RESOURCES
        return code is 24 or 23 or 12 || code == (Mac ? 55 : 105); // EMFILE, ENFILE, ENOMEM, ENOBUFS
    }
    internal const nint AcceptExhausted = -2;

    [StructLayout(LayoutKind.Sequential)]
    struct ResourceLimit { public ulong Soft, Hard; }
    [DllImport(Lib, SetLastError = true)] static extern int getrlimit(int resource, out ResourceLimit limit);

    // Descriptors this process may still open, or long.MaxValue where there
    // is no per-process descriptor limit to respect (Windows).
    internal static long FreeDescriptors()
    {
        if (Win) return long.MaxValue;
        if (getrlimit(Mac ? 8 : 7, out var limit) != 0 || limit.Soft > int.MaxValue) return long.MaxValue; // RLIMIT_NOFILE
        try { return (long)limit.Soft - Directory.GetFileSystemEntries(Mac ? "/dev/fd" : "/proc/self/fd").Length; }
        catch (IOException) { return long.MaxValue; }
        catch (UnauthorizedAccessException) { return long.MaxValue; }
    }

    // Probe a connection that has been silent for the given number of seconds,
    // then every few seconds, and drop it after three unanswered probes. This
    // is the only way to notice a peer that vanished without a FIN or reset
    // reaching this host. Linux children inherit the listener's settings.
    internal static void KeepAlive(nint fd, int idleSeconds)
    {
        if (idleSeconds <= 0) return;
        int interval = Math.Max(1, idleSeconds / 3);
        if (Win)
        {
            Option(fd, BsdSocketLevel, 8, 1);   // SO_KEEPALIVE
            Option(fd, Tcp, 3, idleSeconds);    // TCP_KEEPIDLE
            Option(fd, Tcp, 17, interval);      // TCP_KEEPINTVL
            Option(fd, Tcp, 16, 3);             // TCP_KEEPCNT
        }
        else if (Mac)
        {
            Option(fd, BsdSocketLevel, 8, 1);   // SO_KEEPALIVE
            Option(fd, Tcp, 0x10, idleSeconds); // TCP_KEEPALIVE
            Option(fd, Tcp, 0x101, interval);   // TCP_KEEPINTVL
            Option(fd, Tcp, 0x102, 3);          // TCP_KEEPCNT
        }
        else
        {
            Option(fd, LinuxSocketLevel, 9, 1); // SO_KEEPALIVE
            Option(fd, Tcp, 4, idleSeconds);    // TCP_KEEPIDLE
            Option(fd, Tcp, 5, interval);       // TCP_KEEPINTVL
            Option(fd, Tcp, 6, 3);              // TCP_KEEPCNT
        }
    }

    internal static nint Accept(nint listener, int keepAliveSeconds = 0)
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
            if (Exhausted(code)) return AcceptExhausted;
            throw new Win32Exception(code);
        }
        if (OperatingSystem.IsLinux()) return fd;
        try
        {
            Configure(fd, true);
            Option(fd, Tcp, TcpNoDelay, 1);
            KeepAlive(fd, keepAliveSeconds);
            return fd;
        }
        catch (Win32Exception)
        {
            // The peer can reset between accept and these calls, which then
            // fail on that socket alone. Drop it and keep the listener.
            Close(fd);
            return -1;
        }
    }

    // Blocking loopback peer for the external load generator and protocol tests.
    internal static nint Connect(int port)
    {
        // Bound stalled test peers. These timeouts never apply to accepted
        // server sockets. Winsock uses milliseconds, POSIX uses timeval.
        const int PeerTimeoutSeconds = 15;
        const int PeerTimeoutMs = PeerTimeoutSeconds * 1_000;
        var addr = new Address(port);
        nint fd = Handle(socket(AddressFamilyInet, OperatingSystem.IsLinux() ? StreamSocket | LinuxCloseOnExec : StreamSocket, Tcp));
        if (fd == -1) throw new Win32Exception(Error);
        try
        {
            if (!OperatingSystem.IsLinux()) Configure(fd, false);
            if (Win)
            {
                Option(fd, BsdSocketLevel, 0x1005, PeerTimeoutMs); // SO_SNDTIMEO
                Option(fd, BsdSocketLevel, 0x1006, PeerTimeoutMs); // SO_RCVTIMEO
            }
            else
            {
                var tv = new Timeval { Seconds = PeerTimeoutSeconds };
                int level = Mac ? BsdSocketLevel : LinuxSocketLevel;
                Check(setsockopt(fd, level, Mac ? 0x1005 : 21, in tv, 2 * sizeof(long))); // SO_SNDTIMEO
                Check(setsockopt(fd, level, Mac ? 0x1006 : 20, in tv, 2 * sizeof(long))); // SO_RCVTIMEO
            }
            long deadline = Environment.TickCount64 + PeerTimeoutMs;
            if (connect(fd, ref addr, AddressBytes) < 0)
            {
                int code = Error;
                if (Win || code != PosixInterrupted) throw new Win32Exception(code);
                FinishConnect((int)fd, deadline);
            }
            Option(fd, Tcp, TcpNoDelay, 1);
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
            if (result < 0 && Error == PosixInterrupted) continue;
            if (Check(result) == 0) throw new TimeoutException("Loopback connect timed out");
            // A failed connection can also become writable. Read SO_ERROR.
            int len = sizeof(int);
            int rc = getsockopt(fd, Mac ? BsdSocketLevel : LinuxSocketLevel, Mac ? 0x1007 : 4, out int error, ref len);
            if (rc < 0 && Error == PosixInterrupted) continue;
            Check(rc);
            if (error != 0) throw new Win32Exception(error);
            return;
        }
    }
    // Synchronous calls borrow the first byte for the duration of P/Invoke.
    // GetReference also accepts an empty span. Its length is then zero and
    // the native call must not dereference the address.
    internal static int Read(nint fd, Span<byte> bytes, int flags = 0)
    {
#if RILL_TIMING
        var stamp = CallTiming.Begin();
#endif
        int n;
        do { n = recv(fd, ref MemoryMarshal.GetReference(bytes), (nuint)bytes.Length, flags); }
        while (n < 0 && Error == PosixInterrupted);
#if RILL_TIMING
        CallTiming.End(stamp, CallTiming.Kind.Receive);
#endif
        return n;
    }
    internal static int Write(nint fd, ReadOnlySpan<byte> bytes)
    {
#if RILL_TIMING
        var stamp = CallTiming.Begin();
#endif
        int n;
        do { n = send(fd, in MemoryMarshal.GetReference(bytes), (nuint)bytes.Length, Win || Mac ? 0 : LinuxNoSignal); }
        while (n < 0 && Error == PosixInterrupted);
#if RILL_TIMING
        CallTiming.End(stamp, CallTiming.Kind.Send);
#endif
        return n;
    }
}
