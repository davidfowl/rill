using System.Runtime;

// Read only at the barriers. A process-wide JIT delta includes compilation
// on background threads. A sender can measure its own managed allocations
// and synchronous compilation without including those background threads.
internal readonly record struct DriverRuntime(long Methods, long JitTicks, long AllocatedBytes,
    long PauseTicks, int Gen0, int Gen1, int Gen2)
{
    internal static DriverRuntime Sender() => new(JitInfo.GetCompiledMethodCount(true),
        JitInfo.GetCompilationTime(true).Ticks, GC.GetAllocatedBytesForCurrentThread(), 0, 0, 0, 0);

    internal static DriverRuntime Process() => new(JitInfo.GetCompiledMethodCount(),
        JitInfo.GetCompilationTime().Ticks, 0, GC.GetTotalPauseDuration().Ticks,
        GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));

    internal void Report(in DriverRuntime start, int? sender = null)
    {
        long methods = Methods - start.Methods, jit = JitTicks - start.JitTicks;
        if (sender.HasValue)
            Console.Error.WriteLine($"SENDER_RUNTIME,{sender},{methods},{jit},{AllocatedBytes - start.AllocatedBytes}");
        else
            Console.Error.WriteLine($"CLIENT_RUNTIME,{methods},{jit},{PauseTicks - start.PauseTicks},{Gen0 - start.Gen0},{Gen1 - start.Gen1},{Gen2 - start.Gen2}");
    }
}
