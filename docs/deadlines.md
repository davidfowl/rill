# When to use a timing wheel

The [timer gate study](timer-gate.md) compares monitor and explicit lock costs for the heap, shared wheel and single-owner wheel.

The indexed heap is the default. Try the wheel when an active connection keeps extending the same distant idle deadline. At 1,048,576 live deadlines the owner-only wheel took **4.35 ns per extension**, against 168.67 ns for the heap. The heap handled the eventual expiry check about ten times faster. In the WebSocket benchmark the wheel did **not** improve median throughput.

```csharp
var options = new Options
{
    Workers = 2,
    Policy = Scheduling.Balanced,
    ConnectionTimers = TimerIndex.HierarchicalWheel
};
```

There is no new callback or thread. Set a deadline with `c.ScheduleAfter(timeout, timerId)`, replace it by scheduling the same ID again and cancel with `c.CancelTimer(timerId)`. See the [stateful sample](../samples/Rill.WebSockets/Program.cs) and [protocol contract](protocol.md).

## How a deadline moves

```mermaid
flowchart LR
    S[Schedule or replace] --> E{Extend a bucketed timer?}
    E -->|Yes| U[Update due time and sequence in place]
    E -->|No| I{Beyond cursor interval?}
    I -->|Yes| W[Radix 64 wheel]
    W -->|Bucket opens| I
    I -->|No| H[Exact heap]
    H -->|Due| Q[Queue connection on home worker]
    Q --> C{Still current at claim?}
    C -->|Yes| T[OnTimer]
    C -->|No| X[Discard wake]
```

* [The wheel](../src/Rill/TimingWheel.cs) uses the highest differing bit between the absolute deadline and a monotonic cursor to choose a level. Each level has 64 buckets. One bitmap per level and one bitmap of nonempty levels locate the next occupied boundary without walking elapsed ticks. At a 1 GHz Stopwatch frequency, the lowest interval is 524,288 ns and eight levels cover positive signed timestamps. The interval controls promotion. The exact timestamp controls expiry.
* A bucket opening is a lower bound. Moving a deadline later can leave its links alone. A sooner deadline is reindexed immediately. At the old boundary the worker checks the latest value, promoting into a finer bucket or the exact heap. This can cause extra wakes. Empty time periods cost no per-tick work.
* [The index](../src/Rill/Timers.cs) uses integer links in a 40-byte entry and reserves a four-byte heap index per capacity slot for both strategies. Arrays double and retain their high-water capacity. Standalone callback references are allocated separately on demand. The wheel adds 2,112 bytes of bucket and bitmap elements on this host, plus object overhead per worker. It has no per-timer node allocation.
* With stealing disabled, only the home loop can extend a bound deadline. The common head-ID extension changes two fields without a lock. External standalone callbacks have a separate heap and wake the poller as needed. The worker checks the minimum of both indexes. With stealing enabled, the timer gate serializes bound mutations and expiry. Callbacks execute outside the locks.
* [The scheduler](../src/Rill/Scheduler.cs) permits 64 promotions and 16 expirations per pass. A partially drained bucket keeps its boundary published, so the worker can check I/O and resume without sleeping. Equal timestamps use insertion order in the exact heap. Delivery still depends on queue order and ownership. The [transport](../src/Rill/Transport.cs) claims up to eight ready timers on a connection per turn. Replacement, cancellation or close can win before claim.

Finding an ID costs O(k) for k timers on a connection, O(1) for the head. Bucket insertion, unlink and lookup are O(1) for fixed-width timestamps. Heap operations cost O(log n) for n indexed timers. A full bucket may touch every entry and ultimately require O(n log n) heap work. The budget bounds promotion count per pass, not tail latency. A blocking callback can still stall a worker.

## Reset frequently, expire rarely

