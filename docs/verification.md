# Can a dedicated WebSocket writer sustain the offer?

**One writer ran out of capacity before 300K updates/s on all three machines.** Two senders doing their own verification performed better. The two-sender trials also missed the combined throughput, CPU and scheduled latency target. Keep the split mode as a diagnostic. These runs establish a limit of this client and loopback setup. They leave independent client headroom at 360K/s unproven.

[EPYC](../benchmarks/results/verification/epyc/summary.md) · [Xeon](../benchmarks/results/verification/x64/summary.md) · [Neoverse N2](../benchmarks/results/verification/arm64/summary.md) · [Placement follow-up](ownership.md)

## What the client measures

The [earlier rate sweep](rates.md) separated delay before dispatch from the time between starting a send and checking its reply. That still left a question. Was the sender waiting for a previous reply, or did writing the next update itself take too long?

The new [split diagnostic](../benchmarks/Rill.Benchmarks/SplitSender.cs) spends the same two client CPUs differently. One thread encodes, masks and sends. The other verifies the sequence and running total in order. They share a 256-slot ring. Each slot remains occupied until its reply has been checked. Both threads use a fresh CPU clock sample at the beginning and end of measurement. Every update also has four wall-clock timestamps.

```mermaid
sequenceDiagram
    participant W as Writer
    participant Q as Bounded FIFO
    participant S as TCP server
    participant V as Verifier
    W->>W: Arrival due
    W->>Q: Wait only if full
    W->>W: Start encoding
    W->>S: Mask and send 22 bytes
    W->>Q: Publish slot after write returns
    Q->>V: Read timestamps and socket
    S-->>V: 18-byte reply
    V->>V: Verify sequence and sum
    V->>Q: Release one slot
```

