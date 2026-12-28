# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The 315K/s test uses pooled groups of 16 after a paced primer. At saturation each reply opens one slot.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 211.48 | 206.77–211.78 | 0/3 | 8.83 | 0.78 | 8.05 | 9.36 | 223 | 518 | 99.0% | 5.96 | 0.00 |
| Tokio | 201.70 | 198.32–202.43 | 0/3 | 9.36 | 1.36 | 8.03 | 9.55 | 236 | 417 | 98.5% | 9.80 | 0.00 |
| C++ epoll | 209.07 | 202.11–211.59 | 0/3 | 8.65 | 0.60 | 8.10 | 9.48 | 201 | 509 | 98.5% | 7.25 | 0.00 |
| libuv | 206.52 | 198.36–207.29 | 0/3 | 9.16 | 0.78 | 8.40 | 9.55 | 211 | 400 | 99.0% | 7.98 | 0.00 |
| Netty | 180.32 | 174.23–185.60 | 0/3 | 10.59 | 2.47 | 8.12 | 10.06 | 354 | 1128 | 98.3% | 130.18 | 0.00 |
| Kestrel | 114.05 | 113.97–114.38 | 0/3 | 17.40 | 5.72 | 11.71 | 12.39 | 726 | 1552 | 98.2% | 88.23 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 81.03 | 81.01–81.90 | 3/3 | 205.76 | 1.03 | 204.92 | 167.19 | 1429 | 3282 | 81.0% | 6.11 | 0.00 |
| Tokio | 83.68 | 82.70–84.26 | 3/3 | 199.45 | 1.50 | 197.95 | 145.99 | 1398 | 2438 | 97.6% | 4.21 | 0.00 |
| C++ epoll | 80.45 | 79.24–80.52 | 2/3 | 206.37 | 0.52 | 205.70 | 161.76 | 2036 | 3267 | 44.5% | 4.97 | 0.00 |
| libuv | 80.73 | 79.42–81.16 | 2/3 | 205.92 | 1.04 | 205.12 | 162.04 | 1693 | 3392 | 83.3% | 3.41 | 0.00 |
| Netty | 79.45 | 78.90–79.50 | 0/3 | 209.65 | 4.25 | 205.82 | 164.07 | 1388 | 3697 | 98.3% | 88.21 | 0.00 |
| Kestrel | 43.24 | 42.45–44.65 | 0/3 | 384.93 | 116.35 | 268.58 | 196.67 | 2991 | 5507 | 98.3% | 69.24 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 2.83 | 2.80–3.05 | 0/3 | 0.649 | 0.042 | 0.607 | 0.694 | 265 | 863 | 96.2% | 5.20 | 0.00 |
| Tokio | 2.95 | 2.87–2.96 | 0/3 | 0.659 | 0.061 | 0.597 | 0.673 | 249 | 370 | 96.8% | 3.37 | 0.00 |
| C++ epoll | 2.85 | 2.83–2.88 | 0/3 | 0.616 | 0.025 | 0.591 | 0.697 | 257 | 679 | 93.0% | 4.13 | 0.00 |
| libuv | 2.89 | 2.88–2.89 | 0/3 | 0.651 | 0.036 | 0.615 | 0.689 | 260 | 600 | 95.2% | 2.51 | 0.00 |
| Netty | 2.79 | 2.74–2.80 | 0/3 | 0.703 | 0.102 | 0.598 | 0.702 | 250 | 1697 | 96.3% | 114.48 | 0.00 |
| Kestrel | 1.98 | 1.97–1.99 | 0/3 | 0.999 | 0.185 | 0.811 | 0.833 | 341 | 3139 | 97.7% | 58.46 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 174.75 | 9.30 | 9.98 | 148 | 3155.000 | 3155.100 | 3129.000–3157.900 | 100.00% | 100.00% |
| Tokio | 157.38 | 10.79 | 9.90 | 148 | 3970.000 | 3970.100 | 3947.100–4155.300 | 100.00% | 100.00% |
| C++ epoll | 180.51 | 8.95 | 9.98 | 148 | 2943.400 | 2943.500 | 2887.200–3188.900 | 100.00% | 100.00% |
| libuv | 167.89 | 9.74 | 10.13 | 151 | 3453.800 | 3453.900 | 3409.900–3470.300 | 99.99% | 99.99% |
| Netty | 147.21 | 11.29 | 10.55 | 209 | 4468.100 | 4468.300 | 4445.700–4630.100 | 99.99% | 100.00% |
| Kestrel | 92.78 | 18.75 | 15.09 | 406 | 9693.000 | 9693.200 | 9438.000–9729.300 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.64 | 0.79 | 8.51 | 1.75 | 0.77 | 9.24 | 0/3 |
| Tokio | 1.70 | 1.80 | 8.99 | 1.55 | 0.74 | 9.18 | 0/3 |
| C++ epoll | 1.62 | 0.60 | 8.36 | 1.80 | 0.72 | 9.27 | 0/3 |
| libuv | 1.64 | 0.86 | 8.88 | 1.71 | 0.73 | 9.44 | 0/3 |
| Netty | 1.67 | 2.59 | 8.71 | 1.56 | 0.77 | 9.78 | 0/3 |
| Kestrel | 1.71 | 7.68 | 11.10 | 1.39 | 0.83 | 14.24 | 0/3 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.18 | 5.40 | 5.95 | 5.93–5.96 | 3/3 | 3.92 | 3.82 |
| Tokio | 3.33 | 4.95 | 9.82 | 9.82–9.84 | 0/3 | 7.66 | 7.53 |
| C++ epoll | 3.98 | 4.80 | 7.22 | 7.21–7.26 | 0/3 | 4.08 | 3.75 |
| libuv | 2.48 | 3.85 | 7.96 | 7.96–7.98 | 0/3 | 6.16 | 6.06 |
| Netty | 74.86 | 90.02 | 104.16 | 102.19–106.89 | 0/3 | 101.42 | 101.25 |
| Kestrel | 53.10 | 63.25 | 86.93 | 86.90–87.05 | 0/3 | 59.75 | 47.84 |
