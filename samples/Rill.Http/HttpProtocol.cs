namespace Rill.Samples;

internal struct HttpState
{
    // Sample policy. The entire request head including CRLF CRLF must fit
    // here or we return 431. Rill must also allow that much retained input.
    const int MaxHeaderBytes = 8 * 1024;
    int scanned;

    internal Reply Parse(ReadOnlySpan<byte> input)
    {
        // The transport retains the incomplete prefix. Only rescan the last
        // three bytes where a split terminator can begin.
        var head = input[..Math.Min(MaxHeaderBytes, input.Length)];
        int offset = head[scanned..].IndexOf("\r\n\r\n"u8);
        if (offset < 0)
        {
            if (head.Length == MaxHeaderBytes) return new(head.Length, Objects.TooLarge, true);
            scanned = Math.Max(0, head.Length - 3);
            return Reply.More;
        }

        int consumed = scanned + offset + 4;
        scanned = 0;
        if (!HttpRequest.TryParse(head[..(consumed - 2)], out var request))
            return new(consumed, Objects.BadRequest, true);
        if (!request.Method.SequenceEqual("GET"u8)) return new(consumed, Objects.MethodNotAllowed, true);
        if (request.Path.SequenceEqual("/object"u8))
            return new(consumed, request.Close ? Objects.Closing.Response : Objects.Response, request.Close);
        if (request.Path.SequenceEqual("/probe"u8))
            return new(consumed, request.Close ? Objects.Closing.Probe : Objects.Probe, request.Close);
        return new(consumed, Objects.NotFound, true);
    }
}

internal readonly struct HttpProtocol : IProtocol<HttpState>
{
    public static void OnOpen(ref ConnectionContext c, ref HttpState state)
    {
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }

    public static void OnRead(ref ConnectionContext c, ref HttpState state, ReadOnlySpan<byte> input) =>
        ProtocolDriver.Apply(ref c, state.Parse(input));

    public static void OnTimer(ref ConnectionContext c, ref HttpState state, int id) => c.Abort();
}

internal static class Objects
{
    // Fixed 1 MiB benchmark body. Keep both Content-Length fields in sync.
    public const int Size = 1 << 20;
    public static readonly byte[] Response = Make();
    internal static readonly byte[] Probe = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok"u8.ToArray();
    internal static readonly byte[] BadRequest = "HTTP/1.1 400 Bad Request\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray();
    internal static readonly byte[] NotFound = "HTTP/1.1 404 Not Found\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray();
    internal static readonly byte[] MethodNotAllowed = "HTTP/1.1 405 Method Not Allowed\r\nAllow: GET\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray();
    internal static readonly byte[] TooLarge = "HTTP/1.1 431 Request Header Fields Too Large\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"u8.ToArray();

    // Prepare the close variant only for clients that request it.
    internal static class Closing
    {
        internal static readonly byte[] Response = Make(true);
        internal static readonly byte[] Probe = "HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: 2\r\n\r\nok"u8.ToArray();
    }

    static byte[] Make(bool close = false)
    {
        var header = close
            ? "HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/octet-stream\r\nContent-Length: 1048576\r\n\r\n"u8
            : "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: 1048576\r\n\r\n"u8;
        byte[] data = new byte[header.Length + Size];
        header.CopyTo(data);
        new Random(53).NextBytes(data.AsSpan(header.Length));
        return data;
    }
}
