# Which lock should protect timers?

Use a private **System.Threading.Lock** for the [timer index](../src/Rill/Timers.cs). The decision favors two common operations, resetting shared deadlines and cancelling timers, and reduces the chance of allocating on a worker awakened by another thread. Keep the single-owner wheel’s direct refresh path. No public API, timer ordering, cancellation boundary, wakeup or scheduler budget changed.

There are costs. An empty timer index grew from 136 to 152 bytes on the tested 64-bit runtimes. A worker has one such index for the heap or two with a single-owner wheel and a separate callback heap. The extra 16 or 32 bytes are per worker. Wheel expiry was often slower. End-to-end throughput varied across machines.

[Local EPYC 9V74](../benchmarks/results/timer-gate/local/timing.md) · [Hosted EPYC 7763](../benchmarks/results/timer-gate/x64/timing.md) · [Neoverse N2](../benchmarks/results/timer-gate/arm64/timing.md) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52252732079)

## What allocated?

The following counts cover both workers per interval across the three machines. There were eight processes per build and host. Every process produced three workload samples, three empty intervals and 24 follow-ups. Every original measurement had a separate positive control on each worker. The checkpoints change execution timing, so keep the two types of build separate.

| Gate | Checkpoints | Original intervals with bytes | Empty intervals with bytes | Follow-ups with bytes |
|---|---|---:|---:|---:|
| Object monitor | Off | 0/72 | 0/72 | 4/576 |
| Object monitor | On | 1/72 | 0/72 | 5/576 |
| Explicit lock | Off | 0/72 | 0/72 | 0/576 |
| Explicit lock | On | 0/72 | 0/72 | 0/576 |

Each nonzero reading was 40 bytes on one worker. All six with checkpoints occurred at entry to the due-timer gate. The four others have no site attribution. The [original sample path control](../benchmarks/results/worker-stages/local/summary.md) also recorded four nonzero intervals on the monitor and none on the explicit lock. A build overlapped part of that allocation-only control. The table uses fresh runs with array-backed writes throughout.

[Local worker counters](../benchmarks/results/timer-gate/local/summary.md) · [Hosted x64](../benchmarks/results/timer-gate/x64/summary.md) · [Arm64](../benchmarks/results/timer-gate/arm64/summary.md)

Long contention can still allocate. On the hosted EPYC at 128 spin iterations, 1,988 of 2,048 fresh object gates recorded a worker allocation, compared with one explicit lock. At 1,024 iterations all 2,048 fresh explicit locks recorded 120 bytes each. A lock can require a wait event. The positive controls and this stress case matter when interpreting the zero readings above.

## Cost per operation

The table gives median reset time in ns at 4,096 sessions over six pairs per machine. The shared wheel locks the refresh path. The owner wheel can defer work until expiry. These timings are independent of the TCP throughput study.

| Host | Heap monitor | Heap lock | Shared wheel monitor | Shared wheel lock | Owner wheel monitor | Owner wheel lock |
|---|---:|---:|---:|---:|---:|---:|
| Local EPYC | 105.61 | 103.55 | 23.24 | 16.66 | 4.00 | 4.18 |
| Hosted EPYC | 128.19 | 117.37 | 25.35 | 15.94 | 4.06 | 4.15 |
| Neoverse N2 | 116.36 | 109.10 | 27.43 | 21.14 | 3.71 | 3.74 |

Across both sizes and all three machines in the first rotation, the explicit lock reduced reset time in 31 of 36 heap pairs and all 36 shared-wheel pairs. Only 10 of 36 owner-wheel pairs improved. Cancellation was faster in 100 of 108 pairs. Draining expirations improved in 24 of 36 heap pairs and just 11 of 36 pairs for each wheel. In the local 65,536-session heap the median reset took 116.43 ns with the explicit lock versus 106.88 ns with the monitor.

The x64 [monitor listing](../benchmarks/results/timer-gate/local/codegen/stock.asm) calls `Monitor.Enter` and `Monitor.Exit`. The [new listing](../benchmarks/results/timer-gate/local/codegen/explicit.asm) calls `Lock.EnterAndGetCurrentThreadId` and `Lock.Exit`. The optimized `TakeDue` method grew from 422 to 457 bytes. Code size alone does not predict the allocation or timing results.

## What happens over TCP?

Medians in thousands of verified WebSocket updates/s over four pairs per index. All socket results use the C# sample and standard JIT tiering. The separate [one-worker comparison](one-worker.md) uses the shared native protocol and the earlier Native AOT build.

