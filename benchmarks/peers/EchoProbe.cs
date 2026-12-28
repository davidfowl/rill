using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using Rill;
using static System.Buffers.Binary.BinaryPrimitives;

// In-process control for the real protocol. One connection, deterministic
// masks, no socket, poller or client clock. Include checking every reply.
static class EchoProbe
{
    readonly record struct Turn(byte[] Input, byte[] Expected);

    internal static void Run()
    {
        Console.Error.WriteLine($"Layout state={Unsafe.SizeOf<RealtimeState>()} slot={Unsafe.SizeOf<Server<WebSocketProtocol, RealtimeState>.Slot>()}");
        byte[] ascii = new byte[4096], binary = new byte[4096], text = new byte[4096];
        ascii.AsSpan().Fill((byte)'a');
        new Random(1024).NextBytes(binary);
        for (int i = 0; i < text.Length; i += 8) "abc 🙂"u8.CopyTo(text.AsSpan(i));
        Measure("ping0", 500000, Frame(0x89, []));
        Measure("ping8", 500000, Frame(0x89, binary.AsSpan(0, 8)));
        Measure("ping", 500000, Frame(0x89, binary.AsSpan(0, 16)));
        Measure("ping125", 500000, Frame(0x89, binary.AsSpan(0, 125)));
        Measure("binary16", 500000, Frame(0x82, binary.AsSpan(0, 16)));
        Measure("text16", 500000, Frame(0x81, ascii.AsSpan(0, 16)));
        Measure("binary125", 500000, Frame(0x82, binary.AsSpan(0, 125)));
        Measure("text125", 500000, Frame(0x81, ascii.AsSpan(0, 125)));
        Measure("binary4096", 200000, Frame(0x82, binary));
        Measure("ascii4096", 60000, Frame(0x81, ascii));
        Measure("utf8", 30000, Frame(0x81, text));
        Measure("fragmented", 30000, Frame(1, text.AsSpan(0, 2046)), Frame(0x80, text.AsSpan(2046)));
        using var wire = new MemoryStream();
        using var compressor = new DeflateStream(wire, CompressionLevel.Fastest);
        compressor.Write(ascii);
        compressor.Flush();
        var bytes = wire.ToArray();
        if (!bytes.AsSpan().EndsWith(new byte[] { 0, 0, 255, 255 })) throw new IOException("Bad sync flush");
        Measure("deflate", 30000, Frame(0xc1, bytes.AsSpan(0, bytes.Length - 4)));
    }

    static Turn Frame(byte flags, ReadOnlySpan<byte> data)
    {
        int header = data.Length <= 125 ? 2 : 4;
        var reply = new byte[header + data.Length];
        reply[0] = flags;
        reply[1] = (byte)(header == 2 ? data.Length : 126);
        if (header == 4) WriteUInt16BigEndian(reply.AsSpan(2), checked((ushort)data.Length));
        data.CopyTo(reply.AsSpan(header));
        var request = new byte[reply.Length + 4];
        reply.AsSpan(0, header).CopyTo(request);
        request[1] |= 128;
        WriteUInt32LittleEndian(request.AsSpan(header), 0x12243758);
        for (int i = 0; i < data.Length; i++)
            request[header + 4 + i] = (byte)(data[i] ^ request[header + (i & 3)]);
        if (flags == 0x89) reply[0] = 0x8a;
        return new(request, reply);
    }

    static void Measure(string name, int rounds, params Turn[] turns)
    {
        var slot = new Server<WebSocketProtocol, RealtimeState>.Slot { Transport = new Connection(-1, 0) { Generation = 1 } };
        var timers = new Timers(TimerIndex.HierarchicalWheel, Stopwatch.GetTimestamp(), ownerOnly: true);
        var control = new ConnectionContext(ref slot.Transport, 1, timers, 16384);
        WebSocketProtocol.OnOpen(ref control, ref slot.ProtocolState);
        var request = "GET /echo HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Extensions: permessage-deflate\r\n\r\n"u8;
        Deliver(ref slot, timers, request, default);
        Loop(ref slot, timers, turns, 2048);
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        Loop(ref slot, timers, turns, rounds);
        long elapsed = Stopwatch.GetTimestamp() - start;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (!control.CancelTimer(1)) throw new IOException("Missing timer");
        WebSocketProtocol.OnClose(ref control, ref slot.ProtocolState);
        Console.WriteLine($"{name},{rounds},{Stopwatch.Frequency},{elapsed},{elapsed * 1e9 / Stopwatch.Frequency / rounds},{allocated}");
    }

    static void Loop(ref Server<WebSocketProtocol, RealtimeState>.Slot slot, Timers timers, Turn[] turns, int rounds)
    {
        for (int i = 0; i < rounds; i++)
            foreach (var turn in turns) Deliver(ref slot, timers, turn.Input, turn.Expected);
    }

    static void Deliver(ref Server<WebSocketProtocol, RealtimeState>.Slot slot, Timers timers,
        ReadOnlySpan<byte> input, ReadOnlySpan<byte> expected)
    {
        ref var c = ref slot.Transport;
        c.Start = 0;
        c.End = input.Length;
        var read = new ConnectionContext(ref c, 1, timers, 16384, true);
        WebSocketProtocol.OnRead(ref read, ref slot.ProtocolState, input);
        var data = c.Pending.Span;
        if (c.Closing || c.Start != input.Length || (expected.IsEmpty
            ? !data.StartsWith("HTTP/1.1 101 "u8) || data.IndexOf("permessage-deflate"u8) < 0
            : !data.SequenceEqual(expected))) throw new IOException("Echo divergence");
        c.Pending.Advance(data.Length);
        var control = new ConnectionContext(ref c, 1, timers, 16384);
        WebSocketProtocol.OnWritable(ref control, ref slot.ProtocolState);
    }
}
