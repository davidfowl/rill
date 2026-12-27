# Why did a 1 MiB response need five sends?

In the [first five-runtime comparison](benchmarks.md#runtime-comparison), Rill 0.4 delivered 50.50 Gbit/s against Tokio's 70.17. The interesting question was why Rill needed 332 µs of server CPU per download when Tokio used 237 µs. The same comparison put the two cache implementations much closer together. We kept those measurements and tested two explanations independently, the size of a scheduling turn and the cost of copying a reused response.

## Follow the evidence

1. **JIT dispatch.** In the [Redis disassembly](../benchmarks/results/inline/jit.txt), the optimized object adapter has indirect callback calls. The generic struct version calls the parser directly. Tiered compilation can also specialize the object path and leave guarded fallbacks. A call site in a listing does not say how often it ran.
2. **Managed execution.** A four-second [EventPipe sample](../benchmarks/results/profile/rill-http-top.txt) put the specialized service loop in 28.68% of sampled stacks. Other stacks include the sleeping control thread and poll waits. This percentage covers thread samples, including blocked threads. It cannot assign CPU cost to a particular line.
3. **CPU accounting.** Three one-second [System.Runtime intervals](../benchmarks/results/profile/counters.csv) showed 91.5% of HTTP process CPU time in the kernel and 89.2% on the cache workload. Neither window recorded a GC collection or pause. This made I/O a higher priority than further dispatch changes.
4. **System calls.** [strace counts](../benchmarks/results/profile/syscalls.csv) showed 35,124 sends for 7,032 receives on Rill and 12,610 for 12,618 on Tokio. Cache pipelines took roughly one send per receive on both. Those ratios describe this traffic. TCP preserves a byte stream and may split or combine messages.

## Account for every byte

A 41-byte request, 84 bytes of headers and a 1,048,576-byte body total **1,048,701 bytes**. Balanced charges reads and writes to the same budget. At fewer than eight queued peers on a worker, a turn gets four quanta. With a 64 KiB quantum, four full turns leave exactly **125 bytes**.

```mermaid
flowchart LR
    A["Read 41 B<br/>Send 262,103 B"] --> B["Send 256 KiB"]
    B --> C["Send 256 KiB"]
    C --> D["Send 256 KiB"]
    D --> E["Send 125 B"]
    F["512 KiB quantum<br/>2 MiB budget"] --> G["Read request and send<br/>the whole response in one turn"]
```

This is the best case for an immediately writable socket. The worker rejoins the FIFO after each exhausted turn. With a 512 KiB quantum, the [service loop](../src/Rill/Transport.cs) can attempt the entire response in one send. We observed 12,533 sends for 12,541 receives in that configuration. Large turns also delay the next ready connection. A faster download can make a tiny request slower.

## Separate copying from scheduling

We ran both ordinary buffers and [shared snapshots](protocol.md#sending-one-snapshot-to-many-connections) at both budgets. The [Tokio server](../benchmarks/peers/tokio/src/main.rs) has the same two storage choices. Its shared variant uses Tokio writable readiness with a nonblocking sendfile call and an explicit offset. Preparing the fixture, allocating the memory file and filling it happen outside the timed loop. The snapshot costs kernel pages and a descriptor. RSS alone understates that cost. An arbitrary dynamic response would not get this reuse.

The [Tier 1 listing](../benchmarks/results/profile/jit.txt) includes a direct call to the concrete protocol and a sendfile call in the service loop. The array branch is still present. The matching trace recorded 48,656 sendfile calls and no sendto calls across 9,736 receives. Sharing changed the transfer mechanism while leaving the default budget intact.

Eight HTTP clients continuously request and verify a 1 MiB body. In the mixed trial four additional clients share the listener. Each schedules a two-byte probe every 4 ms, staggered to offer 1,000 probes per second. A late client keeps its original schedule. Scheduled latency includes backlog and client wake-up delay. RTT starts immediately before sending. Check both before blaming the server for a long tail.

## HTTP throughput and latency under contention

The table compares ordinary buffers with shared snapshots. Rill uses a 64 KiB quantum by default and 512 KiB for the larger turns. The first two measurements cover downloads alone. The last two cover downloads and scheduled probes on the same listener. Each cell is the median of four trials with two workers. Rill uses Server GC.

| HTTP path | Downloads alone, Gbit/s ↑ | CPU µs/download ↓ | Mixed load, Gbit/s ↑ | Small request p99, ms ↓ |
|---|---:|---:|---:|---:|
| Rill · default | 51.65 | 321 | 52.26 | 6.43 |
| Rill · larger turns | **73.03** | **227** | 72.27 | 15.78 |
| Rill · shared, default turns | 68.61 | 243 | 71.96 | **3.83** |
| Rill · shared, larger turns | 62.98 | 264 | 67.44 | 7.52 |
| Tokio · buffer | 68.13 | 243 | **72.80** | 32.50 |
| Tokio · shared | 59.00 | 282 | 59.58 | 4.51 |

Larger turns raised Rill's median download throughput by **41%** and cut server CPU time per download by **29%**. With competing traffic, scheduled probe p99 rose from 6.43 ms to 15.78 ms. For this reusable object, shared snapshots with the default budget delivered 71.96 Gbit/s under mixed load with a probe p99 of 3.83 ms. Rill keeps the smaller default so a busy connection gives other work a turn sooner.

With ordinary buffers, Rill's throughput with larger turns ranged from 66 to 82 Gbit/s. This overlaps Tokio's range of 58 to 77 Gbit/s. Median process RSS at the end of the download trials was 34.20 MiB for Rill with larger turns and 2.71 MiB for Tokio with ordinary buffers.

[Read the four-round tables, ranges and latency tails](../benchmarks/results/paths/summary.md). The cache and WebSocket controls also include a separately built 0.4 server. These are short loopback trials on a shared four-CPU allocation with AMD EPYC 9V74 processors, Linux x64 and .NET 10.0.16. Rates are application payload throughput. They do not predict NIC performance, TLS overhead or sustained capacity on a dedicated host.

## Did the extra write representation slow the cache?

The first four trials gave Rill 0.5 a median of 3.47 million GET/s against 3.81 million for the 0.4 control. We repeated the comparison without the HTTP and Tokio runs in between. In [six alternating pairs](../benchmarks/results/paths/cache-recheck.csv), with four measured seconds per trial, the order reversed. Rill 0.5 led in five pairs. The median was 3.59 million GET/s versus 3.45 million. Server CPU time per GET was 0.516 µs versus 0.539 µs, and pipeline p99 was 279 µs versus 323 µs. One pipeline exceeded 50 ms on 0.5 and none did on 0.4.

The ranges overlap and the two studies disagree on the direction. These trials cannot establish a small improvement or rule out a regression. Keep the cache workload as a control whenever the shared transport changes.

## Repeat the experiment

Install the [peer prerequisites](../benchmarks/peers/README.md). On Linux x64 with memfd support, from the repository root run the following commands. The optional worktree allows the Redis and WebSocket comparisons against the previous version. Omit the path argument to skip that control.

```sh
bash scripts/build-peers.sh
git worktree add --detach ../rill-04 4d2eb79
dotnet build ../rill-04/Rill.slnx -c Release
bash scripts/compare-paths.sh ../rill-04
node scripts/path-report.mjs artifacts/paths 4
bash scripts/recheck.sh ../rill-04
```

The script rotates launch order, starts a fresh server for each trial and requests Server GC for Rill. It checks responses, per-client progress and scheduled counts. Four rounds cover four starting positions out of six. Use `ROUNDS=6` for a full rotation. The report computes medians of trial values, including per-trial percentiles. It sums late responses. Keep raw rows to inspect outliers.

Separately, install strace, procps, dotnet-trace and dotnet-counters. The original diagnostics used strace 6.13 and the .NET diagnostics tools 9.0.661903. The host must permit attaching to the local server process.

```sh
dotnet tool install --global dotnet-trace --version 9.0.661903
dotnet tool install --global dotnet-counters --version 9.0.661903
bash scripts/profile.sh
```

The [script](../scripts/profile.sh) records thread lists, counters, sampled stacks, JIT listings and syscall counts under `artifacts/profiles`. For just the new shared path use `bash scripts/profile.sh shared`. The server and client run in separate processes. Diagnostic sessions perturb throughput, so their timing rows are excluded. Raw traces stay local.
