using System.ComponentModel;
using System.Runtime.InteropServices;
using Lab;

// Linux UAPI tcp_info, through tcpi_bytes_retrans. Older kernels can
// return a short prefix. Never mistake missing counters for zeroes.
[StructLayout(LayoutKind.Explicit, Size = Size)]
internal struct TcpSegments
{
    const int Size = 216;
    [FieldOffset(100)] uint retrans;
    [FieldOffset(128)] ulong received;
    [FieldOffset(136)] uint outgoing;
    [FieldOffset(140)] uint incoming;
    [FieldOffset(152)] uint dataIn;
    [FieldOffset(156)] uint dataOut;
    [FieldOffset(176)] ulong window;
    [FieldOffset(184)] ulong buffer;
    [FieldOffset(200)] ulong sent;
    [FieldOffset(208)] ulong resent;

    [DllImport("libc", SetLastError = true)]
    static extern int getsockopt(int fd, int level, int option, out TcpSegments value, ref uint length);

    static TcpSegments Read(Peer peer)
    {
        uint length = Size;
        if (getsockopt(checked((int)peer.Fd), 6, 11, out var value, ref length) != 0) // SOL_TCP, TCP_INFO
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (length < Size) throw new PlatformNotSupportedException($"Short Linux TCP_INFO ({length} bytes)");
        return value;
    }

    internal static TcpSegments[] Capture(List<Peer> peers, bool idle)
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        var before = new TcpSegments[peers.Count];
        for (int i = 0; i < peers.Count; i++)
            if (!idle || i % 1024 != 0) before[i] = Read(peers[i]);
        return before;
    }

    // The senders have drained every reply. Check each stream separately
    // before summing its counters. Exclude the deliberate FINs on idle peers.
    internal static void Report(List<Peer> peers, bool idle, TcpSegments[] before, int[] counts)
    {
        long sockets = 0, updates = 0, requests = 0, replies = 0, segmentsOut = 0, segmentsIn = 0, retransmits = 0;
        ulong sentBytes = 0, receivedBytes = 0, resentBytes = 0, windowUs = 0, bufferUs = 0;
        for (int i = 0; i < peers.Count; i++)
        {
            if (idle && i % 1024 == 0) continue;
            ref readonly var a = ref before[i];
            var b = Read(peers[i]);
            ulong n = (ulong)counts[i];
            if (b.sent - a.sent != n * 22 + (b.resent - a.resent) || b.received - a.received != n * 18)
                throw new IOException($"TCP byte count mismatch on stream {i}");
            sockets++;
            updates += counts[i];
            requests += b.dataOut - a.dataOut;
            replies += b.dataIn - a.dataIn;
            segmentsOut += b.outgoing - a.outgoing;
            segmentsIn += b.incoming - a.incoming;
            retransmits += b.retrans - a.retrans;
            sentBytes += b.sent - a.sent;
            receivedBytes += b.received - a.received;
            resentBytes += b.resent - a.resent;
            windowUs += b.window - a.window;
            bufferUs += b.buffer - a.buffer;
        }
        Console.Error.WriteLine(string.Join(",", "TCPINFO", sockets, updates, sentBytes, receivedBytes, resentBytes,
            requests, replies, segmentsOut, segmentsIn, retransmits, windowUs, bufferUs));
    }
}
