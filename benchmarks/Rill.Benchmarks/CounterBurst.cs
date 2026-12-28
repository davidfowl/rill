using System.Diagnostics;
using System.Security.Cryptography;
using Lab;
using static System.Buffers.Binary.BinaryPrimitives;
using static System.Diagnostics.Stopwatch;

// An explicit burst workload, separate from the one-credit pressure test.
// A socket gets its next burst only after every frame in this one verifies.
static class CounterBurst
{
    const int Width = 16, Sessions = 4096;

    internal static void Run(int depth, int run)
    {
        if (depth is < 1 or > 16 || Environment.GetEnvironmentVariable("RILL_WS_GC") != "1")
            throw new ArgumentException("Expected 1–16 updates and the GC probe");
        using var server = new RuntimePeer("aot", "ws", 2, 3000, Sessions);
        using var client = Process.GetCurrentProcess();
        var peers = new Peer[Sessions];
        var histogram = new Histogram();
        var started = new long[Width];
        var masks = new byte[Width * 4 * depth];
        var request = new byte[22 * depth];
        var response = new byte[18 * depth];
        int offset = 0;
        long first = 1;
        try
        {
            server.GcCheckpoint();
            server.GcCheckpoint();
            server.GcCheckpoint();
            for (int i = 0; i < peers.Length; i++)
            {
                peers[i] = new Peer(server.Port);
                peers[i].Upgrade();
            }
            new Random(42).Shuffle(peers.AsSpan());
            server.GcCheckpoint();
            Drive(GetTimestamp() + Frequency);
            histogram.Reset();
            server.GcCheckpoint();
            var before = server.Sample();
            var cpu = client.TotalProcessorTime;
            Console.Error.WriteLine($"MEASURE {server.Pid}");
            long start = GetTimestamp();
            Drive(start + 3 * Frequency);
            double seconds = GetElapsedTime(start).TotalSeconds;
            client.Refresh();
            double clientSeconds = (client.TotalProcessorTime - cpu).TotalSeconds;
            var after = server.Sample();
            server.GcCheckpoint();
            long updates = histogram.Count * depth;
            if (histogram.Count < Sessions) throw new IOException("Some peers did not participate");
            Console.WriteLine(string.Join(",", depth, run, seconds, updates, updates / seconds,
                (after.Cpu - before.Cpu) / 10d / updates, clientSeconds * 1e6 / updates,
                histogram.P(500), histogram.P(990), histogram.P(999), histogram.Max));
            foreach (var peer in peers) peer.Goodbye();
        }
        finally { foreach (var peer in peers) peer?.Dispose(); }

        void Drive(long until)
        {
            do
            {
                RandomNumberGenerator.Fill(masks);
                for (int i = 0; i < Width; i++)
                {
                    var peer = peers[offset + i];
                    started[i] = GetTimestamp();
                    for (int j = 0; j < depth; j++)
                        peer.EncodeUpdate(request.AsSpan(22 * j, 22), -3, masks.AsSpan((i * depth + j) * 4, 4));
                    peer.Send(request);
                }
                for (int i = 0; i < Width; i++)
                {
                    peers[offset + i].Read(response);
                    for (int j = 0; j < depth; j++)
                    {
                        var frame = response.AsSpan(18 * j, 18);
                        long expected = first + j;
                        if (ReadUInt16BigEndian(frame) != 0x8210 || ReadInt64BigEndian(frame[2..]) != expected ||
                            ReadInt64BigEndian(frame[10..]) != -3 * expected)
                            throw new IOException("Invalid stateful reply");
                    }
                    histogram.Add(GetTimestamp() - started[i]);
                }
                offset += Width;
                if (offset == Sessions) { offset = 0; first += depth; }
            } while (GetTimestamp() < until);
        }
    }
}
