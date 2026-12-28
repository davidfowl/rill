// Compiled into private copies of Rill by compare-input.sh. Exercise just
// the ownership transfer and the writable range, without TCP or a parser.
using System.Buffers;
using System.Diagnostics;
using System.Runtime;
using System.Runtime.CompilerServices;

namespace Rill;

static class InputReplay
{
    const int Slots = 4096, Passes = 256, Limit = 512;
    static readonly Connection[] connections = new Connection[Slots];
    static readonly int[] order = Enumerable.Range(0, Slots).ToArray();
    static byte[]? spare;

    enum Mode { Whole, Split, Compact }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Visit(ref Connection c, Mode mode, byte value)
    {
#if REPLAY_BORROW
        var tail = c.ReceiveSpace(Limit, ref spare);
        if (tail.Length != Limit || spare == null) throw new InvalidOperationException();
#else
        var tail = c.Tail(Limit, ref spare);
        if (tail.Length != Limit || spare != null) throw new InvalidOperationException();
#endif
        // Leave seven bytes of a 22-byte frame on the first read. In the
        // compaction case it follows 505 bytes that have already been parsed.
        int start = mode == Mode.Compact ? Limit - 7 : 0;
        tail[start] = value;
        if (mode == Mode.Whole)
            tail[21] = value;
        else
        {
            c.Start = start;
            c.End = start + 7;
#if REPLAY_BORROW
            tail = c.ReceiveSpace(Limit, ref spare);
#else
            tail = c.Tail(Limit, ref spare);
#endif
            if (tail.Length != Limit - 7) throw new InvalidOperationException();
            tail[14] = value;
        }
        c.Start = c.End = 22;
#if REPLAY_BORROW
        var input = c.Input ?? spare!;
        int sum = input[0] + input[21];
        c.FinishInput(ref spare);
#else
        int sum = c.Input![0] + c.Input[21];
        spare = c.Input;
        c.Input = null;
        c.Release();
#endif
        return sum;
    }

    static void Measure(Mode mode, bool warm)
    {
        long sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int pass = 0; pass < Passes; pass++)
            foreach (int index in order)
                sum += Visit(ref connections[index], mode, (byte)(pass + index));
        long elapsed = Stopwatch.GetTimestamp() - start;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        if (sum != 255L * Slots * Passes || (!warm && bytes != 0))
            throw new InvalidOperationException($"Sum {sum}, allocated {bytes}");
        if (!warm) Console.WriteLine($"{mode},{Slots * Passes},{elapsed},{bytes},{sum}");
    }

    static void Main()
    {
        if (!GCSettings.IsServerGC || Stopwatch.Frequency != 1_000_000_000)
            throw new PlatformNotSupportedException();
        new Random(1776).Shuffle(order);
        spare = ArrayPool<byte>.Shared.Rent(Limit);
        foreach (Mode mode in Enum.GetValues<Mode>()) Measure(mode, true);
        foreach (Mode mode in Enum.GetValues<Mode>()) Measure(mode, false);
        ArrayPool<byte>.Shared.Return(spare!);
    }
}
