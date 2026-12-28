using System.Buffers.Text;
using System.IO.Compression;
using System.Text;

namespace Rill.Samples;

// An echo can reuse the peer's DEFLATE blocks after checking the decoded
// message. Both directions must have compatible history and window limits.
internal readonly record struct DeflateOffer(int Window, bool Reset, bool ServerWindow)
{
    internal bool Enabled => Window != 0;

    internal static DeflateOffer Select(ReadOnlySpan<byte> extensions)
    {
        foreach (var part in extensions.Split((byte)','))
        {
            var choice = Parse(extensions[part].Trim(" \t"u8));
            if (choice.Enabled) return choice;
        }
        return default;
    }

    static DeflateOffer Parse(ReadOnlySpan<byte> offer)
    {
        int serverBits = 15, clientBits = 15;
        bool serverWindow = false, clientWindow = false, serverReset = false, clientReset = false;
        int i = 0;
        foreach (var part in offer.Split((byte)';'))
        {
            var p = offer[part].Trim(" \t"u8);
            if (i++ == 0)
            {
                if (!Ascii.EqualsIgnoreCase(p, "permessage-deflate"u8)) return default;
                continue;
            }
            int eq = p.IndexOf((byte)'=');
            var key = eq < 0 ? p : p[..eq].TrimEnd(" \t"u8);
            if (!serverReset && eq < 0 && Ascii.EqualsIgnoreCase(key, "server_no_context_takeover"u8))
                serverReset = true;
            else if (!clientReset && eq < 0 && Ascii.EqualsIgnoreCase(key, "client_no_context_takeover"u8))
                clientReset = true;
            else if (!clientWindow && Ascii.EqualsIgnoreCase(key, "client_max_window_bits"u8))
            {
                clientWindow = true;
                if (eq >= 0 && !Bits(p[(eq + 1)..], out clientBits)) return default;
            }
            else if (!serverWindow && eq >= 0 && Ascii.EqualsIgnoreCase(key, "server_max_window_bits"u8))
            {
                serverWindow = true;
                if (!Bits(p[(eq + 1)..], out serverBits)) return default;
            }
            else return default;
        }
        // A smaller server window requires permission to constrain the
        // sender's window too. Skip this offer if that was not granted.
        if (serverBits < 15 && !clientWindow) return default;
        return new(Math.Min(serverBits, clientBits), serverReset || clientReset, serverWindow);
    }

    static bool Bits(ReadOnlySpan<byte> text, out int bits)
    {
        text = text.Trim(" \t"u8);
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"') text = text[1..^1];
        return Utf8Parser.TryParse(text, out bits, out int n) && n == text.Length &&
            bits is >= 8 and <= 15 && text.Length == (bits < 10 ? 1 : 2);
    }

    internal int Write(Span<byte> output)
    {
        ReadOnlySpan<byte> name = "Sec-WebSocket-Extensions: permessage-deflate"u8;
        name.CopyTo(output);
        int used = name.Length;
        if (Reset)
        {
            ReadOnlySpan<byte> flags = "; server_no_context_takeover; client_no_context_takeover"u8;
            flags.CopyTo(output[used..]);
            used += flags.Length;
        }
        if (ServerWindow || Window < 15)
        {
            ReadOnlySpan<byte> a = "; server_max_window_bits="u8, b = "; client_max_window_bits="u8;
            a.CopyTo(output[used..]);
            used += a.Length;
            Utf8Formatter.TryFormat(Window, output[used..], out int n);
            used += n;
            if (Window < 15)
            {
                b.CopyTo(output[used..]);
                used += b.Length;
                Utf8Formatter.TryFormat(Window, output[used..], out n);
                used += n;
            }
        }
        "\r\n"u8.CopyTo(output[used..]);
        return used + 2;
    }
}

// Keep one inflater for a negotiated connection. Only compressed messages
// contribute to its dictionary. No compression work on ordinary frames.
internal static class WebSocketDeflate
{
    internal const int Block = 1024;
    const int InflateBufferBytes = 4 * 1024; // Drain in chunks regardless of the decompressed size.
    static readonly Input Feed = new();
    [ThreadStatic] static MemoryStream? staging;

    // Read is synchronous and never calls application code. Resolve the
    // scratch buffer on the thread doing this read, including after a steal.
    // The inflater retains its own dictionary and any unconsumed input.
    sealed class Input : Stream
    {
        public override int Read(byte[] buffer, int offset, int count) => staging!.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => staging!.Read(buffer);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    internal static DeflateStream Open() => new(Feed, CompressionMode.Decompress, leaveOpen: true);

    internal static int Check(DeflateStream inflater, ReadOnlySpan<byte> wire, EchoStream message, bool last)
    {
        var source = staging ??= new MemoryStream(Block + 4);
        source.SetLength(0);
        source.Write(wire);
        // RFC 7692 omits the final four octets of the sync flush.
        if (last) source.Write([0, 0, 255, 255]);
        source.Position = 0;
        Span<byte> buffer = stackalloc byte[InflateBufferBytes];
        try
        {
            int n;
            while ((n = inflater.Read(buffer)) > 0)
            {
                int error = message.CheckPayload(buffer[..n]);
                if (error != 0) return error;
            }
            return source.Position == source.Length ? 0 : 1002;
        }
        catch (InvalidDataException) { return 1002; }
    }
}
