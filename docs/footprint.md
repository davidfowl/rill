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

The client checks every HTTP byte, Redis value and WebSocket sequence and total. The server’s read and write counters must agree with the expected byte counts. The counters cover managed allocations on the two workers. Admission, connection setup, the control thread, native libraries, OS allocations, and behavior under more severe backpressure require separate measurement.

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

## Reproduce on Linux

Install the [matched dependencies](native.md#reproduce), the Native AOT prerequisites for .NET 10, Node.js and taskset. Allow over 4,096 descriptors in each process. The optional reference build needs the git history containing [87ad006](https://github.com/davidfowl/rill/commit/87ad006). It extracts the source into a separate directory under `artifacts`. Use a fresh results directory for each study.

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
