using System.Buffers;
using System.Text.Unicode;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Rill.Samples;

internal readonly struct WebSocketProtocol : IProtocol<RealtimeState>
{
    public static void OnOpen(ref ConnectionContext c, ref RealtimeState state)
    {
        state = default;
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }

    public static void OnRead(ref ConnectionContext c, ref RealtimeState state, ReadOnlySpan<byte> input)
    {
        var reply = state.Parse(input);
        if (reply.Consumed == 0) return;
        c.Consume(reply.Consumed);
        if (!reply.Output.IsEmpty) c.Write(state.Buffer, 0, reply.Output.Length);
        if (reply.Close) c.Close();
        else if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }

    public static void OnWritable(ref ConnectionContext c, ref RealtimeState state) => state.Written();
    public static void OnClose(ref ConnectionContext c, ref RealtimeState state) => state.Close();
    public static void OnTimer(ref ConnectionContext c, ref RealtimeState state, int id) => c.Abort();
}

internal struct RealtimeState
{
    const int Small = 129; // Upgrade response or any control or counter reply.
    [ThreadStatic] static byte[]? spare;
    byte[]? output;
    EchoStream? echo;
    byte[]? fragments;
    long sequence, total;
    int collected;
    Endpoint endpoint;
    bool fragmented;

    internal readonly byte[] Buffer => output!;

    byte[] Output(int count = Small)
    {
        if (output != null && output.Length >= count) return output;
        if (output != null) Written();
        if (count > Small) return output = ArrayPool<byte>.Shared.Rent(count);
        output = spare ?? new byte[Small];
        spare = null;
        return output;
    }

    // The pending range is borrowed through OnWritable or OnClose. A second
    // ready connection on this worker can never borrow the same storage.
    internal void Written()
    {
        if (output == null) return;
        if (output.Length > Small) ArrayPool<byte>.Shared.Return(output);
        else if (spare == null) spare = output;
        else return;
        output = null;
    }

    internal void Close()
    {
        Written();
        echo?.Dispose();
        echo = null;
    }

    Reply Upgrade(ReadOnlySpan<byte> input)
    {
        var prefix = input[..Math.Min(input.Length, WebSocketHandshake.Limit)];
        int end = prefix.IndexOf("\r\n\r\n"u8);
        if (end < 0 && prefix.Length < WebSocketHandshake.Limit) return Reply.More;
        endpoint = WebSocketHandshake.Parse(end < 0 ? default : prefix[..(end + 2)],
            out var key, out var deflate, out bool badVersion);
        var bytes = Output(deflate.Enabled ? 320 : Small);
        if (endpoint == Endpoint.Handshake)
        {
            var error = badVersion ? WebSocketHandshake.BadVersion : WebSocketHandshake.BadRequest;
            error.CopyTo(bytes);
            return new(input.Length, bytes.AsMemory(0, error.Length), true);
        }
        int written = WebSocketHandshake.Write(bytes, key, deflate);
        if (endpoint == Endpoint.Echo) echo = new(deflate.Enabled);
        return new(end + 4, bytes.AsMemory(0, written));
    }

    internal Reply Parse(ReadOnlySpan<byte> input)
    {
        if (endpoint == Endpoint.Handshake) return Upgrade(input);
        if (echo is { Remaining: > 0 }) return Echo(input, 0);
        // The common state update is one complete masked binary frame.
        if (endpoint == Endpoint.Counter && !fragmented &&
            input.Length >= 22 && input[0] == 0x82 && input[1] == 0x90)
        {
            long mask = (long)ReadUInt32BigEndian(input[2..]) * 0x100000001L;
            return Update(22, ReadInt64BigEndian(input[6..]) ^ mask, ReadInt64BigEndian(input[14..]) ^ mask);
        }
        int error = WebSocketFrame.Read(input, echo?.Deflate == true, out var frame);
        if (error != 0) return Fail(input.Length, error);
        if (frame.Header == 0) return Reply.More;
        if (frame.Code >= Opcode.Close) return Control(input, frame);
        if (echo == null) return Counter(input, frame);
        error = echo.Begin(frame);
        if (error != 0) return Fail(input.Length, error);
        return Echo(input[frame.Header..], frame.Header);
    }

