# Cost of observing an idle server

[Raw getter samples](getters.csv) · [Regression test](../../../tests/Rill.Tests/TimerTests.cs)

The control thread read counters on a two-worker Balanced Linux epoll server with no connected clients. The local EPYC 9V74 ran .NET 11.0.1, SDK 11.0.101, Release and Server GC. Each process discarded its first 100,000 reads and recorded three further intervals of 100,000. Setting `DOTNET_TieredCompilation` to 0 and 1 in separate processes gave six intervals per getter.

* **before** uses [a4b140d](https://github.com/davidfowl/rill/blob/a4b140d612d70d8b5bdc16ace3488c2e99b115fe/src/Rill/Server.cs). The aggregate getter performs seven LINQ sums. The control thread allocated 28,000,000 bytes per interval with tiering off. With tiering on, the intervals allocated 28,000,000, 18,805,760 and zero bytes.
* **after** uses the single-pass aggregate getter. **worker** alternates the two workers with `server.GetWorkerStatistics(i & 1).Polls`. All twelve intervals measured zero bytes.

The stopwatch measures a loop consuming just the poll count. The compiler may eliminate unused result fields. Poll counts can stay at zero if a sample runs before a worker reaches its first wait. Use the allocation deltas here. The timings do not establish a throughput improvement.

```csharp
long start = GC.GetAllocatedBytesForCurrentThread();
long t = Stopwatch.GetTimestamp(), sum = 0;
for (int i = 0; i < 100000; i++)
    sum += server.Stats.Polls;
double ns = Stopwatch.GetElapsedTime(t).TotalNanoseconds / 100000;
long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
Console.WriteLine($"{sum},{bytes},{ns}");
```

This checks the caller's managed allocations. It excludes protocol workers, native allocations and the cost of logging. The [Windows trials](../windows-io/summary.md) predate this change and include their own sampling overhead.
