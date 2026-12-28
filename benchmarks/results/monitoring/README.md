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

## Fault capture on successful requests

[Source](https://github.com/davidfowl/rill/commit/faee6bb97138d952fc826a3a62e825f40f140658) · [Hosted runs](https://github.com/davidfowl/rill/actions/runs/52309976254) · [Capture semantics](../../../docs/architecture.md#investigate-a-fault)

The .NET 11 Native AOT probe used Server GC, two workers and the same fault capture settings as the programs it exercises. The C# samples enable capture. The matched transport servers use the default setting, off. These servers also use different application protocols. This checks their individual allocation counts and cannot establish a CPU cost for enabling capture.

| Host | Worker measurements | Intervals | Managed bytes on workers | GC count increments | Positive controls detected |
|---|---|---:|---:|---:|---:|
| [EPYC 7763](x64/manifest.txt) | [Full](x64/allocations.csv) · [All intervals](x64/intervals.txt) | 180 | 0 | 0 | 180/180 |
| [Neoverse V3](arm64/manifest.txt) | [Full](arm64/allocations.csv) · [All intervals](arm64/intervals.txt) | 180 | 0 | 0 | 180/180 |

Each host ran three rounds. A full interval verifies 1,024 HTTP downloads on 8 connections, 1,572,864 GETs on 24 connections or 524,288 WebSocket updates on 4,096 connections. Each interval has a separate empty control and eight short repeats. The same jobs also checked 18,432 idle worker snapshots per host. Positive controls intentionally allocated at least 4,096 bytes on each worker.

These measurements exclude initialization, the generator, native memory, terminal output and exception handling. An actual fault can allocate a sample and retain the original exception. Concurrent publishers can create competing samples, but only one occupies the slot. The [runtime tests](../../../tests/Rill.Tests/InlineTests.cs) exercise exceptions separately.

To repeat on Linux with the [benchmark dependencies](../../../docs/native.md), .NET 11 and a descriptor limit of at least 8,400, run the following in a fresh checkout.

```sh
MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh workers
node scripts/worker-snapshots-report.mjs artifacts/worker-allocations
```

### Did the exception hooks change the compiled service method?

We published the matched RillAot server on Linux x64 with .NET 11.0.101, `OptimizationPreference=Speed` and `RILL_REUSE_OUTPUT` [before](https://github.com/davidfowl/rill/commit/8e8c4ec6d3a644acb0d45b71056ae78ea5ef9537) and [after](https://github.com/davidfowl/rill/commit/5f768eac2cda991c1b79e812c6ae97e402aa4390) adding capture. The [Native AOT listing](code.txt) shows the same size for `Service` in both builds, 2,193 bytes, with the same 25 direct call targets at the same offsets. The enclosing worker loop grew from 2,251 to 2,338 bytes. The new `RecordFault` helper occupies 223 bytes in this specialization. The listing measures static code size. It cannot establish a throughput effect.

To reproduce, build each revision using the publish command in the [reply study](../../../docs/reply-stamps.md#reproduce). Keep each executable next to its `.dbg` file. Run `dotnet run --file scripts/Codegen.cs -- faults BEFORE/RillAot AFTER/RillAot` from the current checkout with GNU binutils.
