using System.Buffers;
using Lab;
using Rill;

static class SharedPayloadTests
{
    const int Count = 1024 * 1024;
    static void Require(bool condition)
    {
        if (!condition) throw new Exception("Shared payload invariant failed");
    }

    sealed class ManagedBytes(byte[] bytes) : MemoryManager<byte>
    {
        public override Span<byte> GetSpan() => bytes;
        public override MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException();
        public override void Unpin() { }
        protected override void Dispose(bool disposing) { }
    }

    readonly record struct Seed(SharedPayload Payload, ReadOnlyMemory<byte> Custom, byte[] Array);

    readonly struct RangeProtocol : IProtocol<Seed>
    {
        public static void OnRead(ref ConnectionContext c, ref Seed state, ReadOnlySpan<byte> input)
        {
            int offset = input[0];
            c.Consume(1);
            if (offset == 255) c.Write(state.Custom);
            else if (offset == 254) c.Write(state.Array, offset, Count);
            else c.WriteShared(state.Payload, offset, Count);
            Require(c.PendingBytes == (offset == 255 ? state.Custom.Length : Count) && !c.CanWrite);
        }
    }

    static void Bounds(SharedPayload payload)
    {
        var slot = new Connection(0, 0);
        var c = new ConnectionContext(ref slot, 1, new Timers(), Count);
        var array = new byte[payload.Length];
        try { c.Consume(0); throw new Exception("Consumed outside OnRead"); }
        catch (InvalidOperationException) { }
        slot.End = 32;
        var reader = new ConnectionContext(ref slot, 1, new Timers(), Count, true);
        reader.Consume(12);
        foreach (var size in new[] { -1, 21, int.MaxValue })
        {
            try { reader.Consume(size); throw new Exception("Invalid consume accepted"); }
            catch (ArgumentOutOfRangeException e) when (e.ParamName == "count") { }
            Require(slot.Start == 12);
        }
        reader.Consume(20);
        Require(slot.Start == slot.End);
        slot.Start = slot.End = 0;
        try { c.Write(null!, 0, 1); throw new Exception("Null array accepted"); }
        catch (ArgumentNullException) { }
        foreach (var (offset, length) in new[] { (-1, 1), (0, 0), (0, -1), (0, Count + 1),
            (payload.Length, 1), (payload.Length - 1, 2), (int.MaxValue, int.MaxValue) })
        {
            try { c.WriteShared(payload, offset, length); throw new Exception("Invalid range accepted"); }
            catch (ArgumentOutOfRangeException) { }
            try { c.Write(array, offset, length); throw new Exception("Invalid array range accepted"); }
            catch (ArgumentOutOfRangeException) { }
        }
        c.Write(array, array.Length - 1, 1);
        Require(slot.Pending.Span.Overlaps(array.AsSpan(^1)) && c.PendingBytes == 1 && !c.CanWrite);
        try { c.Write(array, 0, 1); throw new Exception("Replaced pending array"); }
        catch (InvalidOperationException) { }
        slot.Pending.Advance(1);
        Require(c.CanWrite);
        c.WriteShared(payload, 0, 1);
        try { c.WriteShared(payload, 0, 1); throw new Exception("Replaced pending range"); }
        catch (InvalidOperationException) { }
        Require(!c.TryWrite(new byte[1]));
        c.Abort();
        Require(c.PendingBytes == 0);
        try { c.Write(array, 0, 1); throw new Exception("Wrote after abort"); }
        catch (InvalidOperationException) { }
        var disposed = new SharedPayload("abc"u8);
        disposed.Dispose();
        disposed.Dispose();
        var fresh = new Connection(0, 0);
        var other = new ConnectionContext(ref fresh, 2, new Timers(), Count);
        try { other.WriteShared(disposed, 0, 1); throw new Exception("Disposed payload accepted"); }
        catch (ObjectDisposedException) { }
        Require(other.CanWrite);
        Require(System.Runtime.CompilerServices.Unsafe.SizeOf<PendingWrite>() ==
            System.Runtime.CompilerServices.Unsafe.SizeOf<ReadOnlyMemory<byte>>());
    }

    public static void Run()
    {
        var expected = new byte[Count + 256];
        new Random(2937).NextBytes(expected);
        using var custom = new ManagedBytes(expected);
        foreach (bool kernel in OperatingSystem.IsLinux() ? new[] { false, true } : new[] { false })
        {
            var data = (byte[])expected.Clone();
            using var payload = new SharedPayload(data, kernel);
            Array.Fill(data, (byte)0);
            if (kernel && Environment.GetEnvironmentVariable("RILL_REQUIRE_SENDFILE") == "1")
                Require(payload.UsesSendFile);
            Bounds(payload);
            foreach (var policy in new[] { Scheduling.Balanced, Scheduling.Steal })
            {
                // Small quanta force partial ranges even before the socket fills.
                var seed = new Seed(payload, custom.Memory.Slice(113, 13019), expected);
                using var server = new Server<RangeProtocol, Seed>(
                    new Options { Workers = 2, Policy = policy, Quantum = 4096 }, () => seed);
                using var slow = new Peer(server.Port);
                using var other = new Peer(server.Port);
                using var sameHome = new Peer(server.Port);
                slow.Send([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]);
                Require(SpinWait.SpinUntil(() => server.Stats.WouldBlock > 0, 5000));
                other.Send([71, 255, 254]);
                sameHome.Send([173]);
                sameHome.Expect(expected.AsSpan(173, Count));
                other.Expect(expected.AsSpan(71, Count));
                other.Expect(seed.Custom.Span);
                other.Expect(expected.AsSpan(254, Count));
                for (int i = 1; i <= 12; i++) slow.Expect(expected.AsSpan(i, Count));
                Require(SpinWait.SpinUntil(() => server.Stats.WrittenBytes == Count * 15L + seed.Custom.Length, 5000));

                // Disconnect during backpressure and keep the other peers alive.
                long blocks = server.Stats.WouldBlock;
                using (var drop = new Peer(server.Port))
                {
                    drop.Send([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]);
                    Require(SpinWait.SpinUntil(() => server.Stats.WouldBlock > blocks, 5000));
                }
                Require(SpinWait.SpinUntil(() => server.Stats.Active == 3, 5000));
                slow.Send([19]);
                slow.Expect(expected.AsSpan(19, Count));
                Require(server.Failure == null && server.Stats.Faults == 0);
            }
            Console.WriteLine($"Shared payload ranges, custom memory, blocking and disconnect passed. sendfile={payload.UsesSendFile}");
        }
    }
}
