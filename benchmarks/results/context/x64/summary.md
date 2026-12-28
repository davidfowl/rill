# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The candidate requests inline consumption, output range checks and common deadline conversions. Only IProtocol.cs differs between Rill builds. The scheduled test uses pooled groups of 16 with a paced primer. The saturation test refills one slot at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 274.78 | 255.95–276.11 | 0/4 | 6.74 | 0.51 | 6.23 | 7.78 | 275 | 568 | 97.2% | 6.15 | 0.00 |
| Rill | 260.07 | 252.57–270.32 | 0/4 | 6.91 | 0.56 | 6.33 | 8.31 | 366 | 763 | 96.5% | 6.15 | 0.00 |
| Tokio | 263.72 | 250.77–271.30 | 0/4 | 7.14 | 0.99 | 6.15 | 7.95 | 282 | 452 | 97.3% | 9.68 | 0.00 |
| C++ epoll | 265.28 | 253.08–274.24 | 0/4 | 6.71 | 0.37 | 6.36 | 8.32 | 318 | 526 | 97.1% | 7.25 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 140.53 | 136.40–141.54 | 4/4 | 146.53 | 1.13 | 145.41 | 91.44 | 783 | 1458 | 98.0% | 6.36 | 0.00 |
| Rill | 140.41 | 133.15–143.14 | 4/4 | 146.62 | 1.24 | 145.35 | 91.27 | 743 | 1495 | 97.7% | 6.30 | 0.00 |
| Tokio | 143.44 | 135.91–144.72 | 4/4 | 143.33 | 1.46 | 141.94 | 89.95 | 709 | 1235 | 98.1% | 4.12 | 0.00 |
| C++ epoll | 143.40 | 137.65–146.99 | 4/4 | 143.31 | 0.58 | 142.72 | 89.92 | 742 | 1322 | 97.6% | 5.00 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.77 | 3.75–3.82 | 0/4 | 0.506 | 0.033 | 0.475 | 0.551 | 381 | 1375 | 96.5% | 5.34 | 0.00 |
| Rill | 3.81 | 3.77–3.88 | 0/4 | 0.500 | 0.033 | 0.466 | 0.544 | 409 | 1394 | 95.8% | 5.35 | 0.00 |
| Tokio | 3.82 | 3.79–3.84 | 0/4 | 0.496 | 0.038 | 0.458 | 0.548 | 472 | 1265 | 95.3% | 3.28 | 0.00 |
| C++ epoll | 3.91 | 3.89–3.91 | 0/4 | 0.482 | 0.020 | 0.463 | 0.539 | 445 | 1283 | 95.5% | 4.11 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 259.10 | 6.91 | 8.49 | 251 | 861.000 | 861.200 | 485.800–932.800 | 99.98% | 99.99% |
| Rill | 269.39 | 6.82 | 7.99 | 239 | 671.950 | 672.150 | 575.200–765.400 | 99.98% | 99.99% |
| Tokio | 263.55 | 7.11 | 8.00 | 246 | 766.750 | 766.950 | 533.800–1066.800 | 99.98% | 99.99% |
| C++ epoll | 268.48 | 6.69 | 8.08 | 239 | 665.550 | 665.700 | 529.600–805.400 | 99.98% | 99.99% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 5.38 | 5.58 | 6.16 | 6.14–6.22 | 4/4 | 4.14 | 4.04 |
| Rill | 5.21 | 5.41 | 6.00 | 5.91–6.20 | 4/4 | 3.99 | 3.88 |
| Tokio | 3.15 | 4.79 | 9.66 | 9.60–9.71 | 0/4 | 7.65 | 7.54 |
| C++ epoll | 4.01 | 4.84 | 7.26 | 7.23–7.29 | 0/4 | 4.10 | 3.71 |
