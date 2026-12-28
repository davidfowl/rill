# Where WebSocket connection ownership helps

**Matching each sender to its worker lowered Rill server CPU cost in 25 of 27 pairs.** Dispatch-to-verification p99 improved in 27 pairs and scheduled p99 in 26. None of the 162 runs across three servers met the throughput, server CPU and scheduled p99 requirements together. The sender placement is an experiment. The default scheduler stays unchanged.

[Local EPYC](../benchmarks/results/ownership/epyc/summary.md) · [Hosted EPYC](../benchmarks/results/ownership/x64/summary.md) · [Arm64](../benchmarks/results/ownership/arm64/summary.md) · [Source revision](https://github.com/davidfowl/rill/commit/f71afa43660a823e60ff9755a5b6f6ee88466252)

## What changed between runs?

The [follow-up](reserve.md) measures each sender separately and tests whether pooling whole groups can reduce dispatch delay.

The [driver](../scripts/compare-verification.sh) starts one server process with four workers and one client process with four senders. Both run under Linux SCHED_BATCH. Each of four logical CPUs hosts a pinned sender and a pinned worker. The same application protocol, processor assignments, worker counts and rate schedule are used in both configurations.

* **Paired** assigns sender *i* the shuffled connections admitted by worker *i*. The matching sender and worker share a CPU.
* **Shuffle** partitions one global permutation among the senders. A sender can target any worker. Multiple senders can contribute to one worker's backlog.

```mermaid
flowchart LR
  subgraph Paired
    P[Sender 0] --> W[Worker 0]
    Q[Sender 1] --> X[Worker 1]
  end
  subgraph Shuffle
    A[Sender 0] --> C[Worker 0]
    A --> D[Worker 1]
    B[Sender 1] --> C
    B --> D
  end
```

The diagram shows two of four CPU pairs. Rill, [Tokio](../benchmarks/peers/tokio/src/placement.rs) and [C++ epoll](../benchmarks/peers/cpp/peer.cc) all use one listener and round-robin placement for this control. The other three peers in the [six-server study](verification.md) lack equivalent ownership and pinning controls in this harness. Each host ran 54 trials, three per cell, rotating the servers and rate steps. The benchmark uses the same shared parser and handshake library for every server. Rill used speed-optimized Native AOT, Server GC, worker reply reuse, the hierarchical wheel and ready batch completion.

Each trial begins with 4,096 upgraded sessions. The sender warms up for two seconds, including a 125 ms paced primer. During measurement each sender takes every fourth arrival, has room for 16 outstanding requests across different connections and replenishes one position at a time. Four silent sessions must expire and the other 4,092 must progress. Every scheduled request keeps its own deadline. All arrivals are checked through the final drain. Only replies verified within four seconds count toward the reported rate. Each host verified 70.2 million scheduled updates.

This arrangement measures how well a particular worker placement serves its clients. It does not independently measure server capacity. The sender and its worker compete for execution time, and a delayed sender cannot transfer an earlier arrival to a different lane. A production service receiving packets from a remote host has a different CPU and network path.

## A 360K/s offer

Medians across three runs on each host. The comparison pairs runs by host, rate, server and round. Pairing and shuffling also change which streams compete with each other, so the locality effect includes any change in queueing.

| Rill host | Order | Verified k/s | Server µs/update | Client µs/update | Send p99 | Scheduled p99 |
|---|---|---:|---:|---:|---:|---:|
| [EPYC 9V74](../benchmarks/results/ownership/epyc/pressure.csv) | Shuffle | 323.680 | 4.87 | 6.63 | 546 µs | 808.90 ms |
| EPYC 9V74 | Paired | 359.842 | 3.53 | 7.33 | 309 µs | 28.56 ms |
| [EPYC 9V45](../benchmarks/results/ownership/x64/pressure.csv) | Shuffle | 244.058 | 7.22 | 8.97 | 432 µs | 1,923.20 ms |
| EPYC 9V45 | Paired | 238.169 | 7.15 | 9.41 | 316 µs | 1,958.30 ms |
| [Neoverse N2](../benchmarks/results/ownership/arm64/pressure.csv) | Shuffle | 228.679 | 6.90 | 10.38 | 398 µs | 2,286.10 ms |
| Neoverse N2 | Paired | 266.476 | 5.70 | 9.26 | 275 µs | 1,403.90 ms |

On the 9V74 the paired sender spent more CPU per update. It spins when early and can spend less time spinning when it falls behind. In the three paired trials 89.4–97.8% of the late replies were already at least 500 µs late when encoding began. The raw timing counters cover every update. The slowest run also recorded 391 ms of cgroup throttling and 3.43% guest steal time. The counters do not identify which stall delayed which request.

At 315K/s on that host, paired Rill achieved 314.981K verified/s with 3.67 µs server CPU and 26.34 ms scheduled p99. At the 300K/s control the scheduled p99 was still 13.58 ms. The [earlier 300K/s Neoverse V3 result](waitbatch.md) used a different host and warm-up. The [new Arm64 job](https://github.com/davidfowl/rill/actions/runs/52199035712/job/161416282696) received a Neoverse N2. It cannot establish whether the V3 would sustain the higher rate. The [hosted x64 job](https://github.com/davidfowl/rill/actions/runs/52199035712/job/161416283023) ran on two physical cores with SMT.

### Same placement, different servers

| Paired at 360K/s | Rill verified k/s | Tokio verified k/s | C++ verified k/s | Rill CPU µs | Tokio CPU µs | C++ CPU µs |
|---|---:|---:|---:|---:|---:|---:|
| 9V74 | 359.842 | 359.755 | 359.983 | 3.53 | 4.02 | 3.42 |
| 9V45 | 238.169 | 226.511 | 242.841 | 7.15 | 7.74 | 6.95 |
| N2 | 266.476 | 256.438 | 263.693 | 5.70 | 6.08 | 5.62 |

Rill used less median server CPU than Tokio and more than C++ epoll on all three hosts. The 9V74 rates are too close to the offered ceiling to rank saturated capacity. The [9V74 results](../benchmarks/results/ownership/epyc/summary.md) also show a worse median scheduled p99 for Rill than either peer. Future tests need a client with a separate CPU budget and per-lane dispatch timestamps to distinguish a worker shortage from a sender that lost its turn.

## Reproduce

Build the [matched hosts and optimized Rill binary](verification.md#reproduce). Run `bash scripts/compare-verification.sh ownership` on a Linux host with four logical CPUs. The WebSocket arrival schedules workflow offers the same `ownership` study. [The report](../scripts/verification-report.mjs) validates the fixed schedule, actual update counts, state progress, timer expirations, throughput and CPU arithmetic in each row.
