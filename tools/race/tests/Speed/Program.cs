using System.Diagnostics;
using System.Runtime.CompilerServices;

// What one operation costs in a tight loop, which is the worst case for the detector.
// Run it with and without:
//   dotnet build tests/Speed -c Release -o obj/speed
//   dotnet obj/speed/Speed.dll
//   dotnet bin/race.dll obj/speed/Speed.dll

var node = new Node();
var small = new int[4096];
var large = new long[1 << 20];
var dictionary = new Dictionary<int, int>();
var gate = new object();
var semaphore = new SemaphoreSlim(1);
var own = Enumerable.Range(0, 4).Select(_ => new SemaphoreSlim(1)).ToArray();
int shared = 0;

Measure("Add to a field", 1_000_000, () => { for (int i = 0; i < 1_000_000; i++) node.Count++; });
Measure("Read a 16 KB array", 1_000_000, () => { int sum = 0; for (int k = 0; k < 244; k++) foreach (int v in small) sum += v; node.Count = sum; });
Measure("Read an 8 MB array", 1 << 20, () => { long sum = 0; foreach (long v in large) sum += v; node.Count = (int)sum; });
Measure("Fill a dictionary", 100_000, () => { dictionary.Clear(); for (int i = 0; i < 100_000; i++) dictionary[i] = i; });
Measure("Make objects", 1_000_000, () => { for (int i = 0; i < 1_000_000; i++) node.Next = new Node { Count = i }; });
Measure("Call a method that adds to a field", 300_000, () => { for (int i = 0; i < 30_000; i++) Deep(node, 10); });
Measure("Take a lock", 200_000, () => { for (int i = 0; i < 200_000; i++) lock (gate) shared++; });
Measure("Take a lock that four threads want", 400_000, () => Parallel.For(0, 4, _ => { for (int i = 0; i < 100_000; i++) lock (gate) shared++; }));
Measure("Take a semaphore", 100_000, () => { for (int i = 0; i < 100_000; i++) { own[0].Wait(); shared++; own[0].Release(); } });
Measure("Take four semaphores on four threads", 400_000, () => Parallel.For(0, 4, n => { for (int i = 0; i < 100_000; i++) { own[n].Wait(); own[n].Release(); } }));
Measure("Interlocked.Increment", 500_000, () => { for (int i = 0; i < 500_000; i++) Interlocked.Increment(ref node.Atomic); });
Measure("Await a free semaphore", 50_000, () => Semaphore().Wait());
Measure("Await four semaphores on four threads", 200_000, () => Task.WaitAll(Enumerable.Range(0, 4).Select(n => Task.Run(async () => { for (int i = 0; i < 50_000; i++) { await own[n].WaitAsync(); own[n].Release(); } })).ToArray()));
Measure("Await Task.Yield on four threads", 200_000, () => Task.WaitAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () => { for (int i = 0; i < 50_000; i++) await Task.Yield(); })).ToArray()));
Measure("Await Task.Run", 20_000, () => Tasks().Wait());

// The best of four, after one to warm up.
static void Measure(string name, int operations, Action action)
{
    action();
    double best = double.MaxValue;
    for (int i = 0; i < 4; i++)
    {
        long start = Stopwatch.GetTimestamp();
        action();
        best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalNanoseconds / operations);
    }
    Console.WriteLine($"{name,-36}{best,8:F1} ns");
}

async Task Semaphore()
{
    for (int i = 0; i < 50_000; i++)
    {
        await semaphore.WaitAsync();
        shared++;
        semaphore.Release();
    }
}

static async Task Tasks()
{
    for (int i = 0; i < 20_000; i++) await Task.Run(() => { });
}

[MethodImpl(MethodImplOptions.NoInlining)]
static void Deep(Node node, int depth)
{
    node.Count++;
    if (depth > 1) Deep(node, depth - 1);
}

class Node { public int Count, Atomic; public Node? Next; }
