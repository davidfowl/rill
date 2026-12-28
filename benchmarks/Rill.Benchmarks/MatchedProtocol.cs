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
}

internal readonly struct MatchedProtocol : IProtocol<MatchedState>
{
    const uint Invalid = 1, FileReply = 2, Reset = 4, Close = 8;
    static uint work;
#if RILL_HTTP_LAYOUT
    static int fileStart;

    // Read the header and body straight into their final storage. Keep the
    // offset fixed even if a GC occurs between partial sends. "line" needs
    // only 63 bytes of padding. Numeric controls vary the page offset.
    static unsafe byte[] ReadFixture(string path, int size)
    {
        string? placement = Environment.GetEnvironmentVariable("RILL_HTTP_SOURCE");
        if (placement is null or "array")
        {
            var original = File.ReadAllBytes(path);
            if (original.Length != size) throw new InvalidDataException("Incorrect HTTP fixture length");
            return original;
        }
        if (Environment.GetEnvironmentVariable("RILL_HTTP_OFFSET") != null)
            throw new ArgumentException("Select one HTTP layout control");
        int mask = placement == "line" ? 63 : 4095;
        int target = placement == "line" ? 0 : int.Parse(placement);
        if ((uint)target > mask) throw new ArgumentOutOfRangeException(nameof(placement));
        byte[] payload = GC.AllocateUninitializedArray<byte>(size + mask, pinned: true);
        fixed (byte* p = payload)
            fileStart = (target - (int)((nuint)p & (uint)mask)) & mask;
        using var file = File.OpenRead(path);
        if (file.Length != size) throw new InvalidDataException("Incorrect HTTP fixture length");
        file.ReadExactly(payload.AsSpan(fileStart, size));
        return payload;
    }

    // Diagnostic only. Compare the original array with a pinned fixture at
    // controlled page offsets. Record the offset, never the address.
    static unsafe void Layout(int size)
    {
        if (Environment.GetEnvironmentVariable("RILL_HTTP_OFFSET") is { } text)
        {
            int target = int.Parse(text);
            if ((uint)target >= 4096) throw new ArgumentOutOfRangeException(nameof(target));
            byte[] pinned = GC.AllocateUninitializedArray<byte>(size + 4095, pinned: true);
            fixed (byte* p = pinned)
                fileStart = (target - (int)((nuint)p & 4095)) & 4095;
            fixture.AsSpan().CopyTo(pinned.AsSpan(fileStart));
            fixture = pinned;
        }
        fixed (byte* p = fixture)
            Console.Error.WriteLine($"OFFSET,{(nuint)(p + fileStart) & 4095}");
    }
#endif
    static byte[] fixture = [];
    static readonly TimeSpan Idle = TimeSpan.FromMilliseconds(int.Parse(Environment.GetEnvironmentVariable("RILL_IDLE_MS") ?? "0"));

    [DllImport("rill_wire", EntryPoint = "wire_step", ExactSpelling = true)]
    static extern unsafe void Step(ref WireState state, uint work, byte* input, uint length, byte* output, byte* data);

    internal static Server<MatchedProtocol, MatchedState> Start(string name, Options options)
    {
        (uint kind, int size) = name switch
        {
            "http" => (0u, 1048660),
            "redis" => (1u, 71000),
            "ws" => (2u, 0),
            _ => throw new ArgumentException(nameof(name))
        };
        work = kind;
        if (Marshal.SizeOf<WireState>() != 32) throw new InvalidDataException("Incorrect ABI");
#if RILL_HTTP_LAYOUT
        fileStart = 0;
        if (kind == 0)
        {
            fixture = ReadFixture("artifacts/peers/http.bin", size);
            Layout(size);
        }
        else
#endif
        {
            fixture = size == 0 ? [] : File.ReadAllBytes($"artifacts/peers/{name}.bin");
            if (fixture.Length != size) throw new InvalidDataException("Incorrect fixture");
        }
        return new(options with { MaxInputBytes = 512, Quantum = 2 * 1024 * 1024 });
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
        state = new() { Output = new byte[work == 1 ? 1136 : 160] };

#endif
    public static unsafe void OnRead(ref ConnectionContext c, ref MatchedState state, ReadOnlySpan<byte> input)
    {
#if RILL_REUSE_OUTPUT
        if (state.Output == null)
        {
            state.Output = spare ?? new byte[work == 1 ? 1136 : 160];
            spare = null;
        }
#endif
        ref var s = ref state.Wire;
#if RILL_HTTP_LAYOUT
        fixed (byte* src = input, dst = state.Output, data = fixture.AsSpan(fileStart))
#else
        fixed (byte* src = input, dst = state.Output, data = fixture)
#endif
            Step(ref s, work, src, (uint)input.Length, dst, data);
        if ((s.Flags & Invalid) != 0) { c.Abort(); return; }
        if (s.Consumed == 0) return;
        c.Consume((int)s.Consumed);
        if ((s.Flags & Reset) != 0 && Idle > TimeSpan.Zero) c.ScheduleAfter(Idle, 1);
        bool file = (s.Flags & FileReply) != 0;
        int offset = 0;
#if RILL_HTTP_LAYOUT
        if (file) offset = fileStart;
#endif
        c.Write(file ? fixture : state.Output!, offset, (int)s.Bytes);
        if ((s.Flags & Close) != 0) c.Close();
    }

    public static void OnTimer(ref ConnectionContext c, ref MatchedState state, int timerId) => c.Abort();
}
