using System.Diagnostics;
using System.IO.Pipelines;
using System.Runtime.InteropServices;
using Rill;

// Benchmark adapter for Kestrel's transport pipes. The handler waits for
// each flush before the next call, so a connection can reuse its reply.
sealed class MatchedSession(IDuplexPipe transport) : ISession, IDisposable
{
    static byte[] fixture = [];
    static uint kind;
    static int timeout;
    internal static bool Enabled { get; private set; }
    readonly byte[] output = new byte[kind == 1 ? 1136 : 160];
    WireState state;
    Timer? timer;
    long deadline;
    bool stopped;

    internal static void Configure(string work, string path, int idleMs)
    {
        (uint code, int size) = work switch
        {
            "http" => (0u, 1048660),
            "redis" => (1u, 71000),
            "ws" => (2u, 0),
            _ => throw new ArgumentException(nameof(work))
        };
        kind = code;
        timeout = kind == 2 ? idleMs : 0;
        if (timeout < 0) throw new ArgumentOutOfRangeException(nameof(idleMs));
        fixture = size == 0 ? [] : File.ReadAllBytes(Path.Combine(path, work + ".bin"));
        if (fixture.Length != size || Marshal.SizeOf<WireState>() != 32)
            throw new InvalidDataException("Incorrect fixture or ABI");
        Enabled = true;
    }

    [DllImport("rill_wire", EntryPoint = "wire_step", ExactSpelling = true)]
    static extern void Step(ref WireState s, uint work, in byte input, uint length, ref byte output, in byte data);

    public Reply Receive(ReadOnlySpan<byte> input)
    {
        const uint Invalid = 1, FileReply = 2, Reset = 4, Close = 8;
        Step(ref state, kind, in MemoryMarshal.GetReference(input), (uint)input.Length,
            ref output[0], in MemoryMarshal.GetReference(fixture.AsSpan()));
        if ((state.Flags & Invalid) != 0) return Reply.Abort;
        if (state.Consumed == 0) return Reply.More;
        if ((state.Flags & Reset) != 0 && timeout != 0)
        {
            lock (this)
            {
                if (stopped) return Reply.Abort;
                deadline = Stopwatch.GetTimestamp() + (long)timeout * Stopwatch.Frequency / 1000;
                timer ??= new Timer(Expire, null, timeout, Timeout.Infinite);
            }
        }
        var bytes = (state.Flags & FileReply) != 0 ? fixture : output;
        return new Reply((int)state.Consumed, bytes.AsMemory(0, (int)state.Bytes), (state.Flags & Close) != 0);
    }

    // Defer extensions to the next wake. A timeout must also wake a blocked flush.
    void Expire(object? _)
    {
        lock (this)
        {
            if (stopped) return;
            long left = deadline - Stopwatch.GetTimestamp();
            if (left > 0)
            {
                timer!.Change((long)Math.Ceiling(left * 1000d / Stopwatch.Frequency), Timeout.Infinite);
                return;
            }
            stopped = true;
            transport.Input.CancelPendingRead();
            transport.Output.CancelPendingFlush();
        }
    }

    public void Dispose()
    {
        if (timer == null) return;
        lock (this)
        {
            stopped = true;
            timer.Dispose();
        }
    }
}
