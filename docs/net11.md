# Six transports on .NET 11

See also the [pinned process comparison](process-placement.md) for a six-way test with one listener per CPU, extra client work and idle memory totals.

[Source](https://github.com/davidfowl/rill/commit/e57dc0eccb7b4e1129d8a9f3bea563e2973faf65) · [Hosted comparisons](https://github.com/davidfowl/rill/actions/runs/52228964720) · [Worker diagnostics](https://github.com/davidfowl/rill/actions/runs/52229813336) · [Sender scheduling](capacity.md)

Rill reached **154.91 Gbit/s of HTTP bodies and 5.615 million Redis GETs/s** on Neoverse V3. At the 315K/s WebSocket offer it verified **314,992 updates/s** by cutoff. Server CPU was **5.01 µs/update** and scheduled p99 was **39.305 ms**. Both exceeded the budgets of 4.5 µs and 0.5 ms. On this host Rill led Tokio on all three median rates, while libuv was slightly ahead on Redis and saturated WebSockets. The latter two differences between Rill and libuv are under half a percent.

## What the tables measure

The [driver](../scripts/receive-lab.sh) rotates six servers through three rounds on each Linux machine. Each cell is a median of three fresh processes. Compare rows within each table. These machines have different CPU topologies, system libraries and kernels. Three runs show variability, and small differences need more trials. These results cannot isolate the effect of the runtime upgrade from .NET 10.

* All six servers share the same compiled [application protocol](../benchmarks/peers/matched/wire.c) and Nettle handshake on a given host. Kestrel runs a raw connection handler. Rill uses speed-optimized Native AOT, Server GC, a hierarchical timer wheel, reply reuse and ready batch completion. The C# WebSocket sample has [separate measurements](counter-bursts.md).
* Two logical CPUs run the client, with two others for the server under Linux SCHED_OTHER. Each WebSocket sender is individually pinned. The server can place its two workers within its mask. Four seconds of warm-up precede four seconds of measurement. TCP loopback measures the software path and excludes a physical NIC.
* HTTP uses ordinary writes on eight connections and verifies every byte of each 1 MiB body. Redis checks every value with 24 connections and pipelines of 16 GETs.
* Four of 4,096 WebSockets must expire. Each remaining session must make progress and pass the sequence and total checks. Each session has at most one outstanding update. At saturation a reply frees one of 16 slots per sender. At 315K/s each sender waits until the last arrival of its group is due, then sends individual masked updates and verifies the whole group before refilling. A 39,375-update paced primer runs before measurement.
* Scheduled throughput counts replies verified by four seconds. Scheduled CPU and p99 include the full drain of 1.26 million arrivals. The latency clock starts at each intended arrival. Idle RSS covers the whole server process after 4,096 upgrades and one verified update per socket with five-minute timers. It excludes kernel buffers and the client.

## Results

Rill recorded the lowest median idle RSS on all three hosts. Of nine Rill trials per workload, six cleared 80 Gbit/s, three cleared 4M GETs/s and all nine stayed under 7 MiB. **No scheduled trial cleared all three WebSocket thresholds.** See the linked reports for ranges, CPU splits, client costs, session progress and per-trial pass counts.

### [Hosted Neoverse V3](../benchmarks/results/net11/arm64/summary.md)

The guest exposed four distinct cores. Rill led median HTTP throughput. The Redis ranges for Rill and libuv overlap, as do their saturation ranges. On scheduled latency, C++ epoll led with a median of 7.628 ms.

| Server | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled WS k/s | Scheduled CPU µs/update | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 154.91 | 5.615 | 396.17 | 314.99 | 5.01 | 39.305 | 5.36 |
| Tokio | 153.44 | 5.119 | 334.91 | 258.36 | 6.07 | 895.000 | 9.19 |
| C++ epoll | 149.23 | 5.548 | 394.81 | 314.98 | 4.90 | 7.628 | 6.75 |
| libuv | 151.29 | 5.620 | 397.67 | 298.18 | 5.36 | 239.700 | 7.59 |
| Netty | 153.84 | 5.184 | 317.68 | 262.67 | 6.31 | 820.800 | 97.21 |
| Kestrel | 58.77 | 3.246 | 201.75 | 156.41 | 11.13 | 4036.000 | 87.97 |

### [Hosted EPYC 9V74](../benchmarks/results/net11/x64/summary.md)

The guest exposed two cores with two logical CPUs each. The sender pair shared one physical core and the server pair shared the other. Tokio led HTTP and Redis throughput, Rill led saturated WebSockets, and C++ led scheduled WebSockets.

| Server | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled WS k/s | Scheduled CPU µs/update | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 81.03 | 2.829 | 211.48 | 174.75 | 9.30 | 3155.100 | 5.95 |
| Tokio | 83.68 | 2.955 | 201.70 | 157.38 | 10.79 | 3970.100 | 9.82 |
| C++ epoll | 80.45 | 2.845 | 209.07 | 180.51 | 8.95 | 2943.500 | 7.22 |
| libuv | 80.73 | 2.886 | 206.52 | 167.89 | 9.74 | 3453.900 | 7.96 |
| Netty | 79.45 | 2.793 | 180.32 | 147.21 | 11.29 | 4468.300 | 104.16 |
| Kestrel | 43.24 | 1.980 | 114.05 | 92.78 | 18.75 | 9693.200 | 86.93 |

### [Local EPYC 9V74](../benchmarks/results/net11/local/summary.md)

The local guest reported four distinct cores for the selected CPUs and a four-CPU quota. Each CPU pair shared an L2 according to the guest. Actual host placement is unknown. The workload missed all throughput targets here.

| Server | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled WS k/s | Scheduled CPU µs/update | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 71.04 | 2.957 | 267.25 | 229.08 | 5.93 | 1319.800 | 4.52 |
| Tokio | 63.93 | 3.616 | 275.70 | 232.05 | 6.80 | 1335.500 | 8.30 |
| C++ epoll | 77.05 | 2.923 | 282.61 | 238.51 | 5.63 | 1250.700 | 5.15 |
| libuv | 69.65 | 3.187 | 275.59 | 212.72 | 6.63 | 1773.400 | 6.61 |
| Netty | 70.67 | 3.508 | 227.50 | 157.45 | 9.22 | 3465.100 | 99.05 |
| Kestrel | 36.56 | 1.569 | 101.90 | 95.06 | 14.00 | 9609.900 | 83.71 |

## Where the WebSocket time went

On Neoverse V3 the median send-to-verification p99 was 84 µs. Dispatch delay alone reached 39.259 ms at p99. Across the three runs, scheduled p99 ranged from 10.301 to 65.320 ms. In the median run, 74.75% of arrivals were at least 500 µs late before the sender started encoding. A queue that drains near the end of the run can still have poor tail latency.

On the local EPYC, Rill used 0.68 µs of user CPU and 5.25 µs of system CPU per scheduled update. Tokio spent 1.48 and 5.32 µs respectively. Rill used less server CPU, while its client used 6.29 µs against 5.71 µs for Tokio. The client running against Rill spent 5.56 µs in the kernel. Linux charges loopback costs to both processes. Each linked summary breaks down scheduled CPU on both sides. System time is total process CPU less user time. These counters cannot assign time to individual kernel functions.

## Separate allocation controls

The [JIT follow-up](footprint.md#jit-allocation-checks-on-net-11) recorded intermittent 40-byte readings in the eight-client sample. The evidence below covers a separate Native AOT build.

[Native AOT source](https://github.com/davidfowl/rill/commit/0c6e56595d153fa2b7168e292b5af1634382dacb) · [x64 counters](../benchmarks/results/net11-workers/x64) · [Arm64 counters](../benchmarks/results/net11-workers/arm64) · [Checks](../scripts/worker-snapshots-report.mjs)

The diagnostic builds used .NET 11.0.1 and measured both workers between turns, separately from optimized throughput. They ran the matched protocol and the C# samples at the same connection counts on EPYC 9V45 and Neoverse N2. Each of the 36 full intervals checked 1,024 HTTP requests, 1,572,864 Redis GETs or 524,288 WebSocket updates, according to the workload. Each full interval had a separate empty control and eight shorter windows.

Across **360 two-worker intervals** and **36,864 idle snapshots**, the workers recorded **zero managed bytes**. No GC count increased in the two-worker intervals. All 360 positive controls observed the intentional allocation. These counters exclude startup, the generator, allocations on other threads and native memory. The six-stack directories also contain separate eight-client JIT controls.

## Reproduce

Use the [Linux dependencies](verification.md#reproduce) with the .NET 11 SDK and at least four allowed logical CPUs. The worker probe needs a file descriptor limit of at least 8,400. Keep other CPU-intensive work off the machine.

```sh
export MATCH_HANDSHAKE=nettle
MATCH_SHARED=1 bash scripts/build-matched.sh
node tests/matched.mjs --shared
LAYOUT=isolated315 bash scripts/receive-lab.sh
bash scripts/compare-allocations.sh workers
```

Each driver prints its output directory. Regenerate a throughput report with `node scripts/receive-report.mjs benchmarks/results/net11/arm64` and validate the allocation records with `node scripts/worker-snapshots-report.mjs benchmarks/results/net11-workers/arm64`. The manifests list installed runtime versions. The allocation diagnostics identify the runtime in use. The six-stack comparison uses only the candidate build of Rill. The historical baseline field in the manifest is unused in this layout.
