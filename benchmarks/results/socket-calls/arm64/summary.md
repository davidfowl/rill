# Paired workers and senders

Each cell is the median over 5 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four workers each share a logical CPU with their assigned client threads under SCHED_BATCH. WebSockets use one sender per worker.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill uses normal P/Invoke binding. Direct links recv and send to libc. Bridge links two native wrappers that capture errno on failure. At 315K/s senders reserve groups of 16, sleep until due and verify the entire group before refilling. At saturation each reply frees one slot.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 251.92 | 245.65–258.47 | 0/5 | 6.01 | 0.72 | 5.32 | 9.83 | 287 | 390 | 96.8% | 5.53 | 0.00 |
| Direct | 254.96 | 249.28–258.23 | 0/5 | 6.04 | 0.70 | 5.34 | 9.56 | 288 | 414 | 96.1% | 5.59 | 0.00 |
| Bridge | 248.75 | 246.20–251.99 | 0/5 | 6.05 | 0.70 | 5.37 | 9.90 | 295 | 443 | 97.1% | 5.59 | 0.00 |
| C++ epoll | 254.55 | 249.56–259.42 | 0/5 | 5.78 | 0.37 | 5.41 | 9.86 | 289 | 385 | 96.8% | 6.78 | 0.00 |
| Tokio | 244.47 | 236.40–252.79 | 0/5 | 6.24 | 1.10 | 5.13 | 10.01 | 297 | 416 | 97.2% | 9.13 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 97.18 | 95.77–98.27 | 5/5 | 169.28 | 3.66 | 165.72 | 174.41 | 1639 | 2145 | 94.0% | 5.63 | 0.00 |
| Direct | 97.99 | 96.07–99.14 | 5/5 | 167.76 | 3.81 | 164.55 | 172.21 | 1620 | 2003 | 94.8% | 5.68 | 0.00 |
| Bridge | 97.09 | 95.86–98.43 | 5/5 | 169.10 | 3.83 | 165.00 | 174.29 | 1643 | 2398 | 94.4% | 5.68 | 0.00 |
| C++ epoll | 98.29 | 95.30–100.93 | 5/5 | 165.77 | 1.92 | 163.83 | 173.24 | 1596 | 1909 | 95.0% | 4.56 | 0.00 |
| Tokio | 97.78 | 92.81–98.97 | 5/5 | 168.98 | 5.99 | 163.14 | 172.42 | 1629 | 2187 | 93.4% | 3.47 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.16 | 3.09–3.26 | 0/5 | 0.554 | 0.055 | 0.499 | 0.706 | 639 | 1355 | 86.9% | 4.68 | 0.00 |
| Direct | 3.20 | 3.19–3.21 | 0/5 | 0.547 | 0.057 | 0.495 | 0.695 | 623 | 1342 | 86.2% | 4.75 | 0.00 |
| Bridge | 3.19 | 3.19–3.25 | 0/5 | 0.546 | 0.057 | 0.491 | 0.689 | 657 | 1361 | 90.3% | 4.75 | 0.00 |
| C++ epoll | 3.22 | 3.17–3.31 | 0/5 | 0.536 | 0.028 | 0.506 | 0.700 | 703 | 1373 | 87.5% | 3.66 | 0.00 |
| Tokio | 3.16 | 3.12–3.19 | 0/5 | 0.559 | 0.066 | 0.494 | 0.702 | 625 | 1346 | 88.2% | 2.64 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 264.80 | 6.01 | 8.94 | 240 | 739.700 | 739.900 | 646.900–792.400 | 99.99% | 100.00% |
| Direct | 270.01 | 5.99 | 8.74 | 235 | 652.400 | 652.600 | 595.700–756.600 | 99.99% | 100.00% |
| Bridge | 271.88 | 6.00 | 8.66 | 234 | 627.700 | 627.900 | 319.100–1019.600 | 99.99% | 100.00% |
| C++ epoll | 279.10 | 5.71 | 8.56 | 228 | 515.000 | 515.200 | 471.200–651.800 | 99.99% | 100.00% |
| Tokio | 256.80 | 6.21 | 9.21 | 248 | 898.100 | 898.200 | 726.500–1048.600 | 99.99% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.61 | 0.71 | 5.29 | 2.37 | 0.80 | 8.14 | 0/5 |
| Direct | 1.62 | 0.71 | 5.28 | 2.36 | 0.76 | 7.98 | 0/5 |
| Bridge | 1.63 | 0.71 | 5.30 | 2.36 | 0.79 | 7.88 | 0/5 |
| C++ epoll | 1.59 | 0.37 | 5.33 | 2.39 | 0.81 | 7.76 | 0/5 |
| Tokio | 1.61 | 1.10 | 5.11 | 2.37 | 0.85 | 8.42 | 0/5 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.75 | 4.95 | 5.53 | 5.52–5.54 | 5/5 | 3.98 | 3.87 |
| Direct | 4.81 | 5.01 | 5.59 | 5.59–5.59 | 5/5 | 4.05 | 3.93 |
| Bridge | 4.81 | 5.01 | 5.59 | 5.58–5.60 | 5/5 | 4.05 | 3.93 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.78–6.78 | 5/5 | 4.09 | 3.75 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.12–9.14 | 0/5 | 7.59 | 7.48 |
