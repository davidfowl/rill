using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Rill;

// Exercise submission, range lookup and completion without a socket.
// Both specializations run from the same binary and share the drain.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int sessions = 4096, rounds = 1024;
var slots = new Connection[sessions];
var timers = new Timers();
var storage = new byte[2048];
for (int i = 0; i < storage.Length; i++) storage[i] = (byte)i;
int length = int.Parse(args[1]);
if (length is < 1 or > 1136) throw new ArgumentOutOfRangeException(nameof(length));
long expected = 0;
for (int i = 0; i < sessions; ++i)
{
    int start = i & 255;
    expected += storage[start] + storage[start + length - 1] + length;
}
if (args[0] == "memory") Run<MemoryPath>();
else if (args[0] == "array") Run<ArrayPath>();
else throw new ArgumentException("Unknown path");

void Run<T>() where T : struct
{
    if (Exercise<T>(32) != 32 * expected) throw new InvalidOperationException("Warm-up failed");
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    long sum = Exercise<T>(rounds);
    long elapsed = Stopwatch.GetTimestamp() - start;
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    if (sum != rounds * expected || bytes != 0 || slots.Any(s => !s.Pending.IsEmpty))
        throw new InvalidOperationException("Bad range, pending output or allocation");
    Console.WriteLine(string.Join(",", Stopwatch.Frequency, sessions, rounds, length, elapsed,
        elapsed * 1e9 / Stopwatch.Frequency / (sessions * rounds), bytes, sum));
}

long Exercise<T>(int passes) where T : struct
{
    long sum = 0;
    for (int r = 0; r < passes; ++r)
    for (int i = 0; i < slots.Length; ++i)
    {
        ref var slot = ref slots[i];
        var c = new ConnectionContext(ref slot, i + 1, timers, 1136);
        int offset = i & 255;
        if (typeof(T) == typeof(ArrayPath)) c.Write(storage, offset, length);
        else c.Write(storage.AsMemory(offset, length));
        sum += Drain(ref slot);
    }
    return sum;
}

[MethodImpl(MethodImplOptions.NoInlining)]
static int Drain(ref Connection slot)
{
    var span = slot.Pending.Span;
    int sum = span[0] + span[^1] + span.Length;
    slot.Pending.Advance(span.Length);
    return sum;
}

readonly struct MemoryPath { }
readonly struct ArrayPath { }
