# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The candidate skips publication when an owner has an unchanged read watch and no outstanding timer hint. Both builds use the same single lookup to dequeue a connection.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 245.13 | 235.47–251.33 | 0/4 | 6.09 | 0.70 | 5.40 | 10.18 | 329 | 421 | 97.3% | 5.42 | 0.00 |
| Rill | 242.53 | 232.29–248.78 | 0/4 | 6.16 | 0.72 | 5.46 | 10.28 | 330 | 424 | 96.7% | 5.41 | 0.00 |
| Tokio | 236.49 | 227.63–240.89 | 0/4 | 6.46 | 1.14 | 5.32 | 10.41 | 338 | 440 | 96.8% | 9.13 | 0.00 |
| C++ epoll | 248.44 | 234.69–253.67 | 0/4 | 5.92 | 0.37 | 5.55 | 10.13 | 326 | 413 | 97.1% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 96.17 | 92.59–96.42 | 4/4 | 170.18 | 4.14 | 166.16 | 177.34 | 1667 | 1948 | 95.0% | 5.51 | 0.00 |
| Rill | 95.37 | 92.81–97.25 | 4/4 | 171.29 | 4.07 | 167.23 | 179.16 | 1664 | 1986 | 95.7% | 5.51 | 0.00 |
| Tokio | 95.48 | 90.35–97.05 | 4/4 | 171.94 | 6.20 | 165.69 | 178.04 | 1653 | 1894 | 96.7% | 3.47 | 0.00 |
| C++ epoll | 96.34 | 89.25–97.29 | 4/4 | 169.22 | 1.91 | 167.48 | 177.86 | 1654 | 1944 | 94.8% | 4.57 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.16 | 3.07–3.24 | 0/4 | 0.559 | 0.058 | 0.501 | 0.704 | 657 | 1357 | 88.5% | 4.57 | 0.00 |
| Rill | 3.03 | 2.98–3.10 | 0/4 | 0.581 | 0.060 | 0.522 | 0.734 | 819 | 1381 | 87.1% | 4.56 | 0.00 |
| Tokio | 3.12 | 2.97–3.17 | 0/4 | 0.568 | 0.070 | 0.500 | 0.711 | 684 | 1353 | 87.9% | 2.64 | 0.00 |
| C++ epoll | 3.18 | 3.09–3.21 | 0/4 | 0.547 | 0.028 | 0.518 | 0.713 | 696 | 1368 | 85.6% | 3.66 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 242.35 | 6.21 | 10.20 | 331 | 990.750 | 991.050 | 847.300–1167.900 | 100.00% | 100.00% |
| Rill | 241.42 | 6.18 | 10.30 | 339 | 991.600 | 991.850 | 939.700–1117.600 | 100.00% | 100.00% |
| Tokio | 233.05 | 6.52 | 10.50 | 348 | 1167.800 | 1168.100 | 1118.500–1294.000 | 100.00% | 100.00% |
| C++ epoll | 246.71 | 5.93 | 10.17 | 328 | 893.550 | 893.800 | 821.900–1013.600 | 100.00% | 100.00% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.63 | 4.84 | 5.42 | 5.41–5.42 | 4/4 | 3.87 | 3.76 |
| Rill | 4.63 | 4.83 | 5.41 | 5.41–5.42 | 4/4 | 3.87 | 3.75 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.13–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.78–6.78 | 4/4 | 4.09 | 3.71 |
