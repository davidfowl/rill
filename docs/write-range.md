# Submitting an array range

**Use the array overload when a protocol already owns an array and knows its valid range.** It reduced submission cost in 78 of 80 paired checks on two machines. Whole-server throughput changed less consistently. An application with a memory slice can keep using the existing overload.

```csharp
// The worker has already encoded count bytes starting at offset.
c.Write(buffer, offset, count);
```

## What the overload does

The socket API needs a buffer, a starting position and a length. [PendingWrite](../src/Rill/SharedPayload.cs) already stores those three fields. When a protocol supplies a `ReadOnlyMemory<byte>`, the runtime needs to distinguish memory owned by a manager from an array slice. Passing the byte array directly lets [ConnectionContext](../src/Rill/IProtocol.cs) validate the range and record it without that lookup.

Both paths borrow one range until `OnWritable` or `OnClose`. Rill rejects another write while that range is pending, along with empty, oversized and out-of-bounds ranges. A short write advances the same cursor. The pending slot remains the size of a `ReadOnlyMemory<byte>`. The same ordinary TCP send handles both cases. The [echo](../samples/Rill.Echo/Program.cs) and [streaming RESP](../samples/Rill.Bulk/BulkProtocol.cs) samples reuse their application arrays.

The [range tests](../tests/Rill.Tests/SharedPayloadTests.cs) check storage identity, integer limits, attempts to replace pending output and writes after abort. They exercise a nonzero offset over TCP alongside custom memory and shared payloads. A 4 KiB quantum forces a 1 MiB range through multiple turns with both Balanced and Steal policies.

## Cost of submission and completion

[Driver](../benchmarks/peers/WriteRange.cs) · [x64 records](../benchmarks/results/write-range/x64/summary.md) · [Arm64 records](../benchmarks/results/write-range/arm64/summary.md)

The isolated test fills 4,096 connection slots, varies the starting offset from 0 through 255 and checks a checksum over each submitted length and its first and last bytes. The same completion function advances each pending range. The two paths are specializations inside the same executable. Each pair alternates which path runs first. The JIT uses full optimization with tiering disabled. The Native AOT executable uses speed optimization. These single-threaded measurements exclude the network and scheduler.

| Machine | Compiler | Bytes | Memory slice ns | Array range ns | Faster pairs |
|---|---|---:|---:|---:|---:|
| EPYC 9V74 | JIT | 18 | 19.05 | 10.90 | 10/10 |
| EPYC 9V74 | JIT | 1,136 | 18.52 | 11.25 | 9/10 |
| EPYC 9V74 | Native AOT | 18 | 12.50 | 9.52 | 10/10 |
| EPYC 9V74 | Native AOT | 1,136 | 12.62 | 9.09 | 9/10 |
| Neoverse V3 | JIT | 18 | 19.69 | 8.13 | 10/10 |
| Neoverse V3 | JIT | 1,136 | 19.57 | 8.17 | 10/10 |
| Neoverse V3 | Native AOT | 18 | 14.23 | 6.57 | 10/10 |
| Neoverse V3 | Native AOT | 1,136 | 13.32 | 6.67 | 10/10 |

Times are medians. Both paths reported zero managed bytes in every measured loop. The two lengths match one WebSocket update and a pipeline of sixteen 71-byte Redis replies.

The [x64 memory-slice listing](../benchmarks/results/write-range/x64/memory-jit.txt) calls `PendingWrite.Set`, which checks for a memory manager and calls `MemoryMarshal.TryGetArray`. The [array listing](../benchmarks/results/write-range/x64/array-jit.txt) calls `CheckRange` and stores the reference directly. Both call the same drain helper. These full-optimization JIT listings were captured in separate diagnostic runs with addresses removed. They explain the operations removed in this build. Native AOT uses its own code generator settings.

## What changes over TCP?

Both Native AOT servers use Server GC, reply reuse, a timing wheel and level-triggered epoll with ready batch completion. The [driver](../scripts/receive-lab.sh) builds the same runtime source twice. Only the [matched protocol adapter](../benchmarks/Rill.Benchmarks/MatchedProtocol.cs) changes. The baseline wraps the range in a memory slice and the candidate uses the new overload. Both builds, C++ and Tokio call the same compiled wire protocol for all three workloads.

