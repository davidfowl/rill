# Where scheduled WebSocket work waits

[Six transports on x64](../benchmarks/results/rates/x64/summary.md) · [Six on Arm64](../benchmarks/results/rates/arm64/summary.md) · [Paired Arm64](../benchmarks/results/rates/paired-arm64/summary.md) · [FIFO study](fifo.md)

The [follow-up](verification.md) separates the writer and verifier on different CPUs and timestamps each completed client write.

**The V3 client and Rill sustained a 360K/s offer together but missed the latency target in all three attempts.** At 300K/s they met the scheduled p99 target in two of three instrumented trials and missed the server CPU target in all three. Waiting for earlier replies still gates subsequent sends. Proving independent client capacity will require separating dispatch from reply collection while preserving deadlines, bounded in-flight work and state verification.

## Which clock?

```mermaid
flowchart LR
    A[Arrival due] -->|Waiting to start| B[Begin encoding]
    B --> C[Mask and send]
    C --> D[Service update]
    D --> E[Check reply]
    B -->|In flight| E
```

Each client owes four seconds of arrivals. It continues past the deadline to verify every outstanding reply. Each quarter second the [diagnostic client](../benchmarks/Rill.Benchmarks/PaceTimeline.cs) counts starts and verified replies strictly before that boundary. The difference between arrivals due and starts is the amount waiting to start. The difference between starts and replies is work in flight, including encoding, server work and replies waiting for the client to read them.

A 500 µs backlog at 300K/s means 150 updates waiting to start. The entire in-flight limit is 32. A stall at the head of a sender's FIFO can delay future dispatches even when later replies are already available on other sockets. The backlog locates the delay in the request's lifetime. It cannot by itself establish which process or kernel operation caused it. The 16 samples can also miss short pauses. The histogram includes every update.

## One change to warm-up

The default [client](../benchmarks/Rill.Benchmarks/RefreshLab.cs) warms up with no rate limit. With `RILL_WS_PACED_WARMUP=1`, it reserves the last 125 ms of the nominal two seconds for the actual pacing path. At 300K/s the senders must verify 37,500 primer replies before starting the clock. They keep the connections, sequence numbers and running sums, clear the measurement counters and restart the arrival ordinals. The barrier waits for the primer to drain even if it runs long.

Each rate starts fresh processes and 4,096 connections. Four go quiet and must expire after three seconds. All 4,092 active sessions must progress. The workload checks masked frames, sequence numbers, signed totals, final state and closure. All servers share the same wire implementation and use Nettle during upgrade. Rill uses speed-optimized Native AOT, Server GC, the hierarchical wheel, reply reuse and ready batch completion. The [read watch](readwait.md) and [Linux admission](native-pollers.md) changes postdate these builds.

## Separate client and server CPU pairs

Two pinned senders share arrival ordinals. They visit shuffled sockets in separate partitions and claim eight positions per refill after the initial 16. Two workers share the other CPU pair under Linux SCHED_OTHER. Waiting for the last target of a full refill adds 23.3 µs to its first arrival at 300K/s. Each update keeps its own deadline. Both senders spin while waiting for work to become due. CPU consumption includes that cost.

The two six-server sweeps and the three-server paired sweep verified 324 million measured replies in 315 trials. The tables below give medians from three fresh processes per configuration. Verified k/s counts replies checked before the four-second cutoff. CPU includes the drain. The offer is 300K/s except in the last column. Compare servers **within the same table**. The guest models, kernels and CPU sharing differ.

### Arm64, Neoverse V3