[Raw samples](../benchmarks/results/deadlines/reset.csv) · [C# driver](../benchmarks/Rill.Benchmarks/DeadlineLab.cs) · [C++ driver](../benchmarks/peers/cpp/deadlines.hh)

Five rotated trials per size, medians below. The synthetic clock starts deadlines at 300 s and spaces them by 1 µs. One ID per connection, sequential visits, one silent connection per 1,024 and 4,190,208 refreshes per trial. The final check advances to the last original deadline and verifies exactly the silent IDs. Then it cancels all survivors. The driver drains without the event loop's pass budget. Costs exclude network traffic, admission and a clock read per refresh. .NET ran with Server GC and tiering off. All measured .NET refresh loops allocated zero bytes on their calling thread.

| Variant | 1,024 ns/reset | 65,536 ns/reset | 1,048,576 ns/reset | Check at 1M, ms | Cancel at 1M, ns |
|---|---:|---:|---:|---:|---:|
| Indexed heap | 96.01 | 107.15 | 168.67 | 1.22 | 378.74 |
| Wheel, eager relink under lock | 27.16 | 28.51 | 30.89 | 11.63 | 22.20 |
| Wheel, deferred under lock | 14.72 | 14.96 | 14.36 | 10.51 | 20.59 |
| Wheel, deferred on owner | 3.92 | 4.26 | 4.35 | 12.24 | 22.23 |
| Seastar timer_set | 4.01 | 4.22 | 4.43 | 3.09 | 1.93 |

The C++ control instantiates the unmodified [Seastar container](https://github.com/scylladb/seastar/blob/seastar-25.05.0/include/seastar/core/timer-set.hh#L33-L230). Its 24-byte intrusive test node is addressed directly and lacks Rill's connection ID search, dispatch handshake and sequence ordering. Seastar and the owner wheel overlap at 1M (4.15–5.15 and 3.85–5.07 ns respectively). The eager and locked controls isolate deferred movement and ownership. The lock is uncontended in this test. A heap with the same owner specialization could also benefit.

## Relative deadlines on the connection API

The index benchmark supplies an absolute timestamp. A protocol calling [ScheduleAfter](../src/Rill/IProtocol.cs) also converts a relative delay and reads the clock. A 10 MHz clock counts the same units as TimeSpan. A 1 GHz clock counts exactly 100 units per TimeSpan tick. Both conversions fit a checked 64-bit operation whenever the result is representable. Other clock frequencies still use a wide intermediate and round up. The checked addition to the current timestamp and the timer index are unchanged.

[Ten paired trials](https://github.com/davidfowl/rill/actions/runs/52167779470) per compiler and host measured the whole call in nanoseconds. The smaller values for the standalone index above exclude clock reads and conversion.

| Host | Compiler | Previous median ns | Current median ns | Faster pairs |
|---|---|---:|---:|---:|
| [Xeon 8370C](../benchmarks/results/refresh/x64/summary.md) | JIT | 38.06 | 23.88 | 10/10 |
| Xeon 8370C | Native AOT | 42.51 | 23.43 | 10/10 |
| [Neoverse N2](../benchmarks/results/refresh/arm64/summary.md) | JIT | 46.58 | 36.92 | 10/10 |
| Neoverse N2 | Native AOT | 43.54 | 35.76 | 10/10 |

The [refresh loop](../benchmarks/peers/TimerRefresh.cs) warms 4,096 connection slots for 32 passes, then extends the same three-second deadline 1,024 times per slot. It requires zero managed bytes in the timed loop and one successful cancellation per slot afterward. Each pair alternates order on one logical CPU. JIT tiering is disabled. Both Linux clocks reported 1 GHz. There is no socket activity, polling or timer expiry in this test. A saving of 19 ns represents about 0.4% of a 4.5 µs CPU budget for a single update.

Run `bash scripts/compare-refresh.sh` on Linux x64 or Arm64 with Git history, .NET 11, Node and the Native AOT prerequisites. Only `IProtocol.cs` differs between builds. The [conversion tests](../tests/Rill.Tests/TimerTests.cs) also exercise fractional frequencies, a one-tick delay, negative inputs and overflow.

In the [paired TCP study](arm64.md#measuring-the-timer-change-over-tcp), both builds used 2.96 µs of server CPU per WebSocket update in the median saturation trial. The faster reset produced no clear throughput gain. Two of four trials with the new conversion missed the scheduled latency target.

## Real TCP with idle deadlines

[All trials](../benchmarks/results/deadlines/refresh.csv) · [Workload](../benchmarks/Rill.Benchmarks/RefreshLab.cs) · [Minute runs, bursts and memory](load.md)

Two senders each rotate batches of 64 over half of 4,096 upgraded TCP connections. Every masked update must return the correct sequence and running total. Four connections go silent and must reach EOF after a three-second idle deadline. The client checks the final state of every survivor. The Rill driver also checks server byte counts, active connections, faults and rejections. The EOF test observes time on the client. It cannot time the exact server callback.

Four rotated six-second trials after two seconds of warm-up, two workers, medians. Time includes batch queueing at the client. The closed loop slows down when a batch stalls. It measures saturation, not scheduled arrival latency. The small Rill allocation deltas include its diagnostic control channel.

| Server | Updates/s | Range, thousands/s | Server µs/update | p99 µs | p99.9 µs | End RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| Rill heap | 199,813 | 161–241 | 5.81 | 771 | 2,648 | 49.40 |
| Rill wheel | 180,161 | 170–190 | 5.73 | 831 | 3,684 | 49.56 |
| Tokio 1.48 with Sleep | 269,047 | 258–280 | 6.13 | 512 | 2,543 | 7.65 |
| C++ epoll with timer_set | 235,496 | 210–271 | 4.94 | 599 | 2,056 | 7.49 |

Tokio delivered the most updates with higher CPU cost per update. C++ used the least server CPU per update. The Rill ranges overlap. A few nanoseconds of timer work explain little of the several microseconds spent per verified update. The peers also differ in batching, connection distribution and parsing. Tokio checks its timer on the initial frame read. This client sends whole frames and does not test stalled partial reads. See the [native comparison](native.md) for the other workloads and implementation choices.

The [earlier run](../benchmarks/results/deadlines/baseline) used the locked deferred wheel under the name `wheel`. It measured 13.51 ns at 1M and 186,971 updates/s. Keep the rounds separate.

## Reproduce

Use Linux x64, .NET 11, two or more available CPUs and at least 4,200 descriptors per process. The machine here had a four-CPU quota shared with the clients, Linux 6.18.64, AMD EPYC 9V74, SDK 10.0.405 and .NET 10.0.16.

```sh
dotnet build Rill.slnx -c Release
dotnet run --project tests/Rill.Tests -c Release --no-build
bash scripts/compare-deadlines.sh
bash scripts/stress-deadlines.sh
```

For C++ and Rust, follow [native build prerequisites](native.md) and use `NATIVE=1 bash scripts/compare-deadlines.sh`. Set `RESULTS` to select a directory. The [wheel tests](../tests/Rill.Tests/WheelTests.cs) cover 524,288 randomized changes across four configurations, large clock jumps, every bit boundary, tie ordering, partial drains and cancellation. The [scheduler model](../model/README.md) checks the ownership handoff at a higher level.