Each of four logical CPUs runs a pinned worker and a pinned sender under Linux SCHED_BATCH. This allows locality and contention within each pair. The [disjoint client study](arrivals.md) uses a different worker count, order and CPU layout. Compare the two builds within one rotation. Each table shows medians over four trials per workload. The HTTP responses use ordinary sends. The Redis driver verifies pipelines of 16 GETs. The WebSocket client checks 4,096 connections, including four idle expirations.

### x64, AMD EPYC 9V74

[Results](../benchmarks/results/write-range/tcp-x64/summary.md) · [Raw data](../benchmarks/results/write-range/tcp-x64)

| Median of four trials | Baseline | Candidate | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 116.11 | 115.36 | 126.01 | 126.93 |
| Redis M GET/s | 9.64 | 9.68 | 9.48 | 10.21 |
| WebSocket k/s | 594.58 | 576.22 | 578.06 | 592.92 |
| Server µs/update | 2.90 | 2.97 | 3.13 | 2.82 |
| User µs/update | 0.50 | 0.52 | 0.90 | 0.34 |
| Kernel µs/update | 2.42 | 2.44 | 2.25 | 2.50 |
| Client µs/update | 3.82 | 3.97 | 3.78 | 3.92 |
| Send p99 µs | 232 | 245 | 236 | 220 |
| Scheduled p99 ms at 300K/s | 7.747 | 5.408 | 10.122 | 19.854 |
| Idle RSS MiB at 4,096 | 4.53 | 4.58 | 8.40 | 5.19 |

The array path won one of four WebSocket throughput pairs and two of four CPU pairs. No build met the 500 µs scheduled p99 target at 300K arrivals/s on this VM. The raw runs show substantial variation in HTTP throughput and guest steal. The change does not establish an x64 TCP win.

All 80 trials completed. An edit to historical layout selection interrupted the shell driver after the trial loop. The separate allocation check ran afterward against the recorded client binary. The checked reports use the original complete trial records.

### Arm64, Neoverse V3

[Results](../benchmarks/results/write-range/tcp-arm64/summary.md) · [Raw data](../benchmarks/results/write-range/tcp-arm64) · [Run](https://github.com/davidfowl/rill/actions/runs/52178277562)

| Median of four trials | Baseline | Candidate | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 139.65 | 139.33 | 139.56 | 139.44 |
| Redis M GET/s | 8.58 | 8.64 | 8.66 | 8.90 |
| WebSocket k/s | 604.79 | 609.17 | 597.33 | 632.63 |
| Server µs/update | 3.11 | 3.08 | 3.15 | 2.84 |
| User µs/update | 0.46 | 0.44 | 0.59 | 0.25 |
| Kernel µs/update | 2.66 | 2.64 | 2.57 | 2.59 |
| Client µs/update | 3.48 | 3.47 | 3.53 | 3.47 |
| Send p99 µs | 116 | 113 | 116 | 109 |
| Scheduled p99 ms at 300K/s | 0.363 | 0.257 | 0.259 | 0.254 |
| Idle RSS MiB at 4,096 | 5.42 | 5.42 | 9.14 | 6.78 |

Here the array path delivered 0.35–1.20% more WebSocket updates per second and used 0.74–1.39% less CPU per update in all four pairs. It also met the 500 µs scheduled p99 target in four of four rounds. C++ led the WebSocket and Redis throughput medians and used less CPU per update. The HTTP medians for all four builds are within 0.3% of one another. The paired tests do not isolate why the two machines differed.

A [separate x64 Native AOT probe](../benchmarks/results/write-range/workers-x64/allocations.csv) ran both the sample protocols and the matched adapter against eight warmed connections. All 36 worker intervals recorded zero managed bytes across the three workloads. Each deliberate allocation registered 4,120 bytes. The probe covers the measured application threads and interval. It says nothing about startup or kernel buffers.

## Reproduce

Use a Linux checkout with full history, the [matched prerequisites](../benchmarks/peers/README.md), `nettle-dev` and at least 4,200 open descriptors per process. Both TCP rotations and both range benchmarks used [the same revision](https://github.com/davidfowl/rill/commit/bf6683c3f658d77adc56f6f4f36fc75f55159ae7). The **Matched transport comparison** workflow accepts layout `write` and handshake `nettle`. The cost driver uses the committed version of the files. Run the TCP comparison from a clean checkout so its two builds see identical runtime sources.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
bash scripts/compare-write-range.sh
LAYOUT=write bash scripts/receive-lab.sh
MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh
```