* **Dispatch delay** starts at the original arrival deadline and ends just before encoding. A writer that falls behind keeps every deadline.
* **Write time** includes encoding, mask generation, the TCP write and descheduling during that interval. A write return means the local TCP stack accepted the request. It gives no timestamp for the server's handling of it.
* **Scheduled latency** runs from the original deadline through client verification, including any wait to publish, read or resume a thread. Replies can already be waiting when the verifier sees the slot. The post-write interval cannot be used to infer server service time.
* **Credit wait** is the time the writer spends waiting for a full ring to make space. The reader can affect dispatch via CPU and kernel costs even with no credit waits. The [TLA+ model](../model/README.md#when-can-the-next-update-reuse-a-socket) checks slot lifetime and final publication.

The standard diagnostic publishes after each write. One control exposes 16 slots at a time, including a final short group. This changes when the verifier can start. It preserves individual write deadlines. The timing instrumentation is confined to the split client.

## Workload and accounting

[Source revision](https://github.com/davidfowl/rill/commit/16bed54c5deaec70d1626ff39d8faa8a59a2bcd7) · [Driver](../scripts/compare-verification.sh) · [Report checks](../scripts/verification-report.mjs)

Each host used Linux loopback with two pinned client CPUs and a separate pair for the server under SCHED_OTHER. Each process started fresh with 4,096 WebSockets, a deterministic shuffle, a two-second warm-up including a 125 ms paced primer, then four seconds of arrivals. Four connections had to expire after three seconds. Every other connection had to make progress, pass a final state check and close. Rill used speed-optimized Native AOT, Server GC, ready batch completion, output reuse and the hierarchical timing wheel. All peers shared the compiled benchmark protocol with Nettle for the upgrade. The [C# sample parser](websocket.md) is measured separately.

Every rate in the tables counts only replies verified by the four-second cutoff. Both CPU cost and latency include the final drain. Each host ran 78 trials and verified 100,080,000 scheduled updates. Results are medians of three runs. Only compare servers within the same host and configuration. The [epoll change](waitbatch.md) came after this study.

## One writer at a 300K/s offer

Each run owes 1.2 million updates. With one writer the interval available for each is 3.33 µs. The writer's encode-and-write interval alone exceeded that budget across all nine Rill trials. The percentages below use the full elapsed time through the drain, computed per run before taking the median.

| Host | Rill verified k/s | Write µs/update | Time in encode and write | Waiting for ring space | Server CPU µs/update |
|---|---:|---:|---:|---:|---:|
| [EPYC 9V74](../benchmarks/results/verification/epyc/split.csv) | 166.153 | 5.74 | 95.83% | 2.59% | 7.49 |
| [Xeon 6973P-C](../benchmarks/results/verification/x64/split.csv) | 113.665 | 8.69 | 98.85% | 0.09% | 9.23 |
| [Neoverse N2](../benchmarks/results/verification/arm64/split.csv) | 109.753 | 8.96 | 98.09% | 0.11% | 12.02 |

The same test with Tokio and C++ epoll never exceeded 229K verified/s by cutoff. A larger queue can remove only the explicit wait for credit without changing the rest of the system. Contention on a TCP socket, wake-ups of the receiving threads, the runtime, mask preparation and interruptions all affect the measured write interval. The clocks alone cannot assign a cause within it.

Delaying publication to groups of 16 reduced Rill server CPU to 6.22, 7.58 and 9.77 µs respectively. The verifier spent more CPU spinning and throughput fell on two hosts. This illustrates why client behavior matters even when reporting only server CPU.

## Two senders at 315K/s

The [batch policy](arrivals.md) keeps a 16-position window and verifies eight FIFO positions before refilling. [Elastic verification](fifo.md) probes without blocking and lets the window grow to 256 positions if replies are late. Both assign groups of eight arrival ordinals after the initial fill. Both include arrival delay in scheduled p99.

| Rill | Batch verified k/s | Elastic verified k/s | Batch scheduled p99 | Elastic scheduled p99 | Elastic server µs/update |
|---|---:|---:|---:|---:|---:|
| [EPYC](../benchmarks/results/verification/epyc/pressure.csv) | 264.320 | 297.308 | 822.0 ms | 282.4 ms | 5.40 |
| [Xeon](../benchmarks/results/verification/x64/pressure.csv) | 314.992 | 314.992 | 56.179 ms | 12.603 ms | 5.70 |
| [N2](../benchmarks/results/verification/arm64/pressure.csv) | 207.227 | 212.854 | 2,048.7 ms | 1,874.2 ms | 7.64 |

The larger window reduced scheduled p99 on every host. Time from dispatch to verification rose on all three. On the Xeon it rose from 114 to 848 µs. On EPYC it rose from 256 to 2,588 µs. The 360K/s reserve runs delivered 300.943K/s on EPYC, 299.485K/s on Xeon and 216.317K/s on N2. All missed the scheduled latency budget.

### Where the six servers ranked

These are verified k/s under the same 315K/s batch schedule. An offer caps the rate, so nearly equal results at the ceiling cannot establish a winner at saturation.

| Host | Rill | C++ epoll | Tokio | libuv | Netty | Kestrel |
|---|---:|---:|---:|---:|---:|---:|
| EPYC | 264.320 | 283.667 | 260.344 | 274.188 | 217.514 | 132.750 |
| [Xeon job](https://github.com/davidfowl/rill/actions/runs/52197296538/job/161410640708) | 314.992 | 311.817 | 266.469 | 304.675 | 247.774 | 174.705 |
| [N2 job](https://github.com/davidfowl/rill/actions/runs/52197296538/job/161410640372) | 207.227 | 212.139 | 208.906 | 218.939 | 147.432 | 116.340 |

The Xeon paired two SMT threads on one physical core for the client and another pair on a second core for the server. EPYC exposed five CPUs with a four-CPU quota. N2 exposed four cores. Each manifest records the topology visible inside the guest. Cross-host differences can be much larger than the effect of the verification policy.

## Reproduce

Use a four-CPU Linux machine with the [matched build prerequisites](native.md). The WebSocket arrival schedules workflow also exposes the `verification` study on x64 and Arm64.

```sh
MATCH_HANDSHAKE=nettle MATCH_SHARED=1 bash scripts/build-matched.sh
rid=linux-x64
if [[ $(uname -m) == aarch64 ]]; then rid=linux-arm64; fi
dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  -p:DefineConstants=RILL_REUSE_OUTPUT --artifacts-path "$PWD/artifacts/aot-build" -o artifacts/peers/aot-speed
RILL_AOT_FINISH_BATCH=1 RILL_TIMERS=HierarchicalWheel node tests/matched.mjs --shared --aot-speed
node tests/split.mjs
bash scripts/compare-verification.sh
```

The script records CPU topology, binaries and tool versions in `manifest.txt`. Match `pressure.csv` to `split.csv` on scenario, profile and run. The latter records wall and thread CPU durations in nanoseconds and percentiles in microseconds. The `low`, `split`, `grouped` and `burst` rows use the dedicated writer. The `batch`, `elastic` and `reserve` rows use two senders. The application still has at most one request in flight per connection.
