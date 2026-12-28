using System.ComponentModel;
using System.Runtime.InteropServices;
using Rill;

static class ConnectTests
{
    [DllImport("libc", SetLastError = true)] static extern int socket(int family, int type, int protocol);
    [DllImport("libc", SetLastError = true)] static extern int connect(int fd, ref Native.Address addr, int len);

    internal static void Run()
    {
        nint listener = Native.Listen(0, false, out int port);
        try
        {
            nint peer = Native.Connect(port);
            try
            {
                // A signal can arrive just before connect reports success.
                Native.FinishConnect((int)peer, Environment.TickCount64 + 1000);
                try
                {
                    Native.FinishConnect((int)peer, Environment.TickCount64);
                    throw new Exception("Expired connect deadline ignored");
                }
                catch (TimeoutException) { }
            }
            finally { Native.Close(peer); }
        }
        finally { Native.Close(listener); }

        if (!OperatingSystem.IsLinux()) return;
        // A nonblocking attempt has the same completion protocol as EINTR.
        // TCP port zero has no listener. Writable with an error is a failure.
        int fd = Native.Check(socket(2, 1 | 0x800 | 0x80000, 6));
        try
        {
            var addr = new Native.Address(0);
            if (connect(fd, ref addr, 16) != -1 || Native.Error != 115) // EINPROGRESS
                throw new Exception("Expected a pending nonblocking TCP connection");
            try
            {
                Native.FinishConnect(fd, Environment.TickCount64 + 2000);
                throw new Exception("Refused TCP connection reported success");
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 111) { } // ECONNREFUSED
        }
        finally { Native.Close(fd); }
        Console.WriteLine("Verified loopback connect readiness, deadline and refusal");
    }
}
