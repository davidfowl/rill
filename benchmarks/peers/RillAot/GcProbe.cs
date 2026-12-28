// Explicit diagnostic runs only. Nothing in a protocol callback or poll loop.
// Keep the snapshots off the heap and defer formatting until the client leaves.
static class GcProbe
{
    readonly record struct Sample(long Bytes, int Gen0, int Gen1, int Gen2, long PauseTicks, long Heap)
    {
        internal static Sample Read() => new(GC.GetTotalAllocatedBytes(precise: true),
            GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2),
            GC.GetTotalPauseDuration().Ticks, GC.GetTotalMemory(forceFullCollection: false));
    }

    internal static void Listen(Action<int>? checkpoint = null)
    {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        Span<byte> signal = stackalloc byte[1];
        Span<Sample> samples = stackalloc Sample[6];
        _ = Sample.Read();
        int count = 0;
        long control = 0;
        while (input.Read(signal) != 0)
        {
            if (signal[0] != 1 || count == samples.Length) throw new IOException("Unexpected probe");
            checkpoint?.Invoke(count);
            samples[count++] = Sample.Read();
            if (count == samples.Length)
            {
                // Positive control while all clients are still parked.
                var buffer = new byte[4096];
                control = Sample.Read().Bytes - samples[^1].Bytes;
                GC.KeepAlive(buffer);
            }
            output.Write("ok\n"u8);
            output.Flush();
        }
        if (count != samples.Length) throw new IOException("Missing probe");
        if (control < 4096) throw new IOException("Allocation control failed");
        foreach (var s in samples)
            Console.Error.WriteLine($"GCPOINT,{s.Bytes},{s.Gen0},{s.Gen1},{s.Gen2},{s.PauseTicks},{s.Heap}");
        Console.Error.WriteLine($"GCCHECK,{control}");
    }
}
