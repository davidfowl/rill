# Six transports on Linux

**Rill had the lowest idle RSS on both hosts.** On Arm64 it met all three saturation targets in every round. It led Tokio on WebSocket throughput and server CPU per update. C++ epoll was faster and used less CPU. On x64 Rill cleared the HTTP and memory targets and missed the Redis and WebSocket throughput targets. Neither host achieved a 500 µs scheduled WebSocket p99 for Rill at 300K/s.

## How the comparisons work

The [measured revision](https://github.com/davidfowl/rill/commit/614510633354131346005f36f4b8c5246116bfe3) includes the [Linux admission change](native-pollers.md) and the [single lookup](dequeue.md). It uses ordinary publication after the [read watch experiment](readwait.md). Admission finishes before the throughput clock starts.

Both Linux hosts run all six transports. The client and server have disjoint CPU pairs under SCHED_OTHER. Two client senders are pinned individually for WebSocket tests. Server workers use their runtime's normal scheduling within their CPU pair. The hosts differ in processor, virtualization and toolchain. Compare servers within each table. Each entry is a median of three rounds in rotated order. Each trial starts fresh processes and uses four seconds of warm-up.

* **HTTP** serves verified 1 MiB response bodies over eight persistent connections using ordinary writes. Throughput counts payload bits.
* **Redis** serves verified pipelines of 16 GETs over 24 connections. Each value contains 64 bytes.
* **WebSocket** maintains 4,096 sessions. Four expire while the rest exchange masked updates with verified sequence numbers and running totals. Each sender visits shuffled connections with 16 FIFO positions and a single refill. The saturation columns cover throughput, CPU per update and p99 from encoding to verification. The separate scheduled p99 includes time waiting for dispatch at 300K/s.
* **Idle memory** covers the server's resident pages with 4,096 connected, upgraded and previously active sessions. The harness sends another update to every connection after sampling. RSS includes shared mappings. Kernel socket memory is outside RSS.

Every server uses the [same compiled application protocol](../benchmarks/peers/matched/wire.c). These are restricted benchmark protocols. Differences include transport I/O, concurrency, timers, memory management and runtime scheduling. Rill uses speed-optimized Native AOT, Server GC, ready batch completion, reply reuse and the timing wheel. The [rate sweep](rates.md) uses different pacing and warm-up settings. Its results should be read separately.

## Arm64, Neoverse V3

[Run](https://github.com/davidfowl/rill/actions/runs/52189353648/job/161385150183) · [All metrics and ranges](../benchmarks/results/comparison/arm64/summary.md) · [WebSocket](../benchmarks/results/comparison/arm64/pressure.csv) · [HTTP and Redis](../benchmarks/results/comparison/arm64/network.csv) · [Memory](../benchmarks/results/comparison/arm64/resident.csv) · [Builds](../benchmarks/results/comparison/arm64/manifest.txt)

| Server | HTTP Gbit/s | Redis M GET/s | WS k/s | Server µs/update | Client µs/update | WS p99 µs | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 142.11 | 5.62 | 433.96 | 4.38 | 3.98 | 109 | 2.932 | 5.24 |
| Tokio | 142.26 | 5.19 | 372.33 | 4.94 | 4.07 | 113 | 0.789 | 9.19 |
| C++ epoll | 151.89 | 5.62 | 470.19 | 4.09 | 3.92 | 100 | 1.268 | 6.75 |
| libuv | 142.56 | 5.60 | 435.33 | 4.36 | 3.97 | 109 | 1.185 | 7.59 |
| Netty | 140.41 | 5.27 | 352.53 | 5.37 | 4.08 | 138 | 6.406 | 91.46 |
| Kestrel | 54.36 | 2.91 | 224.29 | 8.89 | 4.64 | 227 | 1433.000 | 80.38 |

The guest reported four cores with one hardware thread each. Rill delivered 16.6% more verified updates/s than Tokio and used 11.3% less server CPU per update. It trailed C++ epoll by 7.7% on throughput. The libuv and Rill ranges overlap. Each of the three Rill trials cleared 300K/s with less than 4.5 µs of server CPU per update and a p99 below 500 µs **from dispatch**.

The ranking changes with the clock. At a fixed 300K/s offer Rill used 4.74 µs of server CPU per update. Its scheduled p99 across the three rounds was 1.101, 2.932 and 7.036 ms. All 1.2 million updates started by the cutoff in each round, with 28 to 30 still awaiting verification. In the middle round, 30,166 of 31,871 late requests were already 500 µs late when encoding began. The client caught up before the end, but those delays still count.

## x64, AMD EPYC 9V45

[Run](https://github.com/davidfowl/rill/actions/runs/52189353648/job/161385149884) · [All metrics and ranges](../benchmarks/results/comparison/x64/summary.md) · [WebSocket](../benchmarks/results/comparison/x64/pressure.csv) · [HTTP and Redis](../benchmarks/results/comparison/x64/network.csv) · [Memory](../benchmarks/results/comparison/x64/resident.csv) · [Builds](../benchmarks/results/comparison/x64/manifest.txt)

| Server | HTTP Gbit/s | Redis M GET/s | WS k/s | Server µs/update | Client µs/update | WS p99 µs | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 99.92 | 3.20 | 200.86 | 8.51 | 9.91 | 185 | 911.900 | 5.88 |
| Tokio | 103.40 | 3.22 | 210.75 | 8.86 | 9.44 | 178 | 1078.000 | 9.77 |
| C++ epoll | 99.42 | 3.21 | 224.64 | 7.92 | 8.86 | 173 | 1308.600 | 7.25 |
| libuv | 99.03 | 3.24 | 222.67 | 8.38 | 8.90 | 196 | 1542.800 | 7.98 |
| Netty | 97.52 | 3.23 | 197.19 | 9.63 | 9.87 | 232 | 1883.200 | 105.50 |
| Kestrel | 48.52 | 2.23 | 138.51 | 14.40 | 12.03 | 450 | 4405.900 | 80.40 |

The guest reported two cores with two hardware threads each. The client occupied both siblings of one core and the server both siblings of the other. The four logical CPUs therefore had a different budget from the V3 host. The [paired scheduler study](readwait.md) used a different EPYC guest and different placement.

C++ epoll had the highest median saturated WebSocket throughput. Tokio delivered 210.75K/s and Rill 200.86K/s. None of the six client and server pairs reached 300K/s consistently. Rill's fixed-rate runs had 201,235 to 245,736 updates still waiting to start at four seconds. Each had 32 in flight. The fixed-rate throughput median of 244.01K/s exceeded the unpaced median. The two trials used separate processes and arrival schedules. This run does not isolate the reason for that difference.

## What still needs work?

At saturation the median Rill server CPU cost on V3 included 0.42 µs in user space and 3.97 µs in the kernel per update. C++ epoll used 0.23 and 3.85 µs. The x64 figures were 0.81 and 7.70 µs for Rill, compared with 0.51 and 7.42 µs for C++ epoll. Medians are computed independently. Both parts of the gap matter.

A sender can block on a previous reply before issuing the next update. Time spent before encoding therefore includes effects of both client and server scheduling. The [rate sweep](rates.md) establishes joint capacity on a separate V3 guest. Independent dispatch headroom remains unproven. The next client experiment should separate sending from verification with bounded outstanding work and preserve the same per-request arrival times and reply checks for every server.

The [Native AOT allocation study](footprint.md#native-aot-at-the-transport-connection-counts) found zero managed allocations on both workers over the measured steady-state intervals at these connection counts. It runs separately from the throughput trials. The eight-client JIT probes in the raw data also reported zero bytes on both workers on both hosts.

## Reproduce

The [manual workflow](../.github/workflows/receive.yml) accepts the `isolated` layout and `nettle` handshake. On a Linux x64 or Arm64 host with the [matched dependencies](../benchmarks/peers/README.md), four available CPUs and at least 4,200 descriptors per process, use the measured revision and run the following from the repo root.

```sh
MATCH_HANDSHAKE=nettle MATCH_SHARED=1 bash scripts/build-matched.sh
node tests/matched.mjs --shared
LAYOUT=isolated bash scripts/receive-lab.sh
```

The [report generator](../scripts/receive-report.mjs) checks the trial rotation, time and CPU totals, connection progress, deadline accounting, traffic and memory measurements. Regenerate either report with `node scripts/receive-report.mjs benchmarks/results/comparison/x64` or the corresponding Arm64 directory.
