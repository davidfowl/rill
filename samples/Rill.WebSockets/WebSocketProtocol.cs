using System.Buffers;
using System.Runtime.CompilerServices;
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
        var reply = state.Read(input);
        if (reply.Consumed == 0) return;
        c.Consume(reply.Consumed);
        if (reply.Length != 0) c.Write(state.Buffer, 0, reply.Length);
        if (reply.Close) c.Close();
        else if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }

    public static void OnWritable(ref ConnectionContext c, ref RealtimeState state) => state.Written();
    public static void OnClose(ref ConnectionContext c, ref RealtimeState state) => state.Close();
    public static void OnTimer(ref ConnectionContext c, ref RealtimeState state, int id) => c.Abort();
}

internal struct RealtimeState
{
    // The counter route exchanges two big-endian Int64 values. Only the
    // client supplies a four-byte mask. Both frames use a short header.
    const int CounterPayloadBytes = 2 * sizeof(long);
    const int CounterRequestBytes = 2 + sizeof(uint) + CounterPayloadBytes;
    const int CounterReplyBytes = 2 + CounterPayloadBytes;

    const ushort CounterHeader = 0x8200 | CounterPayloadBytes; // FIN + binary
    const ushort MaskedCounterHeader = CounterHeader | 0x80;

    // Size the reusable buffer for the basic upgrade response. It also
    // holds any control reply or seven counter replies. Negotiating deflate
    // needs extra room for the extension header on the upgrade alone.
    const int Small = 129;
    const int ExtendedUpgradeBytes = 320;
    [ThreadStatic] static byte[]? spare;
    byte[]? output;
    // Routes never change after upgrade. Share one reference slot between
    // the echo stream and the counter's optional 16-byte reassembly buffer.
    object? message;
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
        (message as EchoStream)?.Dispose();
        message = null;
    }

    Result Upgrade(ReadOnlySpan<byte> input)
    {
        var prefix = input[..Math.Min(input.Length, WebSocketHandshake.Limit)];
        int end = prefix.IndexOf("\r\n\r\n"u8);
        if (end < 0 && prefix.Length < WebSocketHandshake.Limit) return default;
        endpoint = WebSocketHandshake.Parse(end < 0 ? default : prefix[..(end + 2)],
            out var key, out var deflate, out bool badVersion);
        var bytes = Output(deflate.Enabled ? ExtendedUpgradeBytes : Small);
        if (endpoint == Endpoint.Handshake)
        {
            var error = badVersion ? WebSocketHandshake.BadVersion : WebSocketHandshake.BadRequest;
            error.CopyTo(bytes);
            return new(input.Length, error.Length, true);
        }
        int written = WebSocketHandshake.Write(bytes, key, deflate);
        if (endpoint == Endpoint.Echo) message = new EchoStream(deflate.Enabled);
        return new(end + 4, written);
    }

    // The connection already owns the output buffer. Return only the two
    // cursor advances and the close decision. Even a large echo submits
    // at most one 16 KiB range. Keep the conversion checked.
    internal readonly struct Result(int consumed, int length, bool close = false)
    {
        internal readonly int Consumed = consumed;
        internal readonly ushort Length = checked((ushort)length);
        internal readonly bool Close = close;
    }

    // The compatibility benchmark and parser tests also need the bytes.
    internal Reply Parse(ReadOnlySpan<byte> input)
    {
        var result = Read(input);
        return new(result.Consumed, result.Length == 0 ? default : Buffer.AsMemory(0, result.Length), result.Close);
    }

    internal Result Read(ReadOnlySpan<byte> input)
    {
        // The common state update is one complete masked binary frame.
        if (endpoint == Endpoint.Counter && !fragmented &&
            input.Length >= CounterRequestBytes && ReadUInt16BigEndian(input) == MaskedCounterHeader)
        {
            if (input.Length >= 2 * CounterRequestBytes) return WriteBatch(input);
            DecodeUpdate(input[..CounterRequestBytes], out long next, out long delta);
            return Update(CounterRequestBytes, next, delta);
        }
        return ReadFrame(input);
    }

    Result ReadFrame(ReadOnlySpan<byte> input)
    {
        if (endpoint == Endpoint.Handshake) return Upgrade(input);
        var echo = message as EchoStream;
        if (echo is { Remaining: > 0 }) return Echo(echo, input, 0);
        int error = WebSocketFrame.Read(input, echo?.Deflate == true, out var frame);
        if (error != 0) return Fail(input.Length, error);
        if (frame.Header == 0) return default;
        if (frame.Code >= Opcode.Close) return Control(input, frame);
        if (echo == null) return Counter(input, frame);
        error = echo.Begin(frame);
        if (error != 0) return Fail(input.Length, error);
        return Echo(echo, input[frame.Header..], frame.Header);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    Result Fail(int consumed, int status)
    {
        var bytes = Output().AsSpan(0, 4);
        WriteUInt16BigEndian(bytes, 0x8802);
        WriteUInt16BigEndian(bytes[2..], (ushort)status);
        return new(consumed, 4, true);
    }

    Result Control(ReadOnlySpan<byte> input, in WebSocketFrame frame)
    {
        int end = frame.Header + frame.Length;
        if (input.Length < end) return default;
        if (frame.Code == Opcode.Pong) return new(end, 0);
        var bytes = Output().AsSpan(0, 127);
        var data = bytes.Slice(2, frame.Length);
        WebSocketFrame.Decode(input[frame.Header..end], data, frame.Mask);
        bool close = frame.Code == Opcode.Close;
        if (close && data.Length != 0)
        {
            int error = ValidateClose(data);
            if (error != 0) return Fail(end, error);
        }
        bytes[0] = close ? (byte)0x88 : (byte)0x8a;
        bytes[1] = (byte)frame.Length;
        return new(end, 2 + data.Length, close);
    }

    static int ValidateClose(ReadOnlySpan<byte> data)
    {
        int status = ReadUInt16BigEndian(data);
        if (status is < 1000 or 1004 or 1005 or 1006 or > 1014 and < 3000 or >= 5000)
            return 1002;
        return Utf8.IsValid(data[2..]) ? 0 : 1007;
    }

    Result Counter(ReadOnlySpan<byte> input, in WebSocketFrame frame)
    {
        if ((frame.Code == Opcode.Continue) != fragmented) return Fail(input.Length, 1002);
        if (frame.Code == Opcode.Text) return Fail(input.Length, 1003);
        if (frame.Length > CounterPayloadBytes - collected) return Fail(input.Length, 1009);
        int end = frame.Header + frame.Length;
        if (input.Length < end) return default;
        if (frame.Final && frame.Length + collected != CounterPayloadBytes) return Fail(end, 1008);
        var fragments = (byte[])(message ??= new byte[CounterPayloadBytes]);
        WebSocketFrame.Decode(input[frame.Header..end], fragments.AsSpan(collected), frame.Mask);
        collected += frame.Length;
        fragmented = !frame.Final;
        if (fragmented) return new(end, 0);
        collected = 0;
        return Update(end, ReadInt64BigEndian(fragments), ReadInt64BigEndian(fragments.AsSpan(8)));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void DecodeUpdate(ReadOnlySpan<byte> input, out long next, out long delta)
    {
        long mask = (long)ReadUInt32BigEndian(input[2..]) * 0x100000001L;
        next = ReadInt64BigEndian(input[6..]) ^ mask;
        delta = ReadInt64BigEndian(input[14..]) ^ mask;
    }

    bool Apply(long next, long delta)
    {
        long sum = unchecked(total + delta);
        if (sequence == long.MaxValue || next != sequence + 1 || ((total ^ sum) & (delta ^ sum)) < 0)
            return false;
        sequence = next;
        total = sum;
        return true;
    }

    readonly void Encode(Span<byte> bytes)
    {
        WriteUInt16BigEndian(bytes, CounterHeader);
        WriteInt64BigEndian(bytes[2..], sequence);
        WriteInt64BigEndian(bytes[10..], total);
    }

    Result Update(int consumed, long next, long delta)
    {
        if (!Apply(next, delta)) return Fail(consumed, 1008);
        Encode(Output().AsSpan(0, CounterReplyBytes));
        return new(consumed, CounterReplyBytes);
    }

    // The first header is already checked. Only batch complete frames
    // already in this read. Seven distinct replies fit the existing 129-byte
    // upgrade buffer. Stop before a control, fragment or invalid update so
    // the valid prefix drains before the next turn handles that frame.
    Result WriteBatch(ReadOnlySpan<byte> input)
    {
        var bytes = Output().AsSpan(0, Small);
        int consumed = 0, written = 0;
        do
        {
            DecodeUpdate(input.Slice(consumed, CounterRequestBytes), out long next, out long delta);
            if (!Apply(next, delta)) break;
            Encode(bytes.Slice(written, CounterReplyBytes));
            consumed += CounterRequestBytes;
            written += CounterReplyBytes;
        }
        while (written + CounterReplyBytes <= Small && input.Length - consumed >= CounterRequestBytes &&
            ReadUInt16BigEndian(input[consumed..]) == MaskedCounterHeader);
        return consumed == 0 ? Fail(CounterRequestBytes, 1008) : new(consumed, written);
    }

    // Bound the borrow to one chunk, even for a 64-bit wire length. Control
    // frames may interrupt a message between frames but never inside a frame.
    Result Echo(EchoStream stream, ReadOnlySpan<byte> payload, int header)
    {
        if (payload.IsEmpty && stream.Remaining > 0) return new(header, 0);
        int limit = stream.Compressed ? WebSocketDeflate.Block : EchoStream.Chunk;
        int count = Math.Min(Math.Min(payload.Length, stream.Remaining), limit);
        int offset = count <= WebSocketFrame.MaxShortPayload ? 2 : 4;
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
        return new(header + count, offset + count);
    }
}
