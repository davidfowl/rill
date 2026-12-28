using System.Runtime.InteropServices;
using Rill;

// Benchmark-only adapter to the same shared library as the Rust and C++ peers.
// Each server process hosts one workload. No pointers escape a call to Step.
[StructLayout(LayoutKind.Sequential)]
internal struct WireState
{
    public ulong Sequence;
    public long Total;
    public uint Upgraded, Consumed, Bytes, Flags;
}

internal struct MatchedState
{
    public WireState Wire;
    public byte[]? Output;
#if RILL_DELAY_REPLY
    public long HeldAt;
#endif
}

internal readonly struct MatchedProtocol : IProtocol<MatchedState>
{
    // Contract with peers/matched/wire.h. All languages pass the same
    // capacities. wire_step writes into these buffers without a size argument.
    const uint Invalid = 1, FileReply = 2, Reset = 4, Close = 8;
    const int InputBytes = 512, SmallOutputBytes = 160;
    const int RedisRecordBytes = 71, RedisOutputBytes = 16 * RedisRecordBytes;
    const int WireStateBytes = 32;
    static uint work;
    static int fileStart;
#if RILL_DELAY_REPLY
    // Fixture only. The marker is outside both the setup id range and
    // the normal update range. The wire format and state checks stay intact.
    internal const int DelayMarker = 1 << 20;
    internal const int DelayEvery = 2048;
    static readonly TimeSpan Hold = TimeSpan.FromMilliseconds(2);
    const int ReleaseTimer = 2;
    static int held, released;
    internal static void ReportDelays() =>
        Console.Error.WriteLine($"HOLDS,{DelayEvery},{(long)Hold.TotalMicroseconds},{held},{released}");
#endif

    // Read straight into the same aligned storage as the HTTP sample.
    static byte[] ReadFixture(string path, int size)
    {
#if RILL_HTTP_LAYOUT
        string? placement = Environment.GetEnvironmentVariable("RILL_HTTP_SOURCE");
        if (placement is null or "array")
        {
            var original = File.ReadAllBytes(path);
            if (original.Length != size) throw new InvalidDataException("Incorrect HTTP fixture length");
            return original;
        }
        if (Environment.GetEnvironmentVariable("RILL_HTTP_OFFSET") != null)
            throw new ArgumentException("Select one HTTP layout control");
        byte[] payload = placement == "line"
            ? HttpResponseBuffer.Allocate(size, out fileStart)
            : AtPageOffset(size, int.Parse(placement));
#else
        byte[] payload = HttpResponseBuffer.Allocate(size, out fileStart);
#endif
        using var file = File.OpenRead(path);
        if (file.Length != size) throw new InvalidDataException("Incorrect HTTP fixture length");
        file.ReadExactly(payload.AsSpan(fileStart, size));
        return payload;
    }

#if RILL_HTTP_LAYOUT
    // Linux diagnostic on hosts with 4 KiB pages. Vary the page offset
    // without changing the wire bytes or the send path.
    const int PageMask = 4096 - 1;
    static byte[] AtPageOffset(int size, int target)
    {
        if ((uint)target > PageMask) throw new ArgumentOutOfRangeException(nameof(target));
        byte[] pinned = GC.AllocateUninitializedArray<byte>(size + PageMask, pinned: true);
        fileStart = (target - HttpResponseBuffer.Offset(pinned, PageMask)) & PageMask;
        return pinned;
    }

    // Preserve the two-allocation layout of the earlier offset experiment.
    static void Layout(int size)
    {
        if (Environment.GetEnvironmentVariable("RILL_HTTP_OFFSET") is { } text)
        {
            byte[] pinned = AtPageOffset(size, int.Parse(text));
            fixture.AsSpan().CopyTo(pinned.AsSpan(fileStart));
            fixture = pinned;
        }
        Console.Error.WriteLine($"OFFSET,{(HttpResponseBuffer.Offset(fixture, PageMask) + fileStart) & PageMask}");
    }
#endif
    static byte[] fixture = [];
    static readonly TimeSpan Idle = TimeSpan.FromMilliseconds(int.Parse(Environment.GetEnvironmentVariable("RILL_IDLE_MS") ?? "0"));

    [DllImport("rill_wire", EntryPoint = "wire_step", ExactSpelling = true)]
    static extern void Step(ref WireState state, uint work, in byte input, uint length, ref byte output, in byte data);

    internal static Server<MatchedProtocol, MatchedState> Start(string name, Options options)
    {
        // These lengths are part of the wire.c benchmark contract. HTTP
        // includes the 84-byte header. Redis stores all 1,000 encoded keys.
        (uint kind, int size) = name switch
        {
            "http" => (0u, (1 << 20) + 84),
            "redis" => (1u, 1_000 * RedisRecordBytes),
            "ws" => (2u, 0),
            _ => throw new ArgumentException(nameof(name))
        };
        work = kind;
        if (Marshal.SizeOf<WireState>() != WireStateBytes) throw new InvalidDataException("Incorrect ABI");
        fileStart = 0;
        if (kind == 0)
        {
            fixture = ReadFixture("artifacts/peers/http.bin", size);
#if RILL_HTTP_LAYOUT
            Layout(size);
#endif
        }
        else
        {
            fixture = size == 0 ? [] : File.ReadAllBytes($"artifacts/peers/{name}.bin");
            if (fixture.Length != size) throw new InvalidDataException("Incorrect fixture");
        }
        // The base quantum fits a complete 1 MiB response plus headers.
        return new(options with { MaxInputBytes = InputBytes, Quantum = 2 * 1024 * 1024 });
    }

#if RILL_REUSE_OUTPUT
    // Separate AOT experiment. The shared parser still receives its full
    // workspace. A pending write keeps the buffer in the owning slot.
    [ThreadStatic] static byte[]? spare;

    public static void OnWritable(ref ConnectionContext c, ref MatchedState state)
    {
        // If another completion already replenished the worker, keep
        // this array on the connection for its next turn instead.
        if (spare != null) return;
        spare = state.Output;
        state.Output = null;
    }
#else
    public static void OnOpen(ref ConnectionContext c, ref MatchedState state) =>
        state = new() { Output = new byte[work == 1 ? RedisOutputBytes : SmallOutputBytes] };

#endif
    public static void OnRead(ref ConnectionContext c, ref MatchedState state, ReadOnlySpan<byte> input)
    {
#if RILL_REUSE_OUTPUT
        if (state.Output == null)
        {
            state.Output = spare ?? new byte[work == 1 ? RedisOutputBytes : SmallOutputBytes];
            spare = null;
        }
#endif
        ref var s = ref state.Wire;
#if RILL_DELAY_REPLY
        long before = s.Total;
#endif
        Step(ref s, work, in MemoryMarshal.GetReference(input), (uint)input.Length,
            ref state.Output![0], in MemoryMarshal.GetReference(fixture.AsSpan(fileStart)));
        if ((s.Flags & Invalid) != 0) { c.Abort(); return; }
        if (s.Consumed == 0) return;
        c.Consume((int)s.Consumed);
        if ((s.Flags & Reset) != 0 && Idle > TimeSpan.Zero) c.ScheduleAfter(Idle, 1);
#if RILL_DELAY_REPLY
        if (work == 2 && s.Bytes == 18 && s.Total - before == DelayMarker)
        {
            // Hold only this reply. Other connections on the worker can run.
            // Pausing reads keeps the output buffer exclusive until release.
            c.PauseReads();
            state.HeldAt = System.Diagnostics.Stopwatch.GetTimestamp();
            c.ScheduleAfter(Hold, ReleaseTimer);
            Interlocked.Increment(ref held);
            return;
        }
#endif
        bool file = (s.Flags & FileReply) != 0;
        c.Write(file ? fixture : state.Output!, file ? fileStart : 0, (int)s.Bytes);
        if ((s.Flags & Close) != 0) c.Close();
    }

    public static void OnTimer(ref ConnectionContext c, ref MatchedState state, int timerId)
    {
#if RILL_DELAY_REPLY
        if (timerId == ReleaseTimer)
        {
            if (!c.ReadsPaused || System.Diagnostics.Stopwatch.GetElapsedTime(state.HeldAt) < Hold)
                throw new IOException("Early or duplicate reply release");
            c.ResumeReads();
            c.Write(state.Output!, 0, (int)state.Wire.Bytes);
            Interlocked.Increment(ref released);
            return;
        }
#endif
        c.Abort();
    }
}
