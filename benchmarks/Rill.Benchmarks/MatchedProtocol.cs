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
    public byte[] Output;
}

internal readonly struct MatchedProtocol : IProtocol<MatchedState>
{
    const uint Invalid = 1, FileReply = 2, Reset = 4, Close = 8;
    static uint work;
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
        fixture = size == 0 ? [] : File.ReadAllBytes($"artifacts/peers/{name}.bin");
        if (fixture.Length != size || Marshal.SizeOf<WireState>() != 32)
            throw new InvalidDataException("Incorrect fixture or ABI");
        return new(options with { MaxInputBytes = 512, Quantum = 2 * 1024 * 1024 });
    }

    public static void OnOpen(ref ConnectionContext c, ref MatchedState state) =>
        state = new() { Output = new byte[work == 1 ? 1136 : 160] };

    public static unsafe void OnRead(ref ConnectionContext c, ref MatchedState state, ReadOnlySpan<byte> input)
    {
        ref var s = ref state.Wire;
        fixed (byte* src = input, dst = state.Output, data = fixture)
            Step(ref s, work, src, (uint)input.Length, dst, data);
        if ((s.Flags & Invalid) != 0) { c.Abort(); return; }
        if (s.Consumed == 0) return;
        c.Consume((int)s.Consumed);
        if ((s.Flags & Reset) != 0 && Idle > TimeSpan.Zero) c.ScheduleAfter(Idle, 1);
        c.Write(((s.Flags & FileReply) != 0 ? fixture : state.Output).AsMemory(0, (int)s.Bytes));
        if ((s.Flags & Close) != 0) c.Close();
    }

    public static void OnTimer(ref ConnectionContext c, ref MatchedState state, int timerId) => c.Abort();
}
