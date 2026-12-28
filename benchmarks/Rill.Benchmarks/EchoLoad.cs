using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Lab;
using Rill;
using static System.Buffers.Binary.BinaryPrimitives;
using static System.Diagnostics.Stopwatch;

// One outstanding frame on each socket. Check the complete message before
// reusing the connection, even when Rill selects new fragment boundaries.
static class EchoLoad
{
    const int Width = 16;

    internal static void Run(string work, int run, bool lifetime = false)
    {
        if (!OperatingSystem.IsLinux() || Environment.GetEnvironmentVariable("RILL_WS_GC") != "1")
            throw new InvalidOperationException("Expected Linux and the server GC probe");
        using var server = new RuntimePeer("aot", "ws", 1, lifetime ? 300000 : 3000);
        ThreadPlacement.Pin(ThreadPlacement.Read("RILL_WS_SENDER_CPUS", 1)![0]);
        using var client = Process.GetCurrentProcess();
        var peers = new Peer[Width];
        var clock = new Histogram();
        var started = new long[Width];
        var masks = new byte[4 * Width];
        byte[] data = new byte[work == "ping" ? 16 : 4096];
        byte flags = 0x81;
        switch (work)
        {
            case "ping": flags = 0x89; break;
            case "binary": new Random(73).NextBytes(data); flags = 0x82; break;
            case "utf8":
                for (int i = 0; i < data.Length; i += 8) "abc 🙂"u8.CopyTo(data.AsSpan(i));
                break;
            case "ascii": data.AsSpan().Fill((byte)'a'); break;
            case "deflate":
                data.AsSpan().Fill((byte)'a');
                data = Compress(data);
                flags = 0xc1;
                break;
            default: throw new ArgumentException(nameof(work));
        }
        int header = data.Length <= 125 ? 2 : 4;
        var request = new byte[header + 4 + data.Length];
        request[0] = flags;
        request[1] = header == 2 ? (byte)(128 | data.Length) : (byte)254;
        if (header == 4) WriteUInt16BigEndian(request.AsSpan(2), checked((ushort)data.Length));
        if (lifetime)
        {
            Lifetime(server, request, header, data, flags);
            return;
        }
        try
        {
            server.GcCheckpoint();
            server.GcCheckpoint();
            server.GcCheckpoint();
            for (int i = 0; i < peers.Length; i++)
            {
                peers[i] = new Peer(server.Port);
                Upgrade(peers[i], work == "deflate");
            }
            server.GcCheckpoint();
            Drive(GetTimestamp() + Frequency);
            clock.Reset();
            server.GcCheckpoint();
            var before = server.Sample();
            var cpu = client.TotalProcessorTime;
            long start = GetTimestamp();
            Drive(start + 2 * Frequency);
            double seconds = GetElapsedTime(start).TotalSeconds;
            client.Refresh();
            double clientSeconds = (client.TotalProcessorTime - cpu).TotalSeconds;
            var after = server.Sample();
            server.GcCheckpoint();
            Console.WriteLine(string.Join(",", work, run, seconds, clock.Count, clock.Count / seconds,
                (after.Cpu - before.Cpu) / 10d / clock.Count, clientSeconds * 1e6 / clock.Count,
                clock.P(500), clock.P(990), clock.P(999), clock.Max, data.Length));
            foreach (var peer in peers) peer.Goodbye();
        }
        finally { foreach (var peer in peers) peer?.Dispose(); }

        void Drive(long until)
        {
            do
            {
                RandomNumberGenerator.Fill(masks);
                for (int i = 0; i < peers.Length; i++)
                {
                    started[i] = GetTimestamp();
                    uint mask = ReadUInt32LittleEndian(masks.AsSpan(4 * i));
                    WriteUInt32LittleEndian(request.AsSpan(header), mask);
                    Mask(data, request.AsSpan(header + 4), mask);
                    peers[i].Send(request);
                }
                for (int i = 0; i < peers.Length; i++)
                {
                    Verify(peers[i], flags == 0x89 ? (byte)0x8a : flags, data);
                    clock.Add(GetTimestamp() - started[i]);
                }
            } while (GetTimestamp() < until);
        }
    }

