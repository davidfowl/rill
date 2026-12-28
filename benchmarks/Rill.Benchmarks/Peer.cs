using System.Text;
using System.Security.Cryptography;
using System.Runtime.CompilerServices;
using static System.Buffers.Binary.BinaryPrimitives;
using Rill;
namespace Lab;

internal sealed class Peer(int port) : IDisposable
{
    // A level-triggered readiness event can cover a single byte. Each
    // socket retains its own partial frame while others complete first.
    internal struct PendingReply
    {
        [InlineArray(18)]
        struct Frame { byte first; }
        Frame data;
        int received;
        internal readonly int Received => received;
        internal bool TryRead(Peer peer) => peer.VerifyHead(data, ref received, true);
    }

    internal readonly nint Fd = Native.Connect(port);
    long sequence, total;
#if RILL_ARRIVALS
    internal long ExpectedSequence => sequence;
#endif
    public void Dispose() => Native.Close(Fd);
    public void Send(ReadOnlySpan<byte> data)
    {
        while (!data.IsEmpty)
        {
            int n = Native.Check(Native.Write(Fd, data));
            if (n == 0) throw new EndOfStreamException();
            data = data[n..];
        }
    }
    public void Read(Span<byte> dst)
    {
        while (!dst.IsEmpty)
        {
            int n = Native.Check(Native.Read(Fd, dst));
            if (n == 0) throw new EndOfStreamException();
            dst = dst[n..];
        }
    }
    public void Expect(ReadOnlySpan<byte> data)
    {
        Span<byte> response = stackalloc byte[1024];
        while (!data.IsEmpty)
        {
            int n = Math.Min(data.Length, response.Length);
            Read(response[..n]);
            if (!data[..n].SequenceEqual(response[..n])) throw new IOException("Incorrect reply");
            data = data[n..];
        }
    }
    public void Upgrade()
    {
        string nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        Send(Encoding.ASCII.GetBytes($"GET /state HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: {nonce}\r\nSec-WebSocket-Version: 13\r\n\r\n"));
        Expect(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {Realtime.Accept(nonce)}\r\n\r\n"));
    }
    public void Update(long delta)
    {
        Span<byte> mask = stackalloc byte[4];
        RandomNumberGenerator.Fill(mask);
        Update(delta, mask);
    }
    public void Update(long delta, ReadOnlySpan<byte> mask)
    {
        Span<byte> frame = stackalloc byte[22];
        EncodeUpdate(frame, delta, mask);
        Send(frame);
    }
    internal void EncodeUpdate(Span<byte> frame, long delta, ReadOnlySpan<byte> mask)
    {
        frame[0] = 0x82; frame[1] = 0x90;
        if (mask.Length != 4) throw new ArgumentException(nameof(mask));
        mask.CopyTo(frame[2..6]);
        WriteInt64BigEndian(frame[6..], ++sequence);
        WriteInt64BigEndian(frame[14..], delta);
        for (int i = 0; i < 16; i++) frame[6 + i] ^= frame[2 + (i & 3)];
        total += delta;
    }
    public void Verify()
    {
        Span<byte> response = stackalloc byte[18];
        Read(response);
        CheckState(response);
    }

    // A false result leaves the FIFO head untouched. Once the kernel
    // returns any bytes, complete and verify the frame before advancing.
    internal bool TryVerify()
    {
        const int DontWait = 0x40; // Linux MSG_DONTWAIT
        Span<byte> response = stackalloc byte[18];
        int n = Native.Read(Fd, response, DontWait);
        if (n < 0 && Native.Again(Native.Error)) return false;
        if (Native.Check(n) == 0) throw new EndOfStreamException();
        if (n < response.Length) Read(response[n..]);
        CheckState(response);
        return true;
    }

    internal int ProbeAndVerify(int limit)
    {
        for (int i = 0; i < limit; i++)
            if (TryVerify()) return i;
        Verify();
        return limit;
    }

    // The elastic FIFO has exactly one head. Save a short read in the
    // sender's buffer until a later probe, forced drain or final drain.
    internal bool VerifyHead(Span<byte> response, ref int received, bool probe)
    {
        if (probe)
        {
            const int DontWait = 0x40; // Linux MSG_DONTWAIT
            int n = Native.Read(Fd, response[received..], DontWait);
            if (n < 0 && Native.Again(Native.Error)) return false;
            if (Native.Check(n) == 0) throw new EndOfStreamException();
            received += n;
            if (received < response.Length) return false;
        }
        else Read(response[received..]);
        CheckState(response);
        received = 0;
        return true;
    }

    internal void CheckState(ReadOnlySpan<byte> response)
    {
        if (response[0] != 0x82 || response[1] != 16 || ReadInt64BigEndian(response[2..]) != sequence ||
           ReadInt64BigEndian(response[10..]) != total) throw new IOException("State divergence");
    }
    public void Goodbye()
    {
        Span<byte> frame = stackalloc byte[6];
        frame[0] = 0x88; frame[1] = 0x80;
        RandomNumberGenerator.Fill(frame[2..]);
        Send(frame);
        Expect([0x88, 0]);
    }
}
