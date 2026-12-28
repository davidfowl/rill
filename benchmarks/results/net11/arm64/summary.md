# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The 315K/s test uses pooled groups of 16 after a paced primer. At saturation each reply opens one slot.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 396.17 | 394.17–424.88 | 1/3 | 4.69 | 0.46 | 4.22 | 5.02 | 104 | 139 | 98.3% | 5.36 | 0.00 |
| Tokio | 334.91 | 330.29–337.63 | 0/3 | 5.37 | 0.98 | 4.40 | 5.09 | 132 | 209 | 98.8% | 9.19 | 0.00 |
| C++ epoll | 394.81 | 380.09–445.70 | 1/3 | 4.64 | 0.37 | 4.24 | 5.03 | 110 | 171 | 98.0% | 6.75 | 0.00 |
| libuv | 397.67 | 378.40–399.46 | 0/3 | 4.83 | 0.52 | 4.32 | 4.83 | 115 | 146 | 99.5% | 7.59 | 0.00 |
| Netty | 317.68 | 316.54–321.85 | 0/3 | 5.97 | 1.53 | 4.39 | 5.16 | 155 | 387 | 98.7% | 190.38 | 0.00 |
| Kestrel | 201.75 | 198.08–205.06 | 0/3 | 9.50 | 3.27 | 6.17 | 6.18 | 363 | 942 | 98.5% | 89.53 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 154.91 | 151.82–155.08 | 3/3 | 107.62 | 0.68 | 106.94 | 107.38 | 822 | 1445 | 87.7% | 5.47 | 0.00 |
| Tokio | 153.44 | 152.24–153.91 | 3/3 | 108.91 | 0.96 | 107.95 | 108.55 | 816 | 1320 | 93.8% | 3.52 | 0.00 |
| C++ epoll | 149.23 | 127.71–152.44 | 3/3 | 106.06 | 0.14 | 105.73 | 108.99 | 1102 | 1370 | 26.9% | 4.53 | 0.00 |
| libuv | 151.29 | 148.73–153.86 | 3/3 | 108.55 | 0.42 | 108.13 | 108.63 | 855 | 1483 | 90.2% | 2.99 | 0.00 |
| Netty | 153.84 | 153.81–155.51 | 3/3 | 107.96 | 2.32 | 105.64 | 107.16 | 682 | 1688 | 96.6% | 87.15 | 0.00 |
| Kestrel | 58.77 | 56.46–58.86 | 0/3 | 283.57 | 109.01 | 175.88 | 128.01 | 1682 | 2825 | 98.6% | 72.39 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.62 | 5.61–5.64 | 3/3 | 0.339 | 0.030 | 0.309 | 0.356 | 132 | 266 | 82.6% | 4.54 | 0.00 |
| Tokio | 5.12 | 5.05–5.14 | 3/3 | 0.367 | 0.045 | 0.322 | 0.366 | 122 | 157 | 97.5% | 2.68 | 0.00 |
| C++ epoll | 5.55 | 5.55–5.60 | 3/3 | 0.325 | 0.014 | 0.311 | 0.358 | 130 | 291 | 63.5% | 3.64 | 0.00 |
| libuv | 5.62 | 5.61–5.65 | 3/3 | 0.333 | 0.019 | 0.314 | 0.355 | 125 | 243 | 88.5% | 2.11 | 0.00 |
| Netty | 5.18 | 5.15–5.22 | 3/3 | 0.383 | 0.067 | 0.313 | 0.370 | 91 | 193 | 96.0% | 178.95 | 0.00 |
| Kestrel | 3.25 | 3.22–3.25 | 0/3 | 0.614 | 0.198 | 0.419 | 0.398 | 166 | 640 | 99.1% | 60.09 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 314.99 | 5.01 | 5.53 | 84 | 39.259 | 39.305 | 10.301–65.320 | 74.75% | 74.93% |
| Tokio | 258.36 | 6.07 | 5.43 | 88 | 894.900 | 895.000 | 867.300–922.600 | 99.98% | 99.99% |
| C++ epoll | 314.98 | 4.90 | 5.68 | 79 | 7.581 | 7.628 | 5.993–12.173 | 37.53% | 38.11% |
| libuv | 298.18 | 5.36 | 5.48 | 81 | 239.700 | 239.700 | 169.300–272.300 | 99.99% | 99.99% |
| Netty | 262.67 | 6.31 | 5.59 | 102 | 820.800 | 820.800 | 794.800–903.500 | 99.99% | 99.99% |
| Kestrel | 156.41 | 11.13 | 6.05 | 258 | 4035.900 | 4036.000 | 3946.000–4092.300 | 99.99% | 99.99% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.57 | 0.52 | 4.49 | 1.72 | 0.60 | 4.88 | 0/3 |
| Tokio | 1.56 | 1.17 | 4.90 | 1.40 | 0.51 | 4.93 | 0/3 |
| C++ epoll | 1.54 | 0.39 | 4.52 | 1.79 | 0.82 | 4.86 | 0/3 |
| libuv | 1.59 | 0.56 | 4.80 | 1.63 | 0.51 | 4.97 | 0/3 |
| Netty | 1.65 | 1.65 | 4.71 | 1.46 | 0.49 | 5.08 | 0/3 |
| Kestrel | 1.74 | 5.16 | 5.97 | 0.94 | 0.51 | 5.54 | 0/3 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.59 | 4.80 | 5.36 | 5.36–5.36 | 3/3 | 3.81 | 3.70 |
| Tokio | 2.69 | 4.31 | 9.19 | 9.18–9.19 | 0/3 | 7.53 | 7.40 |
| C++ epoll | 3.51 | 4.33 | 6.75 | 6.74–6.75 | 3/3 | 4.05 | 3.71 |
| libuv | 2.11 | 3.48 | 7.59 | 7.59–7.59 | 0/3 | 6.17 | 6.06 |
| Netty | 72.64 | 88.65 | 97.21 | 94.94–97.39 | 0/3 | 95.24 | 95.11 |
| Kestrel | 54.05 | 64.62 | 87.97 | 87.73–88.16 | 0/3 | 61.04 | 48.52 |