| Machine | Heap monitor | Heap lock | Wheel monitor | Wheel lock |
|---|---:|---:|---:|---:|
| Local EPYC | 276.72 | 275.41 | 293.68 | 271.58 |
| Hosted EPYC | 163.42 | 144.76 | 164.16 | 165.50 |
| Neoverse N2 | 195.96 | 196.49 | 197.09 | 199.41 |

These runs give no consistent throughput win. The slower hosted EPYC heap runs also recorded 2,434 and 2,014 involuntary server switches, compared with 403 and 446 for the paired monitors. This association cannot assign a cause. All four pairings remain in the report. The local owner wheel used more server CPU with the explicit lock in all four initial pairs.

The [local repeat with reversed order](../benchmarks/results/timer-gate/local/reverse/timing.md) verified the original binaries by checksum before swapping which build ran first in every pair. The heap median changed from 273.58K/s on the monitor to 278.78K/s on the lock. The owner wheel moved from 270.92K/s to 276.56K/s. The explicit lock used less server CPU in three wheel pairs and one heap pair. The shared-wheel reset advantage held in all twelve repeat pairs. This repeat does not explain away the hosted EPYC regression.

## Does it affect idle memory?

In a separate [local Native AOT comparison](../benchmarks/results/timer-gate/local/timing.md#native-aot-idle-memory), the matched four-worker servers both produced 2,218,520-byte executables. With 4,096 verified idle WebSockets and five-minute deadlines, median RSS was 4.719 MiB with the object monitor and 4.707 MiB with the explicit lock. All eight processes stayed below 7 MiB. Page residency varied by more than the difference between medians. This test cannot resolve a few dozen bytes of extra per-worker state.

## How to compare the gates

The timer index serializes state changes and publication of the next deadline. `Add` wakes the poller while still holding the gate. If the wake fails, it removes the new entry and restores the old deadline. This also orders wakeup against shutdown. The [rollback test](../tests/Rill.Tests/TimerTests.cs) verifies that the original callback, a later timer and slot reuse all survive a failed wake. Connection callbacks still run outside the critical section.

The [allocation study](footprint.md#worker-allocation-checkpoints) identified 40-byte worker allocations where `TakeDue` entered an object monitor during concurrent scheduling. On .NET 11 the compiler emits a different entry path when the static type of the private field is `System.Threading.Lock`. Both protect the same code. The experiments change the gate type alone within each pair.

* **Construction and handoff.** The control thread measures empty timer indexes. A fake poller coordinates two real threads, with timer storage already prepared. A negative spin count means wake after release. Otherwise the producer holds the gate for a prescribed number of spin iterations after the worker acknowledges the handoff. These counts deliberately vary contention and have no fixed wall-clock duration. Fresh indexes and warmed reuse are separate cases.
* **Worker allocations.** Eight fresh JIT processes per build run HTTP, Redis and stateful WebSockets over eight connections. Each sample has a positive allocation control, a measured interval, an empty interval and eight follow-ups. The gate study uses array-backed sample writes on both sides. The two metered builds attribute allocations to stages and are excluded from timing comparisons.
* **Deadline operations.** Each index holds 4,096 or 65,536 timers. One in 1,024 expires. The rest are extended before the deadline check and cancelled afterwards. The binding, lookup and heap or wheel work is included. The single-owner wheel can extend a distant idle timer without entering the gate. Reset timings disable tiering and use a synthetic clock.
* **TCP.** The normal tiered JIT sample uses two Server GC workers on a two-CPU process mask and two senders on the other two CPUs. Four alternating pairs per timer index use two seconds of warm-up and four seconds of continuous traffic. Each trial verifies the sequence and signed total, four expirations, progress across all 4,092 active sessions and exact server byte counts. The 16-slot FIFO refills one request at a time. These measurements cover saturation. They cannot establish a scheduled latency target.

Run the [manual allocation workflow](../.github/workflows/worker-stages.yml) with `gate`, or use a clean Linux checkout with four available CPUs, .NET 11 and Node. The harness prepares separate builds from the checked-out commit and records the assembly hashes. Reports reject mismatched pairs or incomplete work. The normal allocation check in CI remains strict.

```bash
bash scripts/compare-worker-stages.sh gate
```

On Linux x64 the following optional commands use the original builds from the gate study. For the AOT comparison, prepare the shared Nettle wire library first using the [matched build](../scripts/build-matched.sh). On repeated runs substitute the fresh directory printed by the gate study. Use the same `FOUR_CPUS` setting throughout. The local run used `0,1,2,4`.

```bash
bash scripts/timer-gate-codegen.sh artifacts/timer-gate
bash scripts/compare-timer-gate.sh artifacts/timer-gate reverse
bash scripts/compare-timer-memory.sh artifacts/timer-gate
```
