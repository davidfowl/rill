# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The 315K/s test uses pooled groups of 16 after a paced primer. At saturation each reply opens one slot.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 267.25 | 263.78–277.80 | 0/3 | 6.11 | 0.59 | 5.47 | 6.42 | 312 | 1460 | 97.5% | 4.52 | 1.97 |
| Tokio | 275.70 | 257.00–280.02 | 0/3 | 6.44 | 1.27 | 5.17 | 5.44 | 275 | 845 | 98.0% | 8.33 | 2.18 |
| C++ epoll | 282.61 | 274.41–294.59 | 0/3 | 5.17 | 0.50 | 4.67 | 6.25 | 265 | 1229 | 96.6% | 5.15 | 2.00 |
| libuv | 275.59 | 271.60–284.22 | 0/3 | 5.79 | 0.76 | 4.85 | 6.03 | 299 | 1589 | 98.5% | 6.61 | 2.46 |
| Netty | 227.50 | 219.68–246.06 | 0/3 | 7.36 | 2.40 | 4.92 | 6.37 | 347 | 2832 | 96.8% | 130.37 | 2.31 |
| Kestrel | 101.90 | 94.38–110.87 | 0/3 | 14.32 | 6.03 | 8.29 | 9.54 | 1114 | 4115 | 97.0% | 84.84 | 1.71 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 71.04 | 68.98–78.47 | 0/3 | 231.62 | 2.07 | 229.56 | 130.78 | 3385 | 5537 | 82.3% | 4.73 | 1.93 |
| Tokio | 63.93 | 59.07–73.22 | 0/3 | 257.69 | 3.90 | 254.41 | 143.09 | 2768 | 6042 | 97.7% | 2.84 | 1.81 |
| C++ epoll | 77.05 | 61.17–81.18 | 1/3 | 208.37 | 1.03 | 207.28 | 126.43 | 3373 | 7191 | 41.6% | 3.07 | 2.02 |
| libuv | 69.65 | 67.65–79.88 | 0/3 | 237.16 | 2.48 | 235.35 | 137.07 | 3421 | 6424 | 85.9% | 2.11 | 1.96 |
| Netty | 70.67 | 61.77–78.09 | 0/3 | 232.85 | 8.60 | 224.25 | 142.66 | 2544 | 6263 | 91.8% | 82.40 | 1.91 |
| Kestrel | 36.56 | 36.04–38.60 | 0/3 | 427.13 | 161.68 | 261.75 | 156.13 | 5760 | 10945 | 98.3% | 66.94 | 1.80 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 2.96 | 2.77–3.10 | 0/3 | 0.514 | 0.044 | 0.470 | 0.645 | 584 | 2270 | 60.4% | 3.82 | 2.05 |
| Tokio | 3.62 | 3.20–3.67 | 0/3 | 0.485 | 0.060 | 0.421 | 0.524 | 396 | 1352 | 96.5% | 1.99 | 2.06 |
| C++ epoll | 2.92 | 2.79–3.11 | 0/3 | 0.526 | 0.022 | 0.504 | 0.664 | 516 | 1862 | 82.1% | 2.18 | 2.28 |
| libuv | 3.19 | 2.99–3.27 | 0/3 | 0.485 | 0.034 | 0.448 | 0.613 | 510 | 1773 | 76.1% | 1.22 | 1.87 |
| Netty | 3.51 | 2.82–3.51 | 0/3 | 0.494 | 0.094 | 0.400 | 0.555 | 417 | 1425 | 75.3% | 122.11 | 2.02 |
| Kestrel | 1.57 | 1.56–1.60 | 0/3 | 0.981 | 0.228 | 0.735 | 0.810 | 1054 | 4499 | 94.7% | 55.17 | 2.07 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 229.08 | 5.93 | 6.29 | 192 | 1319.800 | 1319.800 | 472.200–1506.800 | 100.00% | 100.00% |
| Tokio | 232.05 | 6.80 | 5.71 | 168 | 1335.400 | 1335.500 | 1331.600–1391.500 | 99.99% | 100.00% |
| C++ epoll | 238.51 | 5.63 | 6.47 | 187 | 1250.600 | 1250.700 | 847.800–1331.600 | 100.00% | 100.00% |
| libuv | 212.72 | 6.63 | 6.33 | 220 | 1773.300 | 1773.400 | 1352.800–1938.300 | 99.99% | 100.00% |
| Netty | 157.45 | 9.22 | 7.19 | 276 | 3464.900 | 3465.100 | 3460.000–3493.500 | 100.00% | 100.00% |
| Kestrel | 95.06 | 14.00 | 8.93 | 847 | 9609.800 | 9609.900 | 9149.800–9689.400 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.41 | 0.68 | 5.25 | 1.49 | 0.73 | 5.56 | 0/3 |
| Tokio | 1.59 | 1.48 | 5.32 | 1.34 | 0.73 | 4.98 | 0/3 |
| C++ epoll | 1.35 | 0.51 | 5.13 | 1.56 | 0.74 | 5.69 | 0/3 |
| libuv | 1.44 | 0.90 | 5.72 | 1.41 | 0.74 | 5.62 | 0/3 |
| Netty | 1.55 | 2.67 | 6.55 | 1.21 | 0.83 | 6.32 | 0/3 |
| Kestrel | 1.30 | 6.83 | 7.13 | 0.82 | 0.89 | 8.04 | 0/3 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.75 | 3.97 | 4.52 | 4.52–4.53 | 3/3 | 3.70 | 3.62 |
| Tokio | 1.80 | 3.43 | 8.30 | 8.24–8.36 | 0/3 | 7.51 | 7.45 |
| C++ epoll | 1.92 | 2.74 | 5.15 | 5.15–5.15 | 3/3 | 4.08 | 3.67 |
| libuv | 1.11 | 2.48 | 6.61 | 6.60–6.61 | 3/3 | 6.00 | 5.95 |
| Netty | 68.91 | 84.96 | 99.05 | 97.67–99.64 | 0/3 | 97.66 | 97.14 |
| Kestrel | 49.80 | 60.13 | 83.71 | 83.28–83.94 | 0/3 | 65.48 | 49.91 |