    // A separate churn diagnostic. Exercise lazy stream creation, native
    // inflater state and pool retention, with no forced garbage collection.
    static void Lifetime(RuntimePeer server, byte[] request, int header, byte[] data, byte flags)
    {
        bool extended = Environment.GetEnvironmentVariable("RILL_WS_EXTENDED") == "1";
        if (!extended)
        {
            server.GcCheckpoint();
            server.GcCheckpoint();
        }
        server.GcCheckpoint();
        long before = server.Sample().Cpu;
        var peers = new Peer[4096];
        Span<byte> one = stackalloc byte[1];
        for (int round = 1; round <= (extended ? 16 : 4); round++)
        {
            try
            {
                for (int i = 0; i < peers.Length; i++)
                {
                    var peer = peers[i] = new Peer(server.Port);
                    Upgrade(peer, flags == 0xc1);
                    var key = request.AsSpan(header, 4);
                    RandomNumberGenerator.Fill(key);
                    Mask(data, request.AsSpan(header + 4), ReadUInt32LittleEndian(key));
                    peer.Send(request);
                    Verify(peer, flags, data);
                }
                if (round is 1 or 4 or 8 or 16) server.GcCheckpoint();
                foreach (var peer in peers)
                {
                    peer.Goodbye();
                    if (Native.Read(peer.Fd, one) != 0) throw new IOException("Expected EOF");
                }
            }
            finally
            {
                foreach (var peer in peers) peer?.Dispose();
                Array.Clear(peers);
            }
        }
        long elapsed = server.Sample().Cpu - before;
        server.GcCheckpoint();
        Console.WriteLine(elapsed);
    }

    // Independent encoder. The same client binary drives both versions.
    static void Mask(ReadOnlySpan<byte> source, Span<byte> destination, uint mask)
    {
        var src = MemoryMarshal.Cast<byte, uint>(source);
        var dst = MemoryMarshal.Cast<byte, uint>(destination);
        for (int i = 0; i < src.Length; i++) dst[i] = src[i] ^ mask;
        for (int i = 4 * src.Length; i < source.Length; i++)
            destination[i] = (byte)(source[i] ^ (mask >> (8 * (i & 3))));
    }

    static void Upgrade(Peer peer, bool compressed)
    {
        string key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        const string extension = "Sec-WebSocket-Extensions: permessage-deflate\r\n";
        string offer = compressed ? extension : "";
        peer.Send(Encoding.ASCII.GetBytes($"GET /echo HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\n{offer}\r\n"));
        peer.Expect(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {Realtime.Accept(key)}\r\n{offer}\r\n"));
    }

    static byte[] Compress(byte[] data)
    {
        using var stream = new MemoryStream();
        using var compressor = new DeflateStream(stream, CompressionLevel.Fastest);
        compressor.Write(data);
        compressor.Flush();
        var bytes = stream.ToArray();
        if (!bytes.AsSpan().EndsWith(new byte[] { 0, 0, 255, 255 })) throw new IOException("Bad sync flush");
        return bytes[..^4];
    }

    static void Verify(Peer peer, byte flags, ReadOnlySpan<byte> expected)
    {
        // Read at most one whole reply. Only one request is in flight.
        Span<byte> wire = stackalloc byte[8192];
        int offset = 0, received = 0;
        while (true)
        {
            Fill(peer, wire, ref received, offset + 2);
            byte first = wire[offset++];
            int n = wire[offset++];
            bool final = (first & 128) != 0;
            if ((first & 127) != (flags & 127) || n > 126 || (!final && flags == 0x8a))
                throw new IOException("Unexpected echo header");
            if (n == 126)
            {
                Fill(peer, wire, ref received, offset + 2);
                n = ReadUInt16BigEndian(wire[offset..]);
                if (n < 126) throw new IOException("Non-canonical length");
                offset += 2;
            }
            if (n > expected.Length) throw new IOException("Long echo");
            Fill(peer, wire, ref received, offset + n);
            if (!expected[..n].SequenceEqual(wire.Slice(offset, n))) throw new IOException("Echo mismatch");
            offset += n;
            expected = expected[n..];
            if (final) break;
            flags = 0;
        }
        if (received != offset || !expected.IsEmpty) throw new IOException("Echo size mismatch");
    }

    static void Fill(Peer peer, Span<byte> buffer, ref int received, int required)
    {
        if (required > buffer.Length) throw new IOException("Excessive fragmentation");
        while (received < required)
        {
            int n = Native.Check(Native.Read(peer.Fd, buffer[received..]));
            if (n == 0) throw new EndOfStreamException();
            received += n;
        }
    }
}
