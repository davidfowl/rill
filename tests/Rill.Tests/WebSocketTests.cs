using System.IO.Compression;
using System.Text;
using Lab;
using Rill;
using Rill.Samples;
using static System.Buffers.Binary.BinaryPrimitives;

static class WebSocketTests
{
    const string Head = "GET /echo HTTP/1.1\r\nHost: localhost\r\nConnection: keep-alive,\tUpgrade\r\n" +
        "Upgrade: WebSocket\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n";

    static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidDataException(what);
    }

    static RealtimeState Open(string path = "/echo")
    {
        RealtimeState state = default;
        byte[] request = Encoding.ASCII.GetBytes(Head.Replace("/echo", path));
        var reply = state.Parse(request);
        Check(!reply.Close && reply.Consumed == request.Length &&
            reply.Output.Span.EndsWith("s3pPLMBiTxaQ9kYGzzhZRbK+xOo=\r\n\r\n"u8), "upgrade");
        state.Written();
        return state;
    }

    static byte[] Frame(byte flags, ReadOnlySpan<byte> data)
    {
        int header = data.Length <= 125 ? 2 : data.Length <= 65535 ? 4 : 10;
        byte[] bytes = new byte[header + 4 + data.Length];
        bytes[0] = flags;
        bytes[1] = (byte)(128 | (header == 2 ? data.Length : header == 4 ? 126 : 127));
        if (header == 4) WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)data.Length);
        if (header == 10) WriteInt64BigEndian(bytes.AsSpan(2), data.Length);
        WriteUInt32BigEndian(bytes.AsSpan(header), 0xff819702);
        for (int i = 0; i < data.Length; i++)
            bytes[header + 4 + i] = (byte)(data[i] ^ bytes[header + i % 4]);
        return bytes;
    }

    static void Close(Reply reply, int status)
    {
        var data = reply.Output.Span;
        Check(reply.Close && reply.Consumed > 0 && data.Length == 4 && data[0] == 0x88 &&
            data[1] == 2 && ReadUInt16BigEndian(data[2..]) == status, $"close {status}");
    }

    static void Echo(int size)
    {
        var state = Open("/?case=test");
        var expected = new byte[size];
        new Random(422).NextBytes(expected);
        byte[] frame = Frame(0x82, expected);
        int header = frame.Length - size;
        for (int i = 1; i < header; i++) Check(state.Parse(frame.AsSpan(0, i)) == Reply.More, "incomplete header");
        int start = 0, sent = 0, pieces = 0;
        while (start < frame.Length)
        {
            // Start with just the header, then cut across every mask position.
            int length = start == 0 ? header : Math.Min(sent < 64 ? 7 : 32771, frame.Length - start);
            var reply = state.Parse(frame.AsSpan(start, length));
            Check(!reply.Close && reply.Consumed > 0 && reply.Consumed <= length, "echo progress");
            start += reply.Consumed;
            var output = reply.Output.Span;
            if (output.IsEmpty) continue;
            Check(output.Length <= 16384 && output[0] == ((pieces++ == 0 ? 2 : 0) |
                (start == frame.Length ? 128 : 0)), "echo fragmentation");
            int offset = output[1] == 126 ? 4 : 2;
            int count = offset == 4 ? ReadUInt16BigEndian(output[2..]) : output[1];
            Check(count + offset == output.Length &&
                expected.AsSpan(sent, count).SequenceEqual(output[offset..]), "echo payload");
            sent += count;
            state.Written();
        }
        Check(sent == size && pieces > 0, "complete echo");
    }

    static void Fragments()
    {
        var state = Open();
        Check(state.Parse(Frame(0x01, [0xf0, 0x9f])).Output.Span.SequenceEqual(new byte[] { 1, 2, 0xf0, 0x9f }), "text");
        state.Written();
        Check(state.Parse(Frame(0x89, [42])).Output.Span.SequenceEqual(new byte[] { 0x8a, 1, 42 }), "ping");
        state.Written();
        Check(state.Parse(Frame(0x8a, [])).Output.IsEmpty, "unsolicited pong");
        Check(state.Parse(Frame(0x80, [0x90, 0x9f])).Output.Span.SequenceEqual(new byte[] { 128, 2, 0x90, 0x9f }), "continuation");
        state.Written();
        Check(state.Parse(Frame(0x82, [0xff])).Output.Span.SequenceEqual(new byte[] { 130, 1, 255 }), "next binary");
        state.Written();
        state.Parse(Frame(0x01, [0xe0]));
        state.Written();
        Close(state.Parse(Frame(0x80, [0x80, 0x80])), 1007);
    }

    static RealtimeState Negotiate(string offer, bool expected)
    {
        RealtimeState state = default;
        var request = Head.Replace("\r\n\r\n", "\r\nSec-WebSocket-Extensions: " + offer + "\r\n\r\n");
        var upgrade = state.Parse(Encoding.ASCII.GetBytes(request));
        bool selected = upgrade.Output.Span.IndexOf("Sec-WebSocket-Extensions: permessage-deflate"u8) >= 0;
        Check(!upgrade.Close && selected == expected,
            "deflate negotiation");
        state.Written();
        return state;
    }

    static byte[] Compressed(ReadOnlySpan<byte> payload)
    {
        using var wire = new MemoryStream();
        using var compressor = new DeflateStream(wire, CompressionLevel.Fastest);
        compressor.Write(payload);
        compressor.Flush();
        var bytes = wire.ToArray();
        Check(bytes.AsSpan().EndsWith(new byte[] { 0, 0, 255, 255 }), "sync flush");
        return bytes[..^4];
    }

    static void Compression()
    {
        var plain = Negotiate("permessage-deflate; server_max_window_bits=9", false);
        Close(plain.Parse(Frame(0xc2, [0])), 1002);
        var state = Negotiate("unknown, permessage-deflate; server_max_window_bits=9; client_max_window_bits", true);
        var encoded = Compressed("a 🐟 swims"u8);
        var first = state.Parse(Frame(0x41, encoded.AsSpan(0, 4)));
        Check(first.Output.Span[0] == 0x41 && first.Output.Span[2..].SequenceEqual(encoded.AsSpan(0, 4)), "compressed start");
        state.Written();
        var pong = state.Parse(Frame(0x89, [55]));
        Check(pong.Output.Span.SequenceEqual(new byte[] { 0x8a, 1, 55 }), "control between compressed fragments");
        state.Written();
        // Reuse this thread's scratch for another inflater, then move the
        // original stream to a different worker while the scalar is split.
        var other = Negotiate("permessage-deflate", true);
        var second = other.Parse(Frame(0xc1, Compressed("another connection"u8)));
        Check(!second.Close && second.Output.Span[0] == 0xc1, "independent inflater");
        other.Close();
        var last = Task.Factory.StartNew(() => state.Parse(Frame(0x80, encoded.AsSpan(4))),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).GetAwaiter().GetResult();
        Check(last.Output.Span[0] == 0x80 && last.Output.Span[2..].SequenceEqual(encoded.AsSpan(4)), "compressed finish");
        state.Written();
        Close(state.Parse(Frame(0xc1, Compressed([0xed, 0xa0, 0x80]))), 1007);
        state.Close();
        state = Negotiate("permessage-deflate", true);
        Close(state.Parse(Frame(0xc2, [0x07])), 1002);
        state.Close();
        state = Negotiate("permessage-deflate", true);
        Close(state.Parse(Frame(0xc9, [])), 1002);
        state.Close();
    }

    static void CompressionLimit()
    {
        // Both compressed frames are small. Only the decoded count distinguishes them.
        byte[] payload = new byte[WebSocketFrame.MaxMessage + 1];
        foreach (int size in new[] { payload.Length - 1, payload.Length })
        {
            var state = Negotiate("permessage-deflate", true);
            var wire = Frame(0xc2, Compressed(payload.AsSpan(0, size)));
            bool rejected = false;
            int start = 0;
            while (start < wire.Length)
            {
                var reply = state.Parse(wire.AsSpan(start));
                Check(reply.Consumed > 0, "compressed input progress");
                start += reply.Consumed;
                if (reply.Close)
                {
                    Close(reply, 1009);
                    rejected = true;
                    break;
                }
                bool final = (reply.Output.Span[0] & 128) != 0;
                Check(final == (start == wire.Length), "compressed message boundary");
                state.Written();
            }
            Check(rejected == (size > WebSocketFrame.MaxMessage), "decoded size limit");
            state.Close();
        }
    }

    static void SlowReader()
    {
        using var server = new Server<WebSocketProtocol, RealtimeState>(new() { Workers = 1, MaxResponseBytes = 16384 });
        using var slow = new Peer(server.Port);
        slow.Send(Encoding.ASCII.GetBytes(Head));
        slow.Expect("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"u8);
        slow.Expect("Sec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=\r\n\r\n"u8);
        byte[] data = new byte[WebSocketFrame.MaxMessage];
        new Random(652).NextBytes(data);
        var frame = Frame(0x82, data);
        // The sender can block too. Withhold reads while another session uses
        // the same worker, then check every byte after the pending write drains.
        var sending = Task.Run(() => slow.Send(frame));
        Check(SpinWait.SpinUntil(() => server.Stats.WrittenBytes >= 65536, 5000), "echo did not start");
        using var other = new Peer(server.Port);
        other.Upgrade();
        for (int i = 0; i < 100; i++)
        {
            other.Update(i);
            other.Verify();
        }
        Check(server.Stats.WrittenBytes < data.Length, "expected outstanding echo");
        Span<byte> header = stackalloc byte[2];
        int offset = 0;
        while (offset < data.Length)
        {
            slow.Read(header);
            bool final = (header[0] & 128) != 0;
            Check((header[0] & 127) == (offset == 0 ? 2 : 0) && header[1] <= 126, "echo opcode or mask");
            int length = header[1];
            if (length == 126)
            {
                slow.Read(header);
                length = ReadUInt16BigEndian(header);
            }
            Check(length > 0 && length <= 16380 && final == (offset + length == data.Length), "echo range");
            slow.Expect(data.AsSpan(offset, length));
            offset += length;
        }
        sending.GetAwaiter().GetResult();
        slow.Goodbye();
        other.Goodbye();
        Check(server.Stats.Faults == 0 && server.Failure == null, "slow reader fault");
    }

    static void Counter()
    {
        using var server = new Server<WebSocketProtocol, RealtimeState>(new() { Workers = 1, MaxInputBytes = 512 });
        using var peer = new Peer(server.Port);
        peer.Upgrade();
        var body = new byte[16];
        for (int cut = 0; cut <= 16; cut++)
        {
            WriteInt64BigEndian(body, cut + 1);
            WriteInt64BigEndian(body.AsSpan(8), -7);
            peer.Send(Frame(0x02, body.AsSpan(0, cut)));
            peer.Send(Frame(0x89, [3]));
            peer.Expect([0x8a, 1, 3]);
            peer.Send(Frame(0x80, body.AsSpan(cut)));
            WriteInt64BigEndian(body.AsSpan(8), -7 * (cut + 1));
            peer.Expect([0x82, 16]);
            peer.Expect(body);
        }
        peer.Send(Frame(0x82, body)); // duplicate sequence
        peer.Expect([0x88, 2, 3, 0xf0]);
        Tests.Closed(peer);
        Check(server.Stats.Faults == 0 && server.Failure == null, "counter close");

        var state = Open("/state");
        WriteInt64BigEndian(body, 1);
        WriteInt64BigEndian(body.AsSpan(8), long.MaxValue);
        Check(!state.Parse(Frame(0x82, body)).Close, "first state update");
        state.Written();
        WriteInt64BigEndian(body, 2);
        WriteInt64BigEndian(body.AsSpan(8), 1);
        Close(state.Parse(Frame(0x82, body)), 1008);
    }

    static void CounterBatch()
    {
        static byte[] Update(long seq, long delta)
        {
            Span<byte> body = stackalloc byte[16];
            WriteInt64BigEndian(body, seq);
            WriteInt64BigEndian(body[8..], delta);
            return Frame(0x82, body);
        }
        static void Verify(Reply reply, int first, int count)
        {
            Check(!reply.Close && reply.Consumed == 22 * count && reply.Output.Length == 18 * count, "batch range");
            for (int i = 0; i < count; i++)
            {
                var frame = reply.Output.Span[(18 * i)..];
                Check(ReadUInt16BigEndian(frame) == 0x8210 && ReadInt64BigEndian(frame[2..]) == first + i &&
                    ReadInt64BigEndian(frame[10..]) == -3L * (first + i), "batch state");
            }
        }

        byte[] requests = Enumerable.Range(1, 16).SelectMany(i => Update(i, -3)).ToArray();
        var invalid = Open("/state");
        Close(invalid.Parse(requests.AsSpan(22)), 1008);
        invalid.Written();
        var masked = Open("/state");
        byte[] badMask = [.. Update(1, -3), .. Update(2, -3)];
        badMask[23] = 16;
        Verify(masked.Parse(badMask), 1, 1);
        masked.Written();
        Close(masked.Parse(badMask.AsSpan(22)), 1002);
        masked.Written();
        for (int tail = 0; tail < 22; tail++)
        {
            var split = Open("/state");
            Verify(split.Parse(requests.AsSpan(0, 44 + tail)), 1, 2);
            split.Written();
            Verify(split.Parse(requests.AsSpan(44, 22)), 3, 1);
            split.Written();
        }
        var state = Open("/state");
        Verify(state.Parse(requests), 1, 7);
        state.Written();
        Verify(state.Parse(requests.AsSpan(154)), 8, 7);
        state.Written();
        Verify(state.Parse(requests.AsSpan(308)), 15, 2);
        state.Written();

        // Deliver earlier replies before an intervening control or bad frame.
        var ping = Frame(0x89, new byte[16]);
        byte[] mixed = [.. Update(17, -3), .. ping, .. Update(18, -3), .. Update(18, -3)];
        Verify(state.Parse(mixed), 17, 1);
        state.Written();
        var pong = state.Parse(mixed.AsSpan(22));
        Check(pong.Consumed == 22 && pong.Output.Span[0] == 0x8a, "counter ping order");
        state.Written();
        Verify(state.Parse(mixed.AsSpan(44)), 18, 1);
        state.Written();
        Close(state.Parse(mixed.AsSpan(66)), 1008);
        state.Written();
        var overflow = Open("/state");
        byte[] over = [.. Update(1, long.MaxValue), .. Update(2, 1)];
        var prefix = overflow.Parse(over);
        Check(!prefix.Close && prefix.Consumed == 22 && ReadInt64BigEndian(prefix.Output.Span[10..]) == long.MaxValue,
            "overflow preserved valid prefix");
        overflow.Written();
        Close(overflow.Parse(over.AsSpan(22)), 1008);
        overflow.Written();

        using var server = new Server<WebSocketProtocol, RealtimeState>(new() {
            Workers = 1, MaxInputBytes = 512, MaxResponseBytes = 129 });
        using var peer = new Peer(server.Port);
        peer.Upgrade();
        peer.Send(requests);
        peer.Send(Update(16, 1));
        for (int seq = 1; seq <= 16; seq++)
        {
            byte[] reply = new byte[18];
            peer.Read(reply);
            Verify(new Reply(22, reply), seq, 1);
        }
        peer.Expect([0x88, 2, 3, 0xf0]);
        Tests.Closed(peer);
        Check(server.Stats.Faults == 0 && server.Failure == null, "batch close");
    }

    static void ShortFrames()
    {
        var state = Open();
        byte[] body = new byte[125];
        new Random(116).NextBytes(body);
        for (int length = 0; length <= body.Length; length++)
        {
            var payload = body.AsSpan(0, length);
            byte[] ping = Frame(0x89, payload);
            for (int i = 0; i < ping.Length; i++)
                Check(state.Parse(ping.AsSpan(0, i)) == Reply.More, "partial ping");
            var pong = state.Parse(ping);
            Check(!pong.Close && pong.Consumed == ping.Length && pong.Output.Span[0] == 0x8a &&
                pong.Output.Span[1] == length && pong.Output.Span[2..].SequenceEqual(payload), "pong reply");
            state.Written();
            ping[0] = 0x8a;
            var ignored = state.Parse(ping);
            Check(!ignored.Close && ignored.Consumed == ping.Length && ignored.Output.IsEmpty, "ignored pong");
            ping[0] = 0x82;
            var data = state.Parse(ping);
            Check(!data.Close && data.Consumed == ping.Length && data.Output.Span[0] == 0x82 &&
                data.Output.Span[1] == length && data.Output.Span[2..].SequenceEqual(payload), "short binary");
            state.Written();
        }
        state.Parse(Frame(0x01, "open"u8));
        state.Written();
        Close(state.Parse(Frame(0x81, "second message"u8)), 1002);
        state.Close();
    }

    static void TextBoundaries()
    {
        var state = Open();
        byte[] text = Encoding.UTF8.GetBytes(new string('a', 256) + "λ🙂");
        for (int cut = 0; cut <= 4; cut++)
        {
            var first = state.Parse(Frame(1, text.AsSpan(0, text.Length - cut)));
            Check(!first.Close && first.Output.Span[4..].SequenceEqual(text.AsSpan(0, text.Length - cut)), "valid text prefix");
            state.Written();
            var last = state.Parse(Frame(128, text.AsSpan(text.Length - cut)));
            Check(!last.Close && last.Output.Span[2..].SequenceEqual(text.AsSpan(text.Length - cut)), "valid text tail");
            state.Written();
        }
        for (int cut = 1; cut <= 3; cut++)
        {
            var scalar = "🙂"u8;
            var prefix = state.Parse(Frame(1, scalar[..cut]));
            Check(!prefix.Close, "pending scalar");
            state.Written();
            byte[] tail = [.. scalar[cut..], .. text];
            var last = state.Parse(Frame(128, tail));
            Check(!last.Close && last.Output.Span[4..].SequenceEqual(tail), "valid text continuation");
            state.Written();
        }
        for (int bad = 0; bad < text.Length; bad++)
        {
            byte saved = text[bad];
            text[bad] = 0xff;
            var invalid = Open();
            Close(invalid.Parse(Frame(0x81, text)), 1007);
            invalid.Close();
            text[bad] = saved;
        }
        // An ASCII chunk cannot bypass a pending continuation from a previous frame.
        state.Parse(Frame(1, [0xf0]));
        state.Written();
        Close(state.Parse(Frame(128, text)), 1007);
        state.Close();
    }

    internal static void Run()
    {
        ShortFrames();
        TextBoundaries();
        Check(System.Runtime.InteropServices.MemoryMarshal.AsBytes(stackalloc RealtimeState.Result[1]).Length == 8,
            "WebSocket result layout");
        foreach (var (request, status) in new[]
        {
            (Head.Replace("13\r", "12\r"), 426),
            (Head.Replace("Host: localhost\r\n", ""), 400),
            (Head.Replace("Host:", "Host: second\r\nHost:"), 400),
            (Head.Replace("Connection:", "Transfer-Encoding: chunked\r\nConnection:"), 400),
            (Head.Replace("Sec-WebSocket-Key:", "Sec-WebSocket-Key: invalid\r\nSec-WebSocket-Key:"), 400),
            (new string('x', 8192), 400)
        })
        {
            var bad = new RealtimeState().Parse(Encoding.ASCII.GetBytes(request));
            Check(bad.Close && bad.Output.Span.StartsWith(Encoding.ASCII.GetBytes($"HTTP/1.1 {status} ")), "invalid upgrade");
        }
        // Echo deliberately fragments its input. Also exercise the decoder
        // in a single call across both sides of the four-vector block.
        byte[] maskInput = new byte[130], maskOutput = new byte[131];
        new Random(422).NextBytes(maskInput);
        foreach (int n in new[] { 63, 64, 65, 127, 128, 129 })
        {
            maskOutput.AsSpan().Fill(0xa5);
            const uint mask = 0x04030201;
            WebSocketFrame.Decode(maskInput.AsSpan(1, n), maskOutput.AsSpan(1), mask);
            for (int i = 0; i < n; i++)
                Check(maskOutput[i + 1] == (maskInput[i + 1] ^ (1 + i % 4)), "mask block");
            Check(maskOutput[0] == 0xa5 && !maskOutput.AsSpan(n + 1).ContainsAnyExcept((byte)0xa5), "mask bounds");
        }
        foreach (int n in new[] { 0, 1, 125, 126, 127, 16383, 65535, 65536, 262161 }) Echo(n);
        Close(Open().Parse([0x82, 0]), 1002);
        Close(Open().Parse([0x89, 0xfe]), 1002);
        Close(Open().Parse([0x82, 0xfe, 0, 125]), 1002);
        Close(Open().Parse([0x82, 0xff, 128, 0, 0, 0, 0, 0, 0, 0]), 1002);
        Close(Open().Parse([0x82, 0xff, 0, 0, 0, 0, 1, 0, 0, 1]), 1009);
        Close(Open().Parse(Frame(0x88, [3, 237])), 1002);
        Close(Open().Parse(Frame(0x88, [3, 232, 255])), 1007);
        Close(Open().Parse(Frame(0x81, [0xf0, 0x9f])), 1007);
        Close(Open().Parse(Frame(0x80, [])), 1002);
        Close(Open("/state").Parse(Frame(0x81, "hello"u8)), 1003);
        Fragments();
        Compression();
        CompressionLimit();
        SlowReader();
        Counter();
        CounterBatch();
        Console.WriteLine("WebSocket streaming, backpressure, decoded limits, UTF-8, close codes and all counter split points passed");
    }
}
