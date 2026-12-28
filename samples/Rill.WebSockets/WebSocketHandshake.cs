using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Rill.Samples;

internal enum Endpoint : byte { Handshake, Counter, Echo }

internal static class WebSocketHandshake
{
    // Sample policy for the HTTP upgrade request, including the final CRLF.
    // Once upgraded, the frame and message limits apply independently.
    internal const int Limit = 8 * 1024;
    // RFC 6455 section 4.2.2. Validate the decoded nonce but hash the
    // original Base64 text followed by the ASCII GUID.
    const int NonceBytes = 16, GuidBytes = 36;
    const int EncodedKeyBytes = (NonceBytes + 2) / 3 * 4;
    const int DecodeCapacity = EncodedKeyBytes / 4 * 3;
    const int EncodedAcceptBytes = (SHA1.HashSizeInBytes + 2) / 3 * 4;
    static ReadOnlySpan<byte> Prefix => "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "u8;
    internal static ReadOnlySpan<byte> BadRequest => "HTTP/1.1 400 Bad Request\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8;
    internal static ReadOnlySpan<byte> BadVersion => "HTTP/1.1 426 Upgrade Required\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\nConnection: Upgrade, close\r\nContent-Length: 0\r\n\r\n"u8;

    static bool Contains(ReadOnlySpan<byte> list, ReadOnlySpan<byte> token)
    {
        foreach (var range in list.Split((byte)','))
            if (Ascii.EqualsIgnoreCase(list[range].Trim(" \t"u8), token)) return true;
        return false;
    }

    // The caller has already bounded the request and found its terminating CRLF.
    internal static Endpoint Parse(ReadOnlySpan<byte> request, out ReadOnlySpan<byte> key,
        out DeflateOffer deflate, out bool badVersion)
    {
        key = default;
        badVersion = false;
        deflate = default;
        int end = request.IndexOf("\r\n"u8);
        if (end <= 13 || !request.StartsWith("GET "u8) || !request[..end].EndsWith(" HTTP/1.1"u8))
            return default;
        var path = request[4..(end - 9)];
        int query = path.IndexOf((byte)'?');
        if (path.ContainsAnyExceptInRange((byte)33, (byte)126) || path.Contains((byte)'#')) return default;
        if (query >= 0) path = path[..query];
        var endpoint = path.SequenceEqual("/state"u8) ? Endpoint.Counter :
            path.SequenceEqual("/echo"u8) || path.SequenceEqual("/"u8) ? Endpoint.Echo : Endpoint.Handshake;
        if (endpoint == Endpoint.Handshake) return default;

        bool host = false, upgrade = false, connection = false, length = false;
        ReadOnlySpan<byte> version = default;
        var lines = request[(end + 2)..];
        while (!lines.IsEmpty)
        {
            end = lines.IndexOf("\r\n"u8);
            if (end <= 0) return default;
            var line = lines[..end];
            lines = lines[(end + 2)..];
            int colon = line.IndexOf((byte)':');
            if (colon <= 0) return default;
            var name = line[..colon];
            foreach (byte ch in name)
                if (!char.IsAsciiLetterOrDigit((char)ch) && !"!#$%&'*+-.^_|~\x60"u8.Contains(ch)) return default;
            var value = line[(colon + 1)..].Trim(" \t"u8);
            foreach (byte ch in value)
                if ((ch < 32 && ch != 9) || ch == 127) return default;
            if (Ascii.EqualsIgnoreCase(name, "Host"u8))
            {
                if (host || value.IsEmpty || value.ContainsAny(" \t,"u8)) return default;
                host = true;
            }
            else if (Ascii.EqualsIgnoreCase(name, "Connection"u8)) connection |= Contains(value, "upgrade"u8);
            else if (Ascii.EqualsIgnoreCase(name, "Upgrade"u8)) upgrade |= Contains(value, "websocket"u8);
            else if (Ascii.EqualsIgnoreCase(name, "Sec-WebSocket-Key"u8))
            {
                if (!key.IsEmpty || value.Length != EncodedKeyBytes) return default;
                key = value;
            }
            else if (Ascii.EqualsIgnoreCase(name, "Sec-WebSocket-Version"u8))
            {
                if (!version.IsEmpty || value.IsEmpty) return default;
                version = value;
            }
            else if (endpoint == Endpoint.Echo && !deflate.Enabled && Ascii.EqualsIgnoreCase(name, "Sec-WebSocket-Extensions"u8))
                deflate = DeflateOffer.Select(value);
            else if (Ascii.EqualsIgnoreCase(name, "Transfer-Encoding"u8)) return default;
            else if (Ascii.EqualsIgnoreCase(name, "Content-Length"u8))
            {
                if (length || !value.SequenceEqual("0"u8)) return default;
                length = true;
            }
        }
        Span<byte> decoded = stackalloc byte[DecodeCapacity];
        if (!host || !connection || !upgrade || key.Length != EncodedKeyBytes || version.IsEmpty ||
            Base64.DecodeFromUtf8(key, decoded, out _, out int size) != OperationStatus.Done || size != NonceBytes)
            return default;
        badVersion = !version.SequenceEqual("13"u8);
        return badVersion ? default : endpoint;
    }

    internal static int Write(Span<byte> output, ReadOnlySpan<byte> key, DeflateOffer deflate)
    {
        Span<byte> material = stackalloc byte[EncodedKeyBytes + GuidBytes];
        key.CopyTo(material);
        "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"u8.CopyTo(material[EncodedKeyBytes..]);
        Span<byte> hash = stackalloc byte[SHA1.HashSizeInBytes];
        SHA1.HashData(material, hash);
        Prefix.CopyTo(output);
        Base64.EncodeToUtf8(hash, output[Prefix.Length..], out _, out _);
        int written = Prefix.Length + EncodedAcceptBytes;
        "\r\n"u8.CopyTo(output[written..]);
        written += 2;
        if (deflate.Enabled) written += deflate.Write(output[written..]);
        "\r\n"u8.CopyTo(output[written..]);
        return written + 2;
    }
}
