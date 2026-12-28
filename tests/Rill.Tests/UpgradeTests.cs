using System.Runtime.InteropServices;
using System.Text;
using Rill.Samples;
using Lab;

static class UpgradeTests
{
    static byte[] Request(string key) => Encoding.ASCII.GetBytes(
        $"GET /state HTTP/1.1\r\nHost: localhost\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: {key}\r\n\r\n");

    static void Require(bool value)
    {
        if (!value) throw new IOException("WebSocket upgrade storage lifetime");
    }

    internal static void Run()
    {
        var a = new RealtimeState();
        var b = new RealtimeState();
        var c = new RealtimeState();
        var one = Request("dGhlIHNhbXBsZSBub25jZQ==");
        var two = Request(Convert.ToBase64String(new byte[16]));
        for (int n = 0; n < one.Length; n++) Require(a.Parse(one.AsSpan(0, n)) == Rill.Reply.More);
        var first = a.Parse(one).Output;
        var expected = first.ToArray();
        var other = b.Parse(two).Output;
        Require(first.Span.SequenceEqual(expected) && !other.Span.SequenceEqual(expected));
        Require(MemoryMarshal.TryGetArray(first, out var firstData));
        Require(MemoryMarshal.TryGetArray(other, out var otherData));
        Require(firstData.Array != otherData.Array);
        a.Written();
        var reused = c.Parse(two).Output;
        Require(MemoryMarshal.TryGetArray(reused, out var lastData) && lastData.Array == firstData.Array);
        Require(reused.Span.SequenceEqual(other.Span));
        var ping = a.Parse([0x89, 0x81, 4, 5, 6, 7, 15]);
        Require(ping.Output.Span.SequenceEqual(new byte[] { 0x8a, 1, 11 }));
        Require(reused.Span.SequenceEqual(other.Span));
        // The pending ping holds a different buffer. It can only be reused
        // after completion. Exercise the maximum supported control frame.
        Require(MemoryMarshal.TryGetArray(ping.Output, out var pingData) && pingData.Array != firstData.Array);
        a.Written();
        b.Written();
        c.Written();
        var large = new byte[131];
        large[0] = 0x89;
        large[1] = 0x80 | 125;
        var pong = a.Parse(large).Output;
        Require(pong.Length == 127 && pong.Span[0] == 0x8a && pong.Span[1] == 125);
        Require(MemoryMarshal.TryGetArray(pong, out var pongData) && pongData.Array == pingData.Array);
        var overlap = b.Parse([0x89, 0x81, 4, 5, 6, 7, 15]).Output;
        Require(overlap.Span.SequenceEqual(new byte[] { 0x8a, 1, 11 }) && pong.Span[1] == 125);
        a.Written();
        b.Written();
        var session = new Realtime();
        Require(session.Receive(one).Output.Span.SequenceEqual(expected));
        Require(session.Receive([0x88, 0x80, 0, 1, 2, 3]).Close);
        Console.WriteLine("WebSocket upgrade reuse and pending writes passed");
    }
}
