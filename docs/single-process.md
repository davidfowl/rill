# One listener, four workers and 4,096 stateful WebSockets

Rill sustained **360K verified updates/s** at saturation on a Linux loopback host with a four-CPU quota. The comparison with Tokio is close. C++ epoll used less CPU and delivered more updates. None of the three implementations demonstrated a 500 µs scheduled p99 at 300K arrivals/s.

[Throughput and latency](../benchmarks/results/locality/single/summary.md) · [Idle memory](../benchmarks/results/locality/resident/summary.md) · [Connection layout](../benchmarks/results/locality/slots/summary.md) · [Client schedules](../benchmarks/results/locality/arrivals/summary.md)

## Controlling socket ownership

The [earlier deployment](locality.md#optimized-comparison-with-sixteen-slots-per-sender) used four independent server processes. Here a single listener assigns accepted sockets round-robin to four event loops. Each server runs the same [compiled WebSocket implementation](../benchmarks/peers/matched/wire.c). All three use TCP_NODELAY, a per-connection 160-byte reply array and a three-second deadline refreshed on complete frames. Each has its own I/O loop, buffer ownership and timer index.

| Server | How the pinned diagnostic runs |
|---|---|
| Rill | Balanced level-triggered epoll, hierarchical wheel, Server GC, speed-optimized Native AOT. A startup callback sets each worker’s CPU. |
| Tokio | [Four current-thread runtimes](../benchmarks/peers/tokio/src/placement.rs) take sockets over bounded channels. The normal peer uses its multi-thread runtime. |
| C++ epoll | [One acceptor](../benchmarks/peers/cpp/placement.hh) distributes descriptor numbers through local datagram sockets. Each loop owns a Seastar timer set. The normal peer uses SO_REUSEPORT. |

The client runs in a separate process. It opens connections serially, verifies the handshake and initial update, then shuffles each worker’s sockets. Sender and worker with the same index share a logical CPU. Each sender keeps up to 16 updates outstanding and verifies replies in send order. The four senders and four workers run under Linux SCHED_BATCH. These are deliberate conditions for studying locality. The [ordinary comparison](../README.md#benchmarks) uses other scheduling policies.

## Saturation and arrival time

Each row is the median of three runs, with fresh processes, two seconds of warm-up and four seconds of measurement. Server order rotates. At saturation one verified reply makes room for another request. The client checks sequence and running total, detects four silent socket expirations, then verifies a final update and close on each survivor. All [trials](../benchmarks/results/locality/single/pressure.csv) are included.

| Server | k updates/s (range) | Server CPU µs/update | User µs | Kernel µs | Client CPU µs/update | Send p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| Rill | 360.3 (309.2–378.3) | 4.65 | 1.02 | 3.63 | 6.37 | 302 |
| Tokio | 353.5 (312.6–353.8) | 4.87 | 1.37 | 3.54 | 6.43 | 264 |
| C++ epoll | 392.3 (331.4–394.1) | 4.02 | 0.46 | 3.56 | 6.16 | 268 |

The ranges overlap. Most of the median CPU difference between Rill and C++ appears in user time. Process CPU includes every thread in the respective process. Kernel time is total minus user. Medians of components may come from different runs.

With 300K scheduled arrivals/s each trial owes exactly 1,200,000 verified replies, including any that finish after four seconds. Rill had a median 83 outstanding or undispatched updates at that point. Starting the clock at dispatch gives 311 µs p99. Starting it at the intended arrival gives **45.190 ms**. The other scheduled p99s were 26.912 ms for Tokio and 31.113 ms for C++.

```mermaid
flowchart LR
    A[Scheduled arrival] -->|Wait for sender, prior replies and CPU| B[Begin encoding]
    B -->|Mask, send, service, receive and check| C[Verified reply]
```

For each update at least 500 µs late end-to-end, the [client](../benchmarks/Rill.Benchmarks/RefreshLab.cs) accumulates both intervals on that same update. Among Rill's late updates, a median **95.34%** were already late at dispatch. The first interval accounted for **98.15%** of their total elapsed time. Waiting for replies in a full window contributes to this interval. The sender also spins until a due time. Rill and the client consumed a combined 3.97 cores at the medians, with 88 ms of cgroup throttling. There is no proof of spare generator capacity here.

## How does pooling arrivals change fairness?

In a [separate rotation](../benchmarks/results/locality/arrivals/pressure.csv), the fixed generator assigns every fourth arrival to each sender. In pooled mode the next available sender atomically claims the next arrival. Each sender still cycles through its own disjoint sockets. Every target timestamp derives from the original schedule. All 1.2 million updates must complete. This changes which session gets the next update, so it is a diagnostic for aggregate arrivals. Use the fixed schedule when individual session rates matter.

| Server | Fixed scheduled p99 ms | Pooled scheduled p99 ms | Pooled range ms | Fixed least/most updates per session | Pooled least/most |
|---|---:|---:|---:|---:|---:|
| Rill | 27.072 | 3.957 | 3.811–67.074 | 99.66% | 96.31% |
| Tokio | 17.788 | 21.493 | 14.164–23.329 | 99.66% | 97.64% |
| C++ epoll | 138.300 | 16.137 | 8.546–17.998 | 99.66% | 97.64% |

Rill’s median fraction at or above 500 µs fell from 18.35% to 6.16%. Its slowest pooled trial was worse than all three fixed ones. The [pooled pilot](../benchmarks/results/locality/arrivals/pilot.csv) had 70.672 ms scheduled p99. The [initial single-process pilot](../benchmarks/results/locality/single/pilot.csv) used the same speed profile through a private asset directory. Both pilots are outside the rotations. Host scheduling, contention and quota varied, and the benchmark still needs a generator with independently verified capacity.

## Slot layout and memory

Round-robin admission puts different workers’ mutable state next to each other in a slot page. The [layout control](../src/Rill/Connections.cs) rotates the free bit mask so each worker starts searching at a different offset. It wraps to any free slot. Page size, worker ownership, slot size, memory limits and dispatch are unchanged. The experiment is compiled only with `RILL_SLOT_STUDY`.

In [four alternating pairs](../benchmarks/results/locality/slots/pressure.csv), grouping was faster in every pair. Median throughput rose from 350.4K to 367.7K updates/s, CPU fell from 4.73 to 4.52 µs/update and p99 rose from 273 to 282 µs. There are no hardware counters here to establish cache-line contention as the cause. The latency tradeoff and small sample favor keeping the normal layout for now.

The [idle sweep](../benchmarks/results/locality/resident/idle.csv) uses the same three server executables as the first comparison. It reads process RSS from Linux smaps after 500 ms at each connection count. With five-minute deadlines, Rill grew from 6.44 MiB at one connection to **8.07 MiB** at 4,096. Tokio grew from 4.29 to 10.80 MiB and C++ from 4.36 to 7.62 MiB. Rill grew by only 419 bytes/session but missed the 7 MiB budget. These totals include shared libraries and exclude kernel socket buffers.

## Reproduce on Linux

Use the [matched build prerequisites](native.md#reproduce), .NET 10 Native AOT, util-linux, Node.js and a file descriptor limit above 4,096. Choose four allowed CPUs. Run the matrices sequentially. The affinity and protocol tests check both worker masks and wire behavior. The slot tests exercise worker counts from one to 128 and refill a page with skewed admissions.

```sh
bash scripts/build-matched.sh
MATCH_SPEED=1 MATCH_SLOTS=1 bash scripts/build-aot.sh
node tests/matched.mjs --aot-speed
node tests/matched.mjs --placed --aot-speed
node tests/pacing.mjs
dotnet build tests/Rill.Tests -c Release --artifacts-path artifacts/slot-check -p:DefineConstants=RILL_SLOT_STUDY
RILL_GROUP_SLOTS=1 dotnet artifacts/slot-check/bin/Rill.Tests/release/Rill.Tests.dll

export FOUR_CPUS=0,1,2,3
for study in single slots arrivals
do
  STUDY="$study" RESULTS="artifacts/$study" chrt --batch 0 bash scripts/compare-single.sh
done
SINGLE=1 RESULTS=artifacts/single-idle chrt --batch 0 bash scripts/compare-resident.sh
node scripts/footprint-report.mjs artifacts/single-idle placed
```

The [latency report](../scripts/locality-report.mjs) checks run coverage, client counts, expiry, request totals, CPU, outstanding work and timing bounds. The harness evolved between rotations. Each manifest records the measured client and server hashes. The server hashes match across the single-process, arrival and idle studies. The slot trial uses its own binary.
