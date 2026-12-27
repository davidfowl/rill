using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;
using Rill;

namespace Lab;

// Narrow protocol examples. All request parsing is incremental.
// All front ends use exactly the same parsers and response storage.
// Timed runs maintain an idle deadline even on connections with no traffic.
internal static class ProtocolDriver
{
    internal static readonly bool Timed = Environment.GetEnvironmentVariable("RILL_API") is "timed" or "inline-timed";
    internal static void Reset(ref ConnectionContext c) => c.ScheduleAfter(TimeSpan.FromMinutes(5), 1);

    internal static void Apply(ref ConnectionContext c, Reply frame)
    {
        if (frame.Consumed == 0)
        {
            if (frame.Close) c.Abort();
            return;
        }
        c.Consume(frame.Consumed);
        if (!frame.Output.IsEmpty) c.Write(frame.Output);
        if (frame.Close) c.Close();
        else if (Timed) Reset(ref c);
    }
}

internal sealed class Objects : ISession, IProtocol
{
    public const int Size = 1 << 20;
    public static readonly byte[] Response = Make();
    internal static readonly byte[] Probe = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok"u8.ToArray();
    static byte[] Make()
    {
        var header = "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: 1048576\r\n\r\n"u8;
        byte[] data = new byte[header.Length + Size];
        header.CopyTo(data);
        new Random(53).NextBytes(data.AsSpan(header.Length));
        return data;
    }
    public void OnOpen(ref ConnectionContext c)
    {
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public void OnTimer(ref ConnectionContext c, int timerId) => c.Abort();
    public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => ProtocolDriver.Apply(ref c, Parse(input));
    public Reply Receive(ReadOnlySpan<byte> input) => Parse(input);

    internal static Reply Parse(ReadOnlySpan<byte> input)
    {
        int end = input.IndexOf("\r\n\r\n"u8);
        if (end < 0) return Reply.More;
        if (input.StartsWith("GET /probe HTTP/1.1\r\n"u8)) return new(end + 4, Probe);
        if (!input.StartsWith("GET /object HTTP/1.1\r\n"u8))
            return new(end + 4, "HTTP/1.1 400 Bad Request\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray(), true);
        return new(end + 4, Response, input[..end].IndexOf("Connection: close"u8) >= 0);
    }
}

internal sealed class Cache : ISession, IProtocol
{
    public const int Batch = 16, ValueSize = 64, ResponseSize = 71;
    // Cache the encoded records contiguously. One copy per GET; only the
    // pipeline assembly buffer is session-owned.
    static readonly byte[] Store = MakeStore();
    internal static ReadOnlySpan<byte> Records => Store;
    static byte[] MakeStore()
    {
        var store = new byte[1000 * ResponseSize];
        for (int k = 0; k < 1000; k++)
        {
            var record = store.AsSpan(k * ResponseSize, ResponseSize);
            "$64\r\n"u8.CopyTo(record);
            new Random(k + 1).NextBytes(record.Slice(5, ValueSize));
            "\r\n"u8.CopyTo(record[(5 + ValueSize)..]);
        }
        return store;
    }
    readonly byte[] reply = new byte[Batch * ResponseSize];
    public void OnOpen(ref ConnectionContext c)
    {
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public void OnTimer(ref ConnectionContext c, int timerId) => c.Abort();
    public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => ProtocolDriver.Apply(ref c, Parse(input, reply));
    public Reply Receive(ReadOnlySpan<byte> input) => Parse(input, reply);

    internal static Reply Parse(ReadOnlySpan<byte> input, byte[] reply)
    {
        int used = Fill(input, reply, out int written);
        return used < 0 ? Reply.Abort : used == 0 ? Reply.More : new(used, reply.AsMemory(0, written));
    }

    internal static int Fill(ReadOnlySpan<byte> input, byte[] reply, out int written)
    {
        ReadOnlySpan<byte> prefix = "*2\r\n$3\r\nGET\r\n$3\r\n"u8;
        int frame = prefix.Length + 5, used = 0;
        written = 0;
        while (input.Length >= frame && written < reply.Length)
        {
            var key = input.Slice(prefix.Length, 3);
            if (!input.StartsWith(prefix) || !input[(frame - 2)..].StartsWith("\r\n"u8) ||
                key.IndexOfAnyExceptInRange((byte)'0', (byte)'9') >= 0) return -1;
            int index = (key[0] - 48) * 100 + (key[1] - 48) * 10 + key[2] - 48;
            Store.AsSpan(index * ResponseSize, ResponseSize).CopyTo(reply.AsSpan(written));
            written += ResponseSize;
            used += frame;
            input = input[frame..];
        }
        return used;
    }
}

// Each connection owns a little replicated counter. Client updates contain
// sequence and signed delta. Responses carry sequence and accumulated state.
internal sealed class Realtime : ISession, IProtocol
{
    RealtimeState state = new();
    public static string Accept(string nonce) => Convert.ToBase64String(SHA1.HashData(
        Encoding.ASCII.GetBytes(nonce + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));

    public void OnOpen(ref ConnectionContext c)
    {
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public void OnTimer(ref ConnectionContext c, int timerId) => c.Abort();
    public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => ProtocolDriver.Apply(ref c, state.Parse(input));
    public Reply Receive(ReadOnlySpan<byte> input) => state.Parse(input);

}

internal struct RealtimeState
{
    public RealtimeState() { }
    byte[] reply = new byte[18];
    bool upgraded;
    long sequence, total;
    // Parse the upgrade in-place. The one output array survives a partial send.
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

    Reply Upgrade(ReadOnlySpan<byte> input)
    {
        int end = input.IndexOf("\r\n\r\n"u8);
        if (end < 0) return Reply.More;
        ReadOnlySpan<byte> request = "GET /state HTTP/1.1\r\n"u8;
        if (!input[..end].StartsWith(request)) return Reply.Abort;
        var lines = input[request.Length..end];
        var key = Header(lines, "Sec-WebSocket-Key"u8);
        if (key.Length != 24 ||
            !Header(lines, "Sec-WebSocket-Version"u8).SequenceEqual("13"u8) ||
            !Ascii.EqualsIgnoreCase(Header(lines, "Upgrade"u8), "websocket"u8) ||
            !WantsUpgrade(Header(lines, "Connection"u8)) ||
            Base64.DecodeFromUtf8(key, reply, out _, out int written) != OperationStatus.Done || written != 16)
            return Reply.Abort;
        Span<byte> material = stackalloc byte[60];
        key.CopyTo(material);
        "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"u8.CopyTo(material[24..]);
        Span<byte> hash = stackalloc byte[20];
        SHA1.HashData(material, hash);
        ReadOnlySpan<byte> prefix = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "u8;
        var bytes = new byte[prefix.Length + 28 + 4];
        prefix.CopyTo(bytes);
        Base64.EncodeToUtf8(hash, bytes.AsSpan(prefix.Length), out _, out _);
        "\r\n\r\n"u8.CopyTo(bytes.AsSpan(bytes.Length - 4));
        upgraded = true;
        return new(end + 4, bytes);
    }

    internal Reply Parse(ReadOnlySpan<byte> input)
    {
        if (!upgraded) return Upgrade(input);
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