[Run](https://github.com/davidfowl/rill/actions/runs/52186022233/job/161374430862) · [Manifest](../benchmarks/results/rates/arm64/manifest.txt) · [Trials](../benchmarks/results/rates/arm64/pressure.csv) · [Timelines](../benchmarks/results/rates/arm64/timeline.csv)

| Server | Verified k/s | Client cores | Server cores | Server µs/update | Dispatch p99 µs | From encoding p99 µs | Scheduled p99 µs | At 360K, verified k/s |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 299.993 | 1.99 | 1.39 | 4.64 | 409 | 90 | 485 | 359.992 |
| C++ epoll | 299.993 | 1.99 | 1.34 | 4.47 | 90 | 86 | 159 | 359.992 |
| Tokio | 299.993 | 1.99 | 1.68 | 5.60 | 286 | 86 | 372 | 359.992 |
| libuv | 299.993 | 1.99 | 1.39 | 4.64 | 132 | 87 | 205 | 359.992 |
| Netty | 299.993 | 1.83 | 1.64 | 5.47 | 12434 | 148 | 12518 | 329.873 |
| Kestrel | 223.425 | 1.04 | 1.99 | 8.89 | 1338500 | 194 | 1338600 | 224.394 |

Rill used 4.64 µs of server CPU per update, below Tokio's 5.60 and above C++ epoll's 4.47. Its three scheduled p99 values were 8,882, 388 and 485 µs. The first run missed the target despite having at most seven updates waiting to start at any of the sampled boundaries. In that run 55,359 of 57,119 updates over budget were already 500 µs late when encoding started. Short stalls and the recovery between samples matter.

The 360K/s offer tested 20% reserve. Rill checked at least 359,960 updates/s by the cutoff in every trial. Scheduled p99 was 1,078, 671 and 1,376 µs. At this rate the median server CPU cost was 4.47 µs per update. Throughput, CPU and latency must hold in the same run to meet the goal.

### x64, AMD EPYC 9V74

[Manifest](../benchmarks/results/rates/x64/manifest.txt) · [Trials](../benchmarks/results/rates/x64/pressure.csv) · [Timelines](../benchmarks/results/rates/x64/timeline.csv)

| Server | Verified k/s | Client cores | Server cores | Server µs/update | Dispatch p99 µs | From encoding p99 µs | Scheduled p99 µs | At 360K, verified k/s |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 298.624 | 1.90 | 1.21 | 4.03 | 53558 | 217 | 53638 | 320.121 |
| C++ epoll | 299.327 | 1.90 | 1.21 | 4.03 | 43231 | 207 | 43314 | 332.257 |
| Tokio | 299.928 | 1.83 | 1.58 | 5.28 | 19566 | 177 | 19651 | 328.621 |
| libuv | 298.294 | 1.80 | 1.44 | 4.96 | 76314 | 235 | 76393 | 334.622 |
| Netty | 246.200 | 1.43 | 1.65 | 6.77 | 884200 | 307 | 884300 | 239.511 |
| Kestrel | 145.233 | 1.23 | 1.81 | 12.29 | 4120600 | 448 | 4120700 | 158.592 |

This VM exposed five logical CPUs under a four-CPU quota. The experiment used the first four. All 54 runs at 300K/s, including the controls, missed the 500 µs p99 budget **before encoding began**. The guest reported between 1.90% and 1.94% steal time during Rill's three instrumented 300K/s trials. That is a host-level signal, with no per-stall attribution. At 360K/s Rill checked between 296.426K and 346.575K replies/s in the window. This machine did not establish consistent throughput reserve.

### Did priming remove the delay?

For each trial we take the largest first-dispatch delay across senders, including the initial batch wait. The table gives the median of that statistic and the median scheduled p99. Plain runs warm the pacing path with timeline code compiled out. The other two runs use the diagnostic build.

| Rill at 300K/s | First delay unpaced warm-up µs | First delay paced warm-up µs | Scheduled p99 unpaced warm-up µs | Scheduled p99 paced warm-up µs | Plain p99 µs |
|---|---:|---:|---:|---:|---:|
| V3 | 646.0 | 262.9 | 397 | 485 | 471 |
| EPYC | 1,134.1 | 582.8 | 54,429 | 53,638 | 70,725 |
| Paired N2 | 867.7 | 664.8 | 1,407,300 | 1,340,700 | 1,602,100 |

The first group started sooner on all three hosts. The effect on the tail varied. Keep priming and the timeline opt-in. In particular, the V3 plain trials gave 318, 471 and 513 µs scheduled p99 at 300K/s. Both builds crossed the budget at least once.

## Four paired CPUs on Arm64

[Run](https://github.com/davidfowl/rill/actions/runs/52186022233/job/161374431221) · [Manifest](../benchmarks/results/rates/paired-arm64/manifest.txt) · [Trials](../benchmarks/results/rates/paired-arm64/pressure.csv) · [Timelines](../benchmarks/results/rates/paired-arm64/timeline.csv)

On a separate Neoverse N2 guest, each of four pinned senders shared a CPU with one worker under SCHED_BATCH. A sender visited its worker's connections, took every fourth arrival and refilled one of eight slots at a time. This changes the placement, scheduling policy, worker count, socket order and refill behavior together. Compare transports within a layout.

| Rill offer k/s | Verified by 4 s, k/s | Dispatch p99 µs | From encoding p99 µs | Scheduled p99 µs | Samples behind by ≥500 µs | Passes |
|---:|---:|---:|---:|---:|---:|---:|
| 120 | 119.993 | 65 | 285 | 330 | 0/16 | 3/3 |
| 180 | 179.992 | 5,345 | 203 | 5,519 | 1/16 | 0/3 |
| 240 | 221.357 | 324,600 | 173 | 324,800 | 16/16 | 0/3 |
| 300 | 226.243 | 1,340,600 | 168 | 1,340,700 | 16/16 | 0/3 |
| 360 | 221.391 | 2,601,300 | 174 | 2,601,400 | 16/16 | 0/3 |

At 180K/s, all three trials recovered within the four-second window. Median waiting fell from a sampled peak of 758 to three at the cutoff. Each still missed the p99 budget. At 300K/s the median was already 20,918 updates behind at 250 ms. By the end 294,995 were waiting and 32 were in flight. C++ epoll verified 229.718K/s by the cutoff, Rill 226.243K/s and Tokio 222.300K/s. All three missed the throughput and latency targets.

## Reproduce

Use the [measured revision](https://github.com/davidfowl/rill/commit/ad150d0e099c6f17a07014289cc0e0a67e2a7bb3) and [matched build instructions](../benchmarks/peers/README.md). The [manual workflow](../.github/workflows/arrivals.yml) offers `rates` and `rates-paired`. Use four distinct logical CPUs, at least 4,200 descriptors per process and the same placement for all comparisons. After building the matched Nettle peers and speed-optimized Rill binary as in the workflow, run `bash scripts/compare-rates.sh rates` or substitute `rates-paired`.

The [report generator](../scripts/rate-report.mjs) checks coverage, warm-up counts, CPU accounting, clock bounds, per-session progress, monotonic samples, FIFO bounds and agreement with the final cutoff. Rebuild with `node scripts/rate-report.mjs benchmarks/results/rates/x64`, substituting `arm64` or `paired-arm64` for the other runs. The [uneven partition test](../tests/timeline.mjs) also exercises partial refills and primer reset.