    Reply Fail(int consumed, int status)
    {
        var bytes = Output();
        bytes[0] = 0x88;
        bytes[1] = 2;
        WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)status);
        return new(consumed, bytes.AsMemory(0, 4), true);
    }

    Reply Control(ReadOnlySpan<byte> input, in WebSocketFrame frame)
    {
        int end = frame.Header + frame.Length;
        if (input.Length < end) return Reply.More;
        if (frame.Code == Opcode.Pong) return new(end, default);
        var bytes = Output();
        var data = bytes.AsSpan(2, frame.Length);
        WebSocketFrame.Decode(input[frame.Header..end], data, frame.Mask);
        bool close = frame.Code == Opcode.Close;
        if (close && data.Length != 0)
        {
            int status = ReadUInt16BigEndian(data);
            if (status is < 1000 or 1004 or 1005 or 1006 or > 1014 and < 3000 or >= 5000)
                return Fail(end, 1002);
            if (!Utf8.IsValid(data[2..])) return Fail(end, 1007);
        }
        bytes[0] = close ? (byte)0x88 : (byte)0x8a;
        bytes[1] = (byte)frame.Length;
        return new(end, bytes.AsMemory(0, 2 + frame.Length), close);
    }

    Reply Counter(ReadOnlySpan<byte> input, in WebSocketFrame frame)
    {
        if ((frame.Code == Opcode.Continue) != fragmented) return Fail(input.Length, 1002);
        if (frame.Code == Opcode.Text) return Fail(input.Length, 1003);
        if (frame.Length > 16 - collected) return Fail(input.Length, 1009);
        int end = frame.Header + frame.Length;
        if (input.Length < end) return Reply.More;
        if (frame.Final && frame.Length + collected != 16) return Fail(end, 1008);
        fragments ??= new byte[16];
        WebSocketFrame.Decode(input[frame.Header..end], fragments.AsSpan(collected), frame.Mask);
        collected += frame.Length;
        fragmented = !frame.Final;
        if (fragmented) return new(end, default);
        collected = 0;
        return Update(end, ReadInt64BigEndian(fragments), ReadInt64BigEndian(fragments.AsSpan(8)));
    }

    Reply Update(int consumed, long next, long delta)
    {
        long sum = unchecked(total + delta);
        if (sequence == long.MaxValue || next != sequence + 1 || ((total ^ sum) & (delta ^ sum)) < 0)
            return Fail(consumed, 1008);
        sequence = next;
        total = sum;
        var bytes = Output();
        bytes[0] = 0x82;
        bytes[1] = 16;
        WriteInt64BigEndian(bytes.AsSpan(2), sequence);
        WriteInt64BigEndian(bytes.AsSpan(10), total);
        return new(consumed, bytes.AsMemory(0, 18));
    }

    // Bound the borrow to one chunk, even for a 64-bit wire length. Control
    // frames may interrupt a message between frames but never inside a frame.
    Reply Echo(ReadOnlySpan<byte> payload, int header)
    {
        var stream = echo!;
        if (payload.IsEmpty && stream.Remaining > 0) return new(header, default);
        int limit = stream.Compressed ? WebSocketDeflate.Block : EchoStream.Chunk;
        int count = Math.Min(Math.Min(payload.Length, stream.Remaining), limit);
        int offset = count <= 125 ? 2 : 4;
        var bytes = Output(offset + count);
        var data = bytes.AsSpan(offset, count);
        WebSocketFrame.Decode(payload[..count], data, stream.Mask);
        bool last = stream.Final && count == stream.Remaining;
        bool startCompressed = stream.Compressed && stream.Outgoing != Opcode.Continue;
        bytes[0] = (byte)((last ? 128 : 0) | (startCompressed ? 64 : 0) | (byte)stream.Outgoing);
        bytes[1] = (byte)(offset == 2 ? count : 126);
        if (offset == 4) WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)count);
        int error = stream.Advance(data, last);
        if (error != 0) return Fail(header + count, error);
        return new(header + count, bytes.AsMemory(0, offset + count));
    }
}
