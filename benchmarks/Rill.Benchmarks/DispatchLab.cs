using Lab;
using Rill;
using System.Runtime.CompilerServices;
using static System.Diagnostics.Stopwatch;

// Keep native I/O, control sampling and socket readiness out of this experiment.
// Both minimal cases have one reference in each slot and the same callback body.
static class DispatchLab
{
    const int Batch = 64;
    static readonly byte[] Echo = "12345678"u8.ToArray();

    static void Respond(ref ConnectionContext c, ReadOnlySpan<byte> input)
    {
        c.Consume(input.Length);
        c.Write(Echo);
    }

    sealed class EchoObject : IProtocol
    {
        public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => Respond(ref c, input);
    }

    readonly struct EchoInline : IProtocol<ObjectAdapter>
    {
        public static void OnRead(ref ConnectionContext c, ref ObjectAdapter state, ReadOnlySpan<byte> input) =>
            Respond(ref c, input);
    }

    static Action<int, bool> Make<TProtocol, TState>(string operation, string variant,
        byte[] request, ReadOnlyMemory<byte> expected, Func<TState> create, int repetitions)
        where TProtocol : struct, IProtocol<TState>
        where TState : struct
    {
        var timers = new Timers();
        var slots = new Server<TProtocol, TState>.Slot[Batch];
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Batch; i++)
        {
            ref var entry = ref slots[i];
            entry.Transport.Generation = 1;
            entry.ProtocolState = create();
            var c = new ConnectionContext(ref entry.Transport, i + 1, timers, 4096);
            TProtocol.OnOpen(ref c, ref entry.ProtocolState);
        }
        long setup = GC.GetAllocatedBytesForCurrentThread() - before;
        return (round, measured) =>
        {
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            long t0 = GetTimestamp();
            long bytes = Pump<TProtocol, TState>(slots, timers, request, repetitions);
            long ticks = GetTimestamp() - t0;
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            if (bytes != (long)(request.Length + expected.Length) * repetitions)
                throw new Exception("Invalid consumption or response size");
            foreach (ref var slot in slots.AsSpan())
                if (!slot.Transport.Pending.Span.SequenceEqual(expected.Span) || slot.Transport.Start != request.Length)
                    throw new Exception("Output mismatch");
            if (measured)
                Console.WriteLine(string.Join(",", round, operation, variant, repetitions,
                    (ticks * 1e9 / Frequency / repetitions).ToString("F3"), allocated,
                    Server<TProtocol, TState>.SlotBytes, setup));
        };
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static long Pump<TProtocol, TState>(Server<TProtocol, TState>.Slot[] slots, Timers timers,
        byte[] request, int repetitions)
        where TProtocol : struct, IProtocol<TState>
        where TState : struct
    {
        long checksum = 0;
        for (int i = 0; i < repetitions; i++)
        {
            int index = i & (Batch - 1);
            ref var entry = ref slots[index];
            ref var c = ref entry.Transport;
            c.Start = 0;
            c.End = request.Length;
            c.Pending = default;
            var read = new ConnectionContext(ref c, index + 1, timers, 4096, true);
            TProtocol.OnRead(ref read, ref entry.ProtocolState, request);
            checksum += c.Start + c.Pending.Length;
            if (i >= repetitions - Batch) continue; // Retain the final outputs for validation.
            c.Pending = default;
            if (typeof(TProtocol) != typeof(SessionAdapter))
            {
                var writable = new ConnectionContext(ref c, index + 1, timers, 4096);
                TProtocol.OnWritable(ref writable, ref entry.ProtocolState);
            }
        }
        return checksum;
    }

    public static void Run()
    {
        if (ProtocolDriver.Timed) throw new InvalidOperationException("Run dispatch without RILL_API=timed.");
        var (request, reply) = Load.Request("redis", 5);
        const int tiny = 2_000_000, cache = 150_000;
        Action<int, bool>[] cases = [
            Make<ObjectAdapter, ObjectAdapter>("echo", "protocol", Echo, Echo, () => new(new EchoObject()), tiny),
            Make<EchoInline, ObjectAdapter>("echo", "inline", Echo, Echo, () => new(new EchoObject()), tiny),
            Make<SessionAdapter, SessionAdapter>("redis", "session", request, reply, () => new(new CacheSession()), cache),
            Make<ObjectAdapter, ObjectAdapter>("redis", "protocol", request, reply, () => new(new CacheSession()), cache),
            Make<CacheProtocol, CacheState>("redis", "inline", request, reply, () => default, cache),
            Make<DirectCacheProtocol, CacheState>("redis", "direct", request, reply, () => default, cache)
        ];
        Console.WriteLine("round,work,variant,exchanges,ns_exchange,alloc_bytes,slot_bytes,setup_bytes");
        for (int round = -3; round <= 12; round++)
        {
            for (int j = 0; j < cases.Length; j++) cases[(round + cases.Length + j) % cases.Length](round, round > 0);
        }
    }
}
