using System.Diagnostics;
using Rill;

// Pin the whole diagnostic process to one CPU. No concurrent generator,
// parser or scheduler. TCP exchanges include both endpoints' work.
if (args.Length != 2 || !OperatingSystem.IsLinux() || !System.Runtime.GCSettings.IsServerGC)
    throw new InvalidOperationException("Expected a Linux Server GC probe with build name and run number");
var listener = Native.Listen(0, false, out int port);
try
{
    nint client = Native.Connect(port);
    try
    {
        nint accepted = Native.Accept(listener);
        if (accepted == -1) throw new IOException("No connection");
        try { Measure(accepted, client, args[0], int.Parse(args[1])); }
        finally { Native.Close(accepted); }
    }
    finally { Native.Close(client); }
}
finally { Native.Close(listener); }

static void Measure(nint server, nint client, string build, int run)
{
    var request = new byte[22];
    var response = new byte[18];
    var scratch = new byte[22];
    Random.Shared.NextBytes(request);
    Random.Shared.NextBytes(response);
    if (Native.Read(-1, scratch) != -1 || Native.Error != 9 ||
        Native.Write(-1, request) != -1 || Native.Error != 9)
        throw new IOException("Expected EBADF on both calls");

    void Empty()
    {
        if (Native.Read(server, scratch) != -1 || !Native.Again(Native.Error))
            throw new IOException("Expected EAGAIN");
    }
    void Peek()
    {
        if (Native.Read(server, scratch, 2) != request.Length || !scratch.AsSpan().SequenceEqual(request))
            throw new IOException("MSG_PEEK failed");
    }
    void Send()
    {
        // An empty write exercises send(MSG_NOSIGNAL) without a packet.
        if (Native.Write(server, ReadOnlySpan<byte>.Empty) != 0)
            throw new IOException("Zero byte send failed");
    }
    void Exchange()
    {
        if (Native.Write(client, request) != request.Length) throw new IOException("Short request write");
        ReadExact(server, scratch, request);
        if (Native.Write(server, response) != response.Length) throw new IOException("Short reply write");
        ReadExact(client, scratch, response);
    }
    void Time(string mode, int n, Action step)
    {
        for (int i = 0; i < 1024; i++) step();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < n; i++) step();
        long ticks = Stopwatch.GetTimestamp() - start;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Console.WriteLine(string.Join(",", build, run, mode, n, Stopwatch.Frequency, ticks, bytes));
        if (bytes != 0) throw new IOException("Unexpected allocation");
    }

    Time("empty", 131072, Empty);
    Time("send0", 131072, Send);
    if (Native.Write(client, request) != request.Length) throw new IOException("Cannot prime peek");
    Time("peek", 131072, Peek);
    ReadExact(server, scratch, request);
    Empty();
    Time("tcp", 16384, Exchange);
    // A successful read can be shorter than the supplied span.
    if (Native.Write(client, request.AsSpan(0, 1)) != 1 || Native.Read(server, scratch) != 1 || scratch[0] != request[0])
        throw new IOException("Missing short read");
    if (Native.shutdown(client, 1) != 0 || Native.Read(server, scratch) != 0)
        throw new IOException("Missing EOF");

    // Force backpressure without draining the client. Validate error capture
    // and partial progress independently of the timed successful calls.
    Native.Option(server, 1, 7, 4096); // SO_SNDBUF
    var data = new byte[1024 * 1024];
    bool partial = false;
    for (int i = 0; i < 256; i++)
    {
        int sent = Native.Write(server, data);
        if (sent == -1 && Native.Again(Native.Error) && partial) return;
        if (sent <= 0 || sent > data.Length) break;
        partial |= sent < data.Length;
    }
    throw new IOException("Expected a short send and EAGAIN");
}

static void ReadExact(nint fd, byte[] scratch, byte[] expected)
{
    var remaining = scratch.AsSpan(0, expected.Length);
    while (!remaining.IsEmpty)
    {
        int n = Native.Read(fd, remaining);
        if (n <= 0) throw new IOException("Missing loopback data");
        remaining = remaining[n..];
    }
    if (!scratch.AsSpan(0, expected.Length).SequenceEqual(expected))
        throw new IOException("TCP data mismatch");
}
