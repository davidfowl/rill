# How much does an idle WebSocket cost?

On this Linux x64 host a single connection in the standard Native AOT WebSocket sample already cost about 6 MiB of process RSS. At 4,096 connections a 7 MiB budget therefore leaves roughly 220 bytes of growth per session. A temporary array during the upgrade matters if the GC has no reason to collect it over the lifetime of the test.

[Sample output storage](../benchmarks/results/footprint/outputs/summary.md) · [First change and client wakeups](../benchmarks/results/footprint/summary.md) · [Matched throughput trials](../benchmarks/results/footprint/speed/summary.md)

## Who owns a reply?

The [C# sample](../samples/Rill.WebSockets/WebSocketProtocol.cs) writes a 129-byte HTTP upgrade, then 18-byte updates and at most 127-byte control frames. The transport accepts one borrowed range and invokes `OnWritable` after the last byte drains. The state stores the sequence and signed total in the connection slot. It acquires output storage only after receiving a complete request.

```mermaid
flowchart LR
  R[Complete request] --> B{Connection has a buffer?}
  B -->|Yes| W[Fill and submit the reply]
  B -->|No| S[Take the worker spare or allocate]
  S --> W
  W --> P{Bytes left?}
  P -->|Yes| C[Connection keeps the buffer]
  C -->|Resume write| P
  C -->|Abort| D[Drop with the slot]
  P -->|No| F{OnWritable and spare empty?}
  F -->|Yes| A[Return buffer to this worker]
  F -->|No| H[Retain for this session]
```

Each worker has one spare. A short write leaves the buffer in the slot, which follows the connection even if another worker owns the next turn. An overlapping write may need a second buffer. A slow receiver can therefore keep more storage than an idle one. The session adapter has no completion callback and retains its array until disposal. [Lifetime checks](../tests/Rill.Tests/UpgradeTests.cs) cover fragmented upgrades, two pending handshakes, reuse after completion, a 125-byte ping and overlapping replies.

The [first change](https://github.com/davidfowl/rill/commit/4d7ae7f) reused just the upgrade response. At 4,096 connections median RSS fell from 7.45 to **6.71 MiB** with no deadline and from 7.87 to **7.10 MiB** with a five-minute deadline on each socket. Each session still had a separate array for its 18-byte updates. The next experiment lets data and control frames use the same spare.

### Reusing the frame buffer

With the [final sample](../benchmarks/results/footprint/outputs/resident/idle.csv), **the standard Native AOT build cleared 7 MiB in all six trials**. Median RSS was 6.46 MiB without a deadline and 6.86 MiB with all 4,096 deadlines armed. The same reference revision in this rotation used 7.44 and 7.81 MiB respectively. The smallest margin was only 140 KiB. Different libraries or page residency can erase it.

Under [active traffic](../benchmarks/results/footprint/outputs/pressure.csv) the standard build delivered 233.9K verified updates/s versus 232.6K for the reference. Median server CPU was 5.69 versus 6.03 µs/update. Median p99 rose from 680 to 756 µs. The throughput ranges overlap, so the repeatable benefit here is lower resident memory. Compact AOT used 6.65 MiB with deadlines and managed 196.7K updates/s with 1,373 µs p99. Keep the standard build as the sample baseline.

### Steady-state allocations

The [allocation check](../benchmarks/Rill.Benchmarks/AllocationLab.cs) runs the actual C# sample protocols over loopback in a separate JIT experiment with Server GC. Eight persistent clients run on the control thread. Two Balanced workers apply the protocols and refresh five-minute connection timers. After warm-up the controller schedules callbacks on each worker and reads `GC.GetAllocatedBytesForCurrentThread` before and after the measured requests. The callbacks also check that each worker observes a deliberate allocation of at least 4,096 bytes in a separate interval.

In [three runs](../benchmarks/results/footprint/outputs/allocations.csv) both workers recorded **zero allocated bytes** over a total of 3,072 HTTP downloads, 1,572,864 GETs and 196,608 WebSocket updates. Each positive control measured 4,120 bytes. Linux CI repeats a single run and checks both worker counts.

A later [Linux CI trial](https://github.com/davidfowl/rill/actions/runs/52161064593/job/161293874049) at [7145708](https://github.com/davidfowl/rill/commit/71457084d4fdabc621b244b600b7c74271fe8e8c) recorded 6,192 managed bytes on **each** Redis worker over 524,288 GETs. HTTP and WebSocket stayed at zero. The [unchanged retry](https://github.com/davidfowl/rill/actions/runs/52161064593/job/161294634892) recorded zero on both workers for all workloads. Both runs measured 4,120 bytes on each positive control. The [original counters](../benchmarks/results/footprint/outputs/ci-allocations.csv) include both attempts. These totals cannot distinguish a one-time allocation from recurring work or identify the allocating code. Zero steady-state allocation remains a target.

The harness preserves the initial row and the strict zero-byte CI check. After a nonzero result it now runs the probes with no requests, then eight equal blocks on the same connections. Set `RILL_ALLOCATION_PROBES=1` to request that diagnostic even after a clean measurement. Standard error reports worker bytes and process-wide collection counts for each interval. Extra probes change timing, and a quiet follow-up cannot rule out a previous allocation.

The same 6,192 bytes per Redis worker appeared in a [second .NET 10 CI run](https://github.com/davidfowl/rill/actions/runs/52225717998/job/161501746015). Both the no-request probe and eight subsequent 512-round blocks recorded zero on the same connections. An [unchanged rerun](https://github.com/davidfowl/rill/actions/runs/52225717998/job/161504311230) recorded zero throughout the measured interval. Both attempts are in the table above. The source of this intermittent allocation remains unresolved.

The client checks every HTTP byte, Redis value and WebSocket sequence and total. The server’s read and write counters must agree with the expected byte counts. The counters cover managed allocations on the two workers. Admission, connection setup, the control thread, native libraries, OS allocations, and behavior under more severe backpressure require separate measurement.

### JIT allocation checks on .NET 11

An [eight-client CI trial](https://github.com/davidfowl/rill/actions/runs/52236074078/job/161534534432) recorded **40 bytes on each Redis worker** during 524,288 GETs. The [intervals](../benchmarks/results/jit-probes/ci-161534534432.txt) show zero in the empty control and eight subsequent blocks of 65,536 GETs. The [unchanged retry](https://github.com/davidfowl/rill/actions/runs/52236074078/job/161536725111) passed. The [CI records](../benchmarks/results/footprint/outputs/ci-allocations.csv) keep the first result and the retry.

The [local repeat](../benchmarks/results/jit-probes/local/summary.md) used .NET 11.0.1 with Server GC on EPYC 9V74. Four rounds rotated the JIT with tiered compilation on and off, and two ways of reading the counters. One posts a timer callback as in CI. The other samples the worker between turns. All 48 full intervals and all 48 empty controls measured zero. Of 384 shorter intervals, one measured **40 bytes on the second WebSocket worker** over 8,192 updates, with tiering on and a timer callback. Every positive control registered 4,120 bytes. No collection count changed during the measured intervals.

The counts alone cannot attribute the 40 bytes to the protocol, runtime or measurement. The local repeat failed the strict zero-byte requirement. Treat the [Native AOT results](net11.md#separate-allocation-controls) separately. Run `bash scripts/compare-jit-allocations.sh` on Linux with at least two CPUs to repeat the rotation. The script writes all readings and the summary before returning a failure for any nonzero interval.

### Native AOT worker allocations

[Linux x64](../benchmarks/results/worker-allocations/x64/allocations.csv) · [Linux Arm64](../benchmarks/results/worker-allocations/arm64/allocations.csv) · [Workflow run](https://github.com/davidfowl/rill/actions/runs/52168376819)

The [allocation probe](../scripts/compare-allocations.sh) publishes a smaller entry point for the existing [worker measurement](../benchmarks/Rill.Benchmarks/AllocationLab.cs). Both the C# samples and the matched application run under speed-optimized Native AOT with Server GC. The samples use their timed callbacks with the default heap. The matched server enables ready batch completion, reply reuse and the hierarchical wheel with a three-second idle deadline for WebSockets. Each workload owns a new server and two new worker threads.

Every one of **36 measured intervals** recorded zero managed bytes on both workers. Each positive control recorded 4,120 bytes for an intentional 4,096-byte array. There were three runs per protocol, workload and architecture. Each interval had eight connected clients and included the following verified work after warm-up.

| Workload | Operations per interval | Bytes read | Bytes written |
|---|---:|---:|---:|
| HTTP | 1,024 bodies | 41,984 | 1,073,827,840 |
| Redis | 524,288 GETs | 11,534,336 | 37,224,448 |
| WebSocket | 65,536 updates | 1,441,792 | 1,179,648 |

This test does not measure throughput or prove that a new backpressure pattern will never require another pending reply buffer. It cannot resolve the isolated JIT result above. The counters exclude native allocations, connection establishment, the client and the control thread.

On a Linux machine with at least two logical CPUs, the .NET 11 Native AOT prerequisites and `nettle-dev`, run `MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh`. The manual **Native AOT worker allocations** workflow runs both architectures. A nonzero reading fails the driver after all completed measurements are retained.

### Native AOT at the transport connection counts

The [eight-client x64 repeat](../benchmarks/results/worker-allocations/standard-x64/allocations.csv) on the same revision also recorded zero managed bytes across 18 intervals covering the sample and matched protocols.

The [x64 follow-up](../benchmarks/results/worker-allocations/workloads-x64/allocations.csv) uses the matched protocol at the connection counts of the [six-transport comparison](comparison.md). It checks all replies and the workers' byte totals. In three fresh runs, **both workers recorded zero managed bytes for each workload**. Every positive control recorded 4,120 bytes.

| Workload | Connections | Verified per run | Verified over three runs |
|---|---:|---:|---:|
| HTTP | 8 | 1,024 bodies | 3,072 bodies |
| Redis | 24 | 1,572,864 GETs | 4,718,592 GETs |
| WebSocket | 4,096 | 524,288 updates | 1,572,864 updates |

This is a separate [Native AOT diagnostic](../benchmarks/results/worker-allocations/workloads-x64/manifest.txt) with Server GC. A control thread sends to every client and verifies their replies before starting the next round. Every WebSocket stays active and refreshes a three-second deadline. The throughput runs use independent clients and include four expiring connections. The counters cover managed allocations on the two workers after warm-up. They exclude setup, client memory, native allocations and shutdown.

Use the [measured revision](https://github.com/davidfowl/rill/commit/975ba2609357bbece05e1cf97b7d194fcbf77041) and run `MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh workloads`. Both TCP endpoints live in one process, so the script checks for a descriptor limit of at least 8,400. The manual worker allocation workflow also offers `workloads`. Its default `standard` setting preserves the original eight-client comparison.

## Measuring the entire process

Each [idle trial](../benchmarks/Rill.Benchmarks/RuntimePeer.cs) starts a fresh two-worker server, upgrades TCP clients, sends a first update and checks the sequence and total. The client waits 500 ms at each of 1, 1,024 and 4,096 sockets, then reads the server’s [Linux smaps](../benchmarks/Rill.Benchmarks/ResidentMemory.cs). All sessions receive another verified update and a closing handshake. There is no forced collection. Armed and unarmed runs use separate processes. The C# hosts verify Server GC.

* RSS sums the resident pages of every mapping. This includes shared libraries, application code and touched stack pages. Kernel socket memory is outside process RSS. PSS divides shared pages among processes and is subject to per-mapping rounding.
* Anonymous pages, private pages and library mappings can overlap. The sample’s OpenSSL mappings alone contributed about 2.46 MiB. No library costs were deducted from the target.
* Growth includes allocator slack, transient allocations, page faults, and timer index resizing. It describes the measured opening sequence. A heap census after collection or a long-running churn test answers a different question.

The [compact build](../scripts/build-aot.sh) requests size optimization, identical method folding and resource keys and disables debugger and stack trace support. It is an opt-in experiment. Use the ordinary build for diagnostics. Both compile the same sample and matched entry points.

## Shared application control

The [matched application](matched.md) still gives each connection a 160-byte output buffer for WebSockets in all three languages. It uses the same compiled parser, reply construction and state updates. The sample’s storage changes do not run in these trials. The matched C++ and Tokio servers start smaller and grow faster in this particular fixture.

| Matched server | MiB at one socket | At 4,096 | With 4,096 deadlines | Growth B/session without deadlines |
|---|---:|---:|---:|---:|
| Rill Native AOT | 5.89 | 7.11 | 7.51 | 311 |
| Rill compact AOT | 5.68 | 6.90 | 7.30 | 311 |
| Tokio | 4.14 | 10.14 | 10.67 | 1,536 |
| C++ epoll | 4.34 | 7.57 | 7.57 | 827 |

[Raw RSS and mapping totals](../benchmarks/results/footprint/resident/idle.csv) cover three runs per row per deadline setting. Only the compact matched host cleared 7 MiB without deadlines. All matched hosts exceeded it with deadlines.

### How fast is the compact build?

[Four full rotations](../benchmarks/results/footprint/speed/summary.md) compared two workers per server and a shared client on Linux loopback. All hosts used ordinary writes for the 1 MiB response. The Redis client verified batches of 16 GETs. The WebSocket test used two senders with a window of 32 each, shuffled connections, FIFO verification, 4,096 sessions and four checked idle expirations. Neither side used the diagnostic clock probes. Each cell is the median of four fresh runs.

| Server | HTTP Gbit/s | M GET/s | k updates/s | WS p99 µs | Server µs/update | Client µs/update |
|---|---:|---:|---:|---:|---:|---:|
| Rill Native AOT | 47.18 | 2.58 | 217.0 | 893 | 6.25 | 8.77 |
| Rill compact AOT | 53.87 | 2.44 | 217.7 | 852 | 6.16 | 8.85 |
| Tokio | 56.13 | 2.38 | 273.9 | 546 | 6.07 | 7.13 |
| C++ epoll | 54.10 | 2.79 | 204.3 | 984 | 5.67 | 9.44 |

The compact build saved resident memory and had similar WebSocket throughput here. HTTP varied widely. In [round three](../benchmarks/results/footprint/speed/policies.csv) the standard Rill host and C++ each fell below 78K updates/s. Both runs are included. These short trials support keeping the compact switches optional. No server cleared the combined throughput, CPU and tail targets.

The server CPU gap between compact Rill and Tokio was 0.09 µs/update. The client gap was 1.72 µs/update. Both clients used over 1.9 cores out of two sender threads. The four-CPU quota includes both processes. The [reader trials](kernel.md#does-the-client-change-send-cost) demonstrate how changing only the client can move server costs. The [client call probes](kernel.md#where-does-the-generator-spend-its-time) isolate the largest difference in the send path. Sustaining 300K/s with a fixed offered schedule and spare client capacity still needs verification.

## Reusing output in the shared protocol

Can the matched host save memory without changing the wire code? A separate Rill Native AOT build gives each worker one spare output array. It still calls the same compiled `wire_step` with 160 bytes for HTTP and WebSockets or 1,136 bytes for Redis. Admission, timer policy, I/O budgets and wire fixtures stay fixed. The cross-language comparison above keeps one array per connection on every server.

The [experimental adapter](../benchmarks/Rill.Benchmarks/MatchedProtocol.cs) acquires its workspace on first input, including a fragment. It keeps the array through a partial request or write. Only `OnWritable` can return it to the current worker's empty spare slot. If the spare is occupied, the connection keeps its array. Close drops the reference with the slot. Slow peers and overlapping sends can still require many arrays. The [independent wire checks](../tests/matched.mjs) include four concurrent Redis readers that delay consuming different replies.

| Rill build | Idle MiB | Idle MiB with deadlines | Active WS MiB | WS k updates/s | p99 µs | Server µs/update | HTTP Gbit/s | M GET/s |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Array per connection | 7.11 | 7.51 | 7.51 | 224.4 | 683 | 6.27 | 62.56 | 3.06 |
| Worker spare | 6.27 | 6.67 | 6.67 | 231.6 | 629 | 5.79 | 57.67 | 3.01 |

Each value is a median of four fresh processes on Linux loopback. With 4,096 idle sessions and five-minute deadlines, [whole-process RSS](../benchmarks/results/buffers/summary.md) fell by **0.84 MiB**. The reuse build measured 6.60–6.67 MiB and the control 7.50–7.52 MiB. Growth from one to 4,096 sessions fell from 413 to 197 bytes per added session. That includes allocator and page effects. Deadline storage still costs about 0.40 MiB for these sessions in both builds.

[Throughput and CPU](../benchmarks/results/buffers/speed/summary.md) show a smaller, less certain effect. WebSocket ranges overlapped at 209–256K and 216–246K updates/s. The generator used over 1.9 cores in both settings. HTTP and Redis medians fell with reuse. Keep this change opt-in and separate from the shared-storage comparison. The [raw data](../benchmarks/results/buffers/speed) include all timed runs. A shell edit interrupted the wrapper after the last trial. The report validated the complete matrix before calculating these values. A separate one-round check of the updated script completed successfully and is excluded from the four-run medians.

## Reproduce on Linux

Install the [matched dependencies](native.md#reproduce), the Native AOT prerequisites for .NET 11, Node.js and taskset. Allow over 4,096 descriptors in each process. The optional reference build needs the git history containing [87ad006](https://github.com/davidfowl/rill/commit/87ad006). It extracts the source into a separate directory under `artifacts`. Use a fresh results directory for each study.

```sh
bash scripts/build-matched.sh
REFERENCE=1 bash scripts/build-aot.sh
node tests/matched.mjs --aot --aot-small
RESULTS=artifacts/outputs bash scripts/compare-outputs.sh
```

The recorded shared-application matrix and upgrade-only study used [4d7ae7f](https://github.com/davidfowl/rill/commit/4d7ae7f). Build that revision in a separate checkout using the first two commands above for the exact sample version. The current sample includes the subsequent frame change. The following commands run the shared comparison and the [diagnostic reader experiment](kernel.md#does-the-client-change-send-cost). Adjust the disjoint CPU lists to the host.

```sh
base=artifacts/footprint
REFERENCE=1 RESULTS=$base/resident bash scripts/compare-resident.sh
PEERS="match-aot match-aot-small match-tokio match-cpp" STUDIES="policies network" ROUNDS=4 RESULTS=$base/speed bash scripts/compare-matched.sh
node scripts/matched-report.mjs "$base/speed"
export RILL_SERVER_CPUS=1,3 TWO_CPUS=0,2
WORKERS=1 RESULTS=$base/wakes bash scripts/compare-wakes.sh
WORKERS=2 RESULTS=$base/wakes2 bash scripts/compare-wakes.sh
node scripts/footprint-report.mjs "$base"
```

For the output storage experiment, run the following after `bash scripts/build-matched.sh`. Use the ordinary Native AOT build as the only control for `match-aot-reuse`.

```sh
MATCH_REUSE=1 bash scripts/build-aot.sh
node tests/matched.mjs --aot --aot-reuse
base=artifacts/buffers
MATCH_REUSE=1 ROUNDS=4 RESULTS=$base/resident bash scripts/compare-resident.sh
node scripts/footprint-report.mjs "$base" resident
PEERS="match-aot match-aot-reuse" STUDIES="policies network" ROUNDS=4 RESULTS=$base/speed bash scripts/compare-matched.sh
node scripts/matched-report.mjs "$base/speed"
```

## Worker allocation checkpoints

See the [timer gate comparison](timer-gate.md) for the follow-up with array writes on both sides, deadline timings and live WebSocket pairs.

A [failed .NET 11.0.1 CI check](../benchmarks/results/worker-stages/ci-161567888694.txt) recorded **6,192 bytes on each HTTP worker** over 1,024 verified bodies. Both counters stayed flat in the empty interval and eight follow-ups on the same connections. The positive controls each registered 4,120 bytes. Redis and WebSocket were flat in that process. A subsequent green run cannot explain that failure.

[Timer study on x64](../benchmarks/results/worker-stages/x64/summary.md) · [Arm64](../benchmarks/results/worker-stages/arm64/summary.md) · [Reply study on x64](../benchmarks/results/array-writes/x64/summary.md) · [Arm64](../benchmarks/results/array-writes/arm64/summary.md)

### Is entering a timer lock free?

A synthetic poller lets a second thread take an immediately due callback while the producer is returning from `Wake` inside `Timers.Add`. Storage is prepared before the measured handoff. The worker measures total bytes and bytes just at entry to `lock`. Waiting for an acknowledgement and then spinning varies contention. The spin counts are experimental settings and have no portable duration.

* In the first study, 128 spins with a fresh object gate produced exactly 40 bytes at lock entry in 1,994 of 2,048 takes on x64 and 2,041 on Arm64. Releasing before the wake measured zero in all 2,048 takes on each host.
* Using `System.Threading.Lock` enlarged an empty timer index from 136 to 152 bytes. With a fresh gate and 1,024 spins, all 2,048 takes still allocated 120 bytes on each host. Reuse usually avoided the allocation. CoreCLR can [inflate a thin lock](https://github.com/dotnet/runtime/blob/v11.0.1/src/coreclr/System.Private.CoreLib/src/System/Threading/ObjectHeader.CoreCLR.cs#L65-L95) and [create a wait event](https://github.com/dotnet/runtime/blob/v11.0.1/src/libraries/System.Private.CoreLib/src/System/Threading/Lock.cs#L680-L706) under contention.
* This explains a way a worker can allocate 40 bytes. It does not identify the source of an earlier uninstrumented reading. Moving the wake outside the critical section would require preserving the shutdown and descriptor lifetime guarantees.

### What does a reply cost?

The first instrumented study recorded three 6,192-byte worker deltas on Arm64, all inside the protocol region. One came from an HTTP follow-up and two from the same Redis follow-up. Both samples passed a borrowed `ReadOnlyMemory<byte>` to the general write overload. The WebSocket sample already submits its array, offset and length directly.

The new sample driver uses `MemoryMarshal.TryGetArray` and the range overload for its array-backed replies. It keeps the slice offset and borrows through the same completion callback. Rill still preserves custom memory managers on the public `Write(ReadOnlyMemory<byte>)` path. The harness compares the two sample paths in fresh processes. Only instrumented builds read counters around [the manager type test](https://github.com/dotnet/runtime/blob/v11.0.1/src/libraries/System.Private.CoreLib/src/System/Runtime/InteropServices/MemoryMarshal.cs#L394-L402).

CoreCLR 11.0.1 starts with [128 entries and doubles on growth](https://github.com/dotnet/runtime/blob/v11.0.1/src/coreclr/vm/castcache.h#L179-L198). Each entry is 24 bytes on these machines. The [allocation includes one extra entry](https://github.com/dotnet/runtime/blob/v11.0.1/src/coreclr/vm/castcache.cpp#L17-L51). The first expansion fits a 1,542-element Int32 array, or `(256 + 1) × 24 + 24 = 6,192` bytes including the array header. The size match alone cannot attribute a historical allocation.

[Local round 9](../benchmarks/results/array-writes/local/regions.csv#L982-L983) caught **6,192 bytes on each Redis worker inside the manager type check itself**. The control thread then observed a 1,542-element cast table. The [tiered x64 code](../benchmarks/results/array-writes/codegen/stock-tiered.asm) calls `CORINFO_HELP_ISINSTANCEOFANY` from the generic helper, which [consults the shared table](https://github.com/dotnet/runtime/blob/v11.0.1/src/coreclr/System.Private.CoreLib/src/System/Runtime/CompilerServices/CastHelpers.cs#L57-L88). The [array path](../benchmarks/results/array-writes/codegen/array-tiered.asm) avoids that helper. The independently [fully optimized baseline](../benchmarks/results/array-writes/codegen/stock-full.asm) instead uses `ISINSTANCEOFCLASS`. One disassembly cannot represent every compilation tier. The snapshots locate the allocating call. They do not prove which object an earlier CI run allocated.

The reply study also collected [local interval counters](../benchmarks/results/array-writes/local/summary.md). Every one of the twelve 40-byte deltas on instrumented workers occurred at entry to the due-timer lock, seven on the old path and five on the new path. Two happened in empty intervals. The uninstrumented builds each recorded seven more 40-byte intervals. No new-path interval registered 6,192 bytes. On hosted x64 every measured interval was flat. On Arm64 one uninstrumented WebSocket follow-up in the array build registered 40 bytes. The shared sample optimization removes the manager check from ordinary array writes, but we cannot claim zero worker allocations across all trials. The separate code-generation runs also recorded 40 bytes in [Redis without tiering](../benchmarks/results/array-writes/codegen/stock-full.csv) and [WebSockets with tiering](../benchmarks/results/array-writes/codegen/stock-tiered.csv) on the old path. These anomalies remain in the records.

### Reproduce the diagnostics

Use the [manual workflow](../.github/workflows/worker-stages.yml) or a clean Linux checkout with .NET 11, Node and at least two CPUs. Each command creates separate builds under the printed output directory using the committed sources. The lock study restores the older sample path for both controls. Use the revision in a report to reproduce its exact instrumentation. The newer probe additionally isolates the type check.

```bash
bash scripts/compare-worker-stages.sh array
# On repeat runs substitute the fresh array directory printed above.
bash scripts/write-path-codegen.sh artifacts/worker-stages
bash scripts/compare-worker-stages.sh lock
```

Each process uses two dedicated server workers, eight real TCP clients and Server GC. The control thread verifies replies and logs all intervals, including nonzero deltas. The report checks byte totals per worker against disjoint regions. The original can differ from the instrumented build because checkpoints affect timing. Only the synthetic handoff disables tiering. These are allocation tests. Never use their elapsed times as throughput measurements. The independent CI check still requires zero on **each** uninstrumented worker.
