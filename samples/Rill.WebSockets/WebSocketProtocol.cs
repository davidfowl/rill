using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Rill.Samples;

internal readonly struct WebSocketProtocol : IProtocol<RealtimeState>
{
    public static void OnOpen(ref ConnectionContext c, ref RealtimeState state)
    {
        state = default;
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }

    public static void OnRead(ref ConnectionContext c, ref RealtimeState state, ReadOnlySpan<byte> input) =>
        ProtocolDriver.Apply(ref c, state.Parse(input, borrowUpgrade: true));

    public static void OnWritable(ref ConnectionContext c, ref RealtimeState state) => state.Written();

    public static void OnTimer(ref ConnectionContext c, ref RealtimeState state, int id) => c.Abort();
}

// Each connection owns a little replicated counter. Client updates contain
// sequence and signed delta. Responses carry sequence and accumulated state.
internal struct RealtimeState
{
    // One spare per worker. A short write keeps the array in the connection
    // until the full response drains. Closing early drops the outstanding array.
    [ThreadStatic] static byte[]? spare;
    byte[]? reply;
    bool sendingUpgrade;
    long sequence, total;

    internal void Written()
    {
        if (!sendingUpgrade) return;
        spare ??= reply;
        reply = new byte[18];
        sendingUpgrade = false;
    }

    static ReadOnlySpan<byte> Header(ReadOnlySpan<byte> lines, ReadOnlySpan<byte> name)
    {
        while (!lines.IsEmpty)
        {
            int i = lines.IndexOf("\r\n"u8);
            var line = i < 0 ? lines : lines[..i];
            if (line.Length > name.Length && line[name.Length] == ':' &&
                Ascii.EqualsIgnoreCase(line[..name.Length], name))
                return line[(name.Length + 1)..].Trim((byte)32);
            if (i < 0) break;
            lines = lines[(i + 2)..];
        }
        return default;
    }

    static bool WantsUpgrade(ReadOnlySpan<byte> value)
    {
        while (!value.IsEmpty)
        {
            int comma = value.IndexOf((byte)',');
            if (Ascii.EqualsIgnoreCase((comma < 0 ? value : value[..comma]).Trim((byte)32), "Upgrade"u8)) return true;
            if (comma < 0) break;
            value = value[(comma + 1)..];
        }
        return false;
    }

    Reply Upgrade(ReadOnlySpan<byte> input, bool borrowUpgrade)
    {
        int end = input.IndexOf("\r\n\r\n"u8);
        if (end < 0) return Reply.More;
        ReadOnlySpan<byte> request = "GET /state HTTP/1.1\r\n"u8;
        if (!input[..end].StartsWith(request)) return Reply.Abort;
        var lines = input[request.Length..end];
        var key = Header(lines, "Sec-WebSocket-Key"u8);
        Span<byte> decoded = stackalloc byte[18];
        if (key.Length != 24 ||
            !Header(lines, "Sec-WebSocket-Version"u8).SequenceEqual("13"u8) ||
            !Ascii.EqualsIgnoreCase(Header(lines, "Upgrade"u8), "websocket"u8) ||
            !WantsUpgrade(Header(lines, "Connection"u8)) ||
            Base64.DecodeFromUtf8(key, decoded, out _, out int written) != OperationStatus.Done || written != 16)
            return Reply.Abort;
        Span<byte> material = stackalloc byte[60];
        key.CopyTo(material);
        "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"u8.CopyTo(material[24..]);
        Span<byte> hash = stackalloc byte[20];
        SHA1.HashData(material, hash);
        ReadOnlySpan<byte> prefix = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "u8;
        var bytes = (borrowUpgrade ? spare : null) ?? new byte[prefix.Length + 28 + 4];
        if (borrowUpgrade)
        {
            spare = null;
            reply = bytes;
            sendingUpgrade = true;
        }
        else reply = new byte[18]; // The session facade has no write completion callback.
        prefix.CopyTo(bytes);
        Base64.EncodeToUtf8(hash, bytes.AsSpan(prefix.Length), out _, out _);
        "\r\n\r\n"u8.CopyTo(bytes.AsSpan(bytes.Length - 4));
        return new(end + 4, bytes);
    }

    internal Reply Parse(ReadOnlySpan<byte> input, bool borrowUpgrade = false)
    {
        if (reply == null) return Upgrade(input, borrowUpgrade);
        if (input.Length < 2) return Reply.More;
        int length = input[1] & 127;
        if ((input[1] & 128) == 0 || length > 125) return Reply.Abort;
        if (input.Length < 6 + length) return Reply.More;
        if (length + 2 > reply.Length)
        {
            if (input[0] is not (0x88 or 0x89)) return Reply.Abort;
            reply = new byte[127];
        }
        reply[1] = (byte)length;
        for (int i = 0; i < length; i++) reply[i + 2] = (byte)(input[6 + i] ^ input[2 + (i & 3)]);
        switch (input[0])
        {
            case 0x89: reply[0] = 0x8a; break;
            case 0x88 when length != 1: reply[0] = 0x88; break;
            case 0x82 when length == 16:
                if (ReadInt64BigEndian(reply.AsSpan(2)) != ++sequence) return Reply.Abort;
                total = checked(total + ReadInt64BigEndian(reply.AsSpan(10)));
                WriteInt64BigEndian(reply.AsSpan(10), total);
                reply[0] = 0x82;
                break;
            default: return Reply.Abort;
        }
        return new(6 + length, reply.AsMemory(0, 2 + length), input[0] == 0x88);
    }
}
