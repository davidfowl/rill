using System.Buffers;
using System.Text;

namespace Rill.Samples;

// Borrow request-line slices only while OnRead owns the input. This server
// accepts origin-form HTTP/1.1 requests with no body. Never guess body length.
internal readonly ref struct HttpRequest(ReadOnlySpan<byte> method, ReadOnlySpan<byte> path, bool close)
{
    internal readonly ReadOnlySpan<byte> Method = method;
    internal readonly ReadOnlySpan<byte> Path = path;
    internal readonly bool Close = close;

    static readonly SearchValues<byte> Token = SearchValues.Create(
        "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ!#$%&'*+-.^_\x60|~"u8);

    static bool IsToken(ReadOnlySpan<byte> value) => !value.IsEmpty && !value.ContainsAnyExcept(Token);

    // Includes the final field's CRLF and excludes the empty line.
    internal static bool TryParse(ReadOnlySpan<byte> head, out HttpRequest request)
    {
        request = default;
        int end = head.IndexOf("\r\n"u8);
        if (end < 0) return false;
        var line = head[..end];
        int space = line.IndexOf((byte)' ');
        if (space <= 0 || !IsToken(line[..space])) return false;
        var target = line[(space + 1)..];
        ReadOnlySpan<byte> suffix = " HTTP/1.1"u8;
        if (!target.StartsWith("/"u8) || !target.EndsWith(suffix)) return false;
        target = target[..^suffix.Length];
        if (target.ContainsAnyExceptInRange((byte)0x21, (byte)0x7e) || target.Contains((byte)'#')) return false;
        int query = target.IndexOf((byte)'?');

        bool host = false, length = false, close = false;
        var fields = head[(end + 2)..];
        while (!fields.IsEmpty)
        {
            int next = fields.IndexOf("\r\n"u8);
            if (next < 0) return false;
            var field = fields[..next];
            fields = fields[(next + 2)..];
            int colon = field.IndexOf((byte)':');
            if (colon <= 0 || !IsToken(field[..colon])) return false;
            var name = field[..colon];
            var value = field[(colon + 1)..].Trim(" \t"u8);
            foreach (byte b in value)
                if ((b < 32 && b != 9) || b == 127) return false;

            if (Ascii.EqualsIgnoreCase(name, "Host"u8))
            {
                if (host || value.IsEmpty || value.ContainsAnyExceptInRange((byte)0x21, (byte)0x7e) ||
                    value.ContainsAny(",/@?#"u8)) return false;
                host = true;
            }
            else if (Ascii.EqualsIgnoreCase(name, "Content-Length"u8))
            {
                if (length || value.IsEmpty || value.ContainsAnyExcept((byte)'0')) return false;
                length = true;
            }
            else if (Ascii.EqualsIgnoreCase(name, "Transfer-Encoding"u8)) return false;
            else if (Ascii.EqualsIgnoreCase(name, "Connection"u8))
            {
                foreach (var range in value.Split((byte)','))
                {
                    var option = value[range].Trim(" \t"u8);
                    if (option.IsEmpty) continue;
                    if (!IsToken(option)) return false;
                    if (Ascii.EqualsIgnoreCase(option, "close"u8)) close = true;
                }
            }
        }
        if (!host) return false;
        request = new(line[..space], query < 0 ? target : target[..query], close);
        return true;
    }
}
