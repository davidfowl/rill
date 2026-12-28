using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using Rill;
using static System.Buffers.Binary.BinaryPrimitives;

// Exercise the sample on actual connection slots without sockets or a poller.
// Timed work includes the state check, timer refresh and write completion.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (!GCSettings.IsServerGC || !ProtocolDriver.Timed || Environment.GetEnvironmentVariable("RILL_IDLE_MS") != "3000")
    throw new InvalidOperationException("Expected Server GC and three-second deadlines");
if (args is ["echo"])
{
    EchoProbe.Run();
    return;
}
const int sessions = 4096, warm = 64, passes = 512;
var slots = new Server<WebSocketProtocol, RealtimeState>.Slot[sessions];
var timers = new Timers(TimerIndex.HierarchicalWheel, Stopwatch.GetTimestamp(), ownerOnly: true);
var request = "GET /state HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 13\r\n\r\n"u8;
for (int i = 0; i < slots.Length; i++)
{
    ref var s = ref slots[i];
    s.Transport = new Connection(-1, 0) { Generation = 1 };
    var control = new ConnectionContext(ref s.Transport, i + 1, timers, 160);
    WebSocketProtocol.OnOpen(ref control, ref s.ProtocolState);
    Deliver(i, request, 0);
}
Run(0, warm);
long before = GC.GetAllocatedBytesForCurrentThread();
long start = Stopwatch.GetTimestamp();
Run(warm, passes);
long elapsed = Stopwatch.GetTimestamp() - start;
long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
for (int i = 0; i < slots.Length; i++)
{
    ref var s = ref slots[i];
    var control = new ConnectionContext(ref s.Transport, i + 1, timers, 160);
    if (!control.CancelTimer(1) || control.CancelTimer(1)) throw new IOException("Bad timer");
    WebSocketProtocol.OnClose(ref control, ref s.ProtocolState);
}
if (allocated != 0 || timers.Next != long.MaxValue) throw new IOException("Allocation or outstanding timer");
Console.WriteLine(string.Join(",", sessions, passes, Stopwatch.Frequency, elapsed,
    elapsed * 1e9 / Stopwatch.Frequency / (sessions * passes), allocated));

void Run(int first, int rounds)
{
    Span<byte> frame = stackalloc byte[22];
    frame[0] = 0x82;
    frame[1] = 0x90;
    for (int pass = first + 1; pass <= first + rounds; pass++)
    {
        // Deterministic in-memory inputs. TCP trials use fresh random masks.
        uint key = (uint)pass * 0x010203u;
        long mask = key * 0x100000001L;
        WriteUInt32BigEndian(frame[2..], key);
        WriteInt64BigEndian(frame[6..], pass ^ mask);
        WriteInt64BigEndian(frame[14..], -3L ^ mask);
        for (int i = 0; i < slots.Length; i++) Deliver(i, frame, pass);
    }
}

void Deliver(int i, ReadOnlySpan<byte> input, int sequence)
{
    ref var s = ref slots[i];
    ref var c = ref s.Transport;
    c.Start = 0;
    c.End = input.Length;
    var read = new ConnectionContext(ref c, i + 1, timers, 160, true);
    WebSocketProtocol.OnRead(ref read, ref s.ProtocolState, input);
    if (c.Closing || c.Start != input.Length || c.Pending.IsEmpty) throw new IOException("Incomplete request");
    var output = c.Pending.Span;
    if (sequence == 0)
    {
        if (!output.StartsWith("HTTP/1.1 101 "u8)) throw new IOException("Upgrade failed");
    }
    else if (output.Length != 18 || output[0] != 0x82 || output[1] != 16 ||
        ReadInt64BigEndian(output[2..]) != sequence || ReadInt64BigEndian(output[10..]) != -3L * sequence)
        throw new IOException("State divergence");
    c.Pending.Advance(output.Length);
    var control = new ConnectionContext(ref c, i + 1, timers, 160);
    WebSocketProtocol.OnWritable(ref control, ref s.ProtocolState);
}
