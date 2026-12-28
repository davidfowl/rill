# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The 315K/s test uses pooled groups of 16 after a paced primer. At saturation each reply opens one slot.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 202.97 | 196.40–214.21 | 0/3 | 8.40 | 0.80 | 7.60 | 9.80 | 221 | 427 | 99.0% | 6.01 | 0.00 |
| Tokio | 221.07 | 199.92–221.47 | 0/3 | 8.48 | 1.37 | 7.21 | 8.99 | 188 | 335 | 98.6% | 9.80 | 0.00 |
| C++ epoll | 205.84 | 200.07–208.72 | 0/3 | 8.14 | 0.57 | 7.59 | 9.66 | 198 | 366 | 99.0% | 7.23 | 0.00 |
| libuv | 202.46 | 197.70–215.56 | 0/3 | 8.74 | 0.82 | 7.89 | 9.68 | 201 | 345 | 99.0% | 7.95 | 0.00 |
| Netty | 199.61 | 193.75–206.42 | 0/3 | 9.52 | 2.42 | 7.10 | 9.69 | 341 | 855 | 98.5% | 134.79 | 0.00 |
| Kestrel | 140.65 | 139.85–143.21 | 0/3 | 14.18 | 4.47 | 9.70 | 11.65 | 433 | 1240 | 98.6% | 81.75 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 100.72 | 98.66–103.45 | 3/3 | 165.92 | 0.81 | 165.29 | 126.81 | 1125 | 2024 | 59.4% | 6.14 | 0.00 |
| Tokio | 105.57 | 104.35–107.34 | 3/3 | 158.49 | 1.19 | 157.30 | 112.39 | 1071 | 1572 | 98.0% | 4.25 | 0.00 |
| C++ epoll | 101.45 | 100.89–102.75 | 3/3 | 164.93 | 0.61 | 164.51 | 126.47 | 1393 | 1809 | 36.0% | 5.01 | 0.00 |
| libuv | 101.59 | 100.50–101.61 | 3/3 | 164.70 | 0.42 | 164.27 | 127.80 | 1095 | 1891 | 63.8% | 3.41 | 0.00 |
| Netty | 99.85 | 97.62–100.46 | 3/3 | 167.36 | 2.71 | 164.63 | 129.42 | 870 | 2043 | 99.3% | 90.52 | 0.00 |
| Kestrel | 52.05 | 39.46–56.44 | 0/3 | 316.63 | 102.32 | 214.31 | 155.01 | 3650 | 4861 | 98.1% | 71.74 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.38 | 3.28–3.44 | 0/3 | 0.552 | 0.038 | 0.514 | 0.590 | 221 | 478 | 97.5% | 5.25 | 0.00 |
| Tokio | 3.36 | 3.18–3.44 | 0/3 | 0.576 | 0.055 | 0.521 | 0.593 | 221 | 386 | 97.6% | 3.40 | 0.00 |
| C++ epoll | 3.35 | 3.25–3.40 | 0/3 | 0.538 | 0.021 | 0.517 | 0.595 | 228 | 425 | 96.7% | 4.14 | 0.00 |
| libuv | 3.35 | 3.26–3.43 | 0/3 | 0.560 | 0.031 | 0.531 | 0.595 | 223 | 414 | 97.5% | 2.50 | 0.00 |
| Netty | 3.35 | 3.25–3.41 | 0/3 | 0.586 | 0.072 | 0.515 | 0.593 | 217 | 601 | 96.8% | 128.59 | 0.00 |
| Kestrel | 2.15 | 2.14–2.37 | 0/3 | 0.923 | 0.174 | 0.737 | 0.746 | 953 | 3128 | 98.1% | 59.09 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 182.52 | 8.56 | 10.11 | 160 | 2806.400 | 2806.400 | 2624.700–2889.700 | 99.99% | 100.00% |
| Tokio | 179.92 | 9.36 | 9.77 | 150 | 2909.700 | 2909.800 | 2837.300–3135.100 | 100.00% | 100.00% |
| C++ epoll | 190.87 | 8.30 | 9.98 | 157 | 2618.400 | 2618.400 | 2514.100–3181.600 | 100.00% | 100.00% |
| libuv | 179.48 | 9.04 | 10.02 | 156 | 2976.500 | 2976.600 | 2698.200–3436.000 | 99.99% | 100.00% |
| Netty | 161.34 | 10.19 | 10.52 | 165 | 3705.500 | 3705.600 | 3308.900–3786.900 | 100.00% | 100.00% |
| Kestrel | 128.94 | 15.48 | 12.10 | 212 | 5729.400 | 5729.500 | 5551.400–5877.100 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.59 | 0.78 | 7.83 | 1.86 | 0.67 | 9.44 | 0/3 |
| Tokio | 1.70 | 1.60 | 7.77 | 1.77 | 0.65 | 9.08 | 0/3 |
| C++ epoll | 1.57 | 0.56 | 7.74 | 1.89 | 0.66 | 9.35 | 0/3 |
| libuv | 1.62 | 0.86 | 8.20 | 1.82 | 0.63 | 9.41 | 0/3 |
| Netty | 1.66 | 2.46 | 7.73 | 1.71 | 0.67 | 9.86 | 0/3 |
| Kestrel | 1.99 | 5.11 | 10.37 | 1.55 | 0.69 | 11.43 | 0/3 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.22 | 5.44 | 5.99 | 5.93–6.03 | 3/3 | 3.93 | 3.81 |
| Tokio | 3.29 | 4.91 | 9.79 | 9.75–9.81 | 0/3 | 7.61 | 7.46 |
| C++ epoll | 3.99 | 4.81 | 7.22 | 7.21–7.26 | 0/3 | 4.10 | 3.69 |
| libuv | 2.46 | 3.83 | 7.95 | 7.94–7.97 | 0/3 | 6.13 | 6.01 |
| Netty | 74.55 | 89.93 | 105.47 | 105.14–105.77 | 0/3 | 102.72 | 102.52 |
| Kestrel | 53.89 | 61.78 | 80.47 | 80.39–80.61 | 0/3 | 57.93 | 42.02 |
