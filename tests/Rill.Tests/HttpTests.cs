using System.Runtime.InteropServices;
using System.Text;
using Rill;
using Rill.Samples;
using Lab;

static class HttpTests
{
    static void Check(bool ok)
    {
        if (!ok) throw new IOException("HTTP framing failed");
    }

    static void CheckObject(ReadOnlyMemory<byte> response, ReadOnlySpan<byte> header)
    {
        Check(MemoryMarshal.TryGetArray(response, out var range));
        var pin = GCHandle.Alloc(range.Array, GCHandleType.Pinned);
        try { Check((pin.AddrOfPinnedObject() + range.Offset) % HttpResponseBuffer.Alignment == 0); }
        finally { pin.Free(); }
        Check(response.Length == header.Length + (1 << 20) && response.Span.StartsWith(header));
    }

    internal static void Run()
    {
        const string first = "GET /probe?health=1 HTTP/1.1\r\nHost: localhost\r\nX-Note: Connection: close\r\n\r\n";
        const string last = "GET /probe HTTP/1.1\r\nhoST: localhost\r\nContent-Length: 0\r\nconnection:\tkeep-alive, CLOSE\r\n\r\n";
        var bytes = Encoding.ASCII.GetBytes(first + last);
        var parser = new HttpState();
        for (int i = 0; i < first.Length; i++)
            Check(parser.Parse(bytes.AsSpan(0, i)) == Reply.More);
        var reply = parser.Parse(bytes);
        Check(reply.Consumed == first.Length && !reply.Close && reply.Output.Span.SequenceEqual(Objects.Probe));
        var close = parser.Parse(bytes.AsSpan(reply.Consumed));
        Check(close.Consumed == last.Length && close.Close && close.Output.Span.SequenceEqual(Objects.Closing.Probe));

        foreach (string fields in new[] { "", "Host:\r\n", "Host: a\r\nHost: b\r\n", "Host: a\r\n Bad: folded\r\n",
            "Host: a\r\nContent-Length: 1\r\n", "Host: a\r\nContent-Length: 0\r\nContent-Length: 0\r\n",
            "Host: a\r\nTransfer-Encoding: chunked\r\n", "Host: a\r\nContent-Length : 0\r\n",
            "Host: a\r\nX: a\nb\r\n" })
        {
            var request = Encoding.ASCII.GetBytes("GET /probe HTTP/1.1\r\n" + fields + "\r\n" + last);
            var bad = parser.Parse(request);
            Check(bad.Close && bad.Output.Span.SequenceEqual(Objects.BadRequest));
        }
        Check(parser.Parse(new byte[8192]).Output.Span.StartsWith("HTTP/1.1 431 "u8));
        Check(parser.Parse("GET /absent HTTP/1.1\r\nHost: a\r\n\r\n"u8).Output.Span.StartsWith("HTTP/1.1 404 "u8));
        Check(parser.Parse("PUT /probe HTTP/1.1\r\nHost: a\r\n\r\n"u8).Output.Span.StartsWith("HTTP/1.1 405 "u8));

        using var server = new Server<HttpProtocol, HttpState>(new Options { Workers = 1 });
        using var peer = new Peer(server.Port);
        peer.Send(bytes);
        peer.Expect(Objects.Probe);
        peer.Expect(Objects.Closing.Probe);
        Span<byte> extra = stackalloc byte[1];
        Check(Native.Read(peer.Fd, extra) == 0 && server.Stats.Faults == 0);
        CheckObject(Objects.Response,
            "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: 1048576\r\n\r\n"u8);
        CheckObject(Objects.Closing.Response,
            "HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/octet-stream\r\nContent-Length: 1048576\r\n\r\n"u8);
        // A response spans several scheduling turns. The second header must
        // immediately follow the first body without any alignment padding.
        using var objects = new Peer(server.Port);
        objects.Send("GET /object HTTP/1.1\r\nHost: a\r\n\r\nGET /object HTTP/1.1\r\nHost: a\r\nConnection: close\r\n\r\n"u8);
        objects.Expect(Objects.Response.Span);
        objects.Expect(Objects.Closing.Response.Span);
        Check(Native.Read(objects.Fd, extra) == 0 && server.Stats.Faults == 0);
        Console.WriteLine("HTTP fragmentation, framing, pipeline, close, header limit and aligned responses passed");
    }
}
