# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 444.52 | 444.35–449.40 | 3/3 | 4.27 | 0.42 | 3.85 | 3.88 | 107 | 138 | 99.3% | 5.22 | 0.00 |
| Tokio | 375.56 | 373.94–378.10 | 0/3 | 4.88 | 0.73 | 4.17 | 4.01 | 112 | 158 | 99.2% | 9.19 | 0.00 |
| C++ epoll | 472.22 | 470.74–478.81 | 3/3 | 4.03 | 0.23 | 3.79 | 3.84 | 100 | 148 | 98.9% | 6.75 | 0.00 |
| libuv | 441.08 | 437.68–441.08 | 3/3 | 4.31 | 0.30 | 4.02 | 3.93 | 108 | 161 | 98.6% | 7.59 | 0.00 |
| Netty | 357.68 | 351.14–361.85 | 0/3 | 5.24 | 1.18 | 4.12 | 4.06 | 135 | 264 | 99.4% | 222.42 | 0.00 |
| Kestrel | 226.31 | 225.69–226.60 | 0/3 | 8.81 | 3.06 | 5.78 | 4.73 | 222 | 577 | 99.5% | 81.74 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 160.46 | 159.12–160.75 | 3/3 | 104.02 | 0.65 | 103.50 | 103.20 | 728 | 1433 | 77.2% | 5.35 | 0.00 |
| Tokio | 155.12 | 154.04–160.17 | 3/3 | 106.25 | 0.95 | 105.31 | 105.29 | 805 | 1132 | 94.5% | 3.52 | 0.00 |
| C++ epoll | 129.85 | 128.01–157.40 | 3/3 | 104.80 | 0.32 | 104.48 | 106.18 | 1216 | 1491 | 20.9% | 4.53 | 0.00 |
| libuv | 158.10 | 157.70–159.52 | 3/3 | 105.70 | 0.53 | 105.44 | 104.65 | 734 | 1047 | 87.5% | 3.00 | 0.00 |
| Netty | 156.62 | 154.61–159.14 | 3/3 | 106.30 | 1.98 | 104.02 | 104.95 | 655 | 2113 | 97.4% | 87.32 | 0.00 |
| Kestrel | 58.08 | 57.62–58.27 | 0/3 | 284.46 | 114.25 | 169.83 | 127.31 | 2169 | 3893 | 96.6% | 71.36 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.60 | 5.60–5.64 | 3/3 | 0.337 | 0.029 | 0.306 | 0.356 | 124 | 215 | 86.8% | 4.41 | 0.00 |
| Tokio | 5.18 | 5.08–5.21 | 3/3 | 0.364 | 0.044 | 0.321 | 0.368 | 117 | 143 | 97.3% | 2.68 | 0.00 |
| C++ epoll | 5.55 | 5.47–5.61 | 3/3 | 0.322 | 0.014 | 0.308 | 0.360 | 128 | 194 | 80.0% | 3.64 | 0.00 |
| libuv | 5.58 | 5.58–5.60 | 3/3 | 0.332 | 0.019 | 0.313 | 0.357 | 127 | 219 | 77.5% | 2.11 | 0.00 |
| Netty | 5.26 | 5.25–5.32 | 3/3 | 0.378 | 0.068 | 0.310 | 0.366 | 92 | 177 | 94.1% | 183.60 | 0.00 |
| Kestrel | 2.97 | 2.97–2.99 | 0/3 | 0.672 | 0.233 | 0.438 | 0.406 | 263 | 3078 | 98.6% | 59.21 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 299.99 | 4.63 | 6.64 | 107 | 0.781 | 0.885 | 0.787–1.433 | 1.16% | 1.27% |
| Tokio | 299.99 | 5.65 | 6.63 | 106 | 0.927 | 1.034 | 0.444–1.052 | 1.30% | 1.39% |
| C++ epoll | 299.99 | 4.42 | 6.64 | 107 | 0.789 | 0.895 | 0.462–1.610 | 1.16% | 1.25% |
| libuv | 299.99 | 4.63 | 6.63 | 107 | 1.093 | 1.200 | 1.170–1.586 | 1.38% | 1.46% |
| Netty | 299.99 | 5.36 | 6.52 | 118 | 4.291 | 4.398 | 4.322–5.623 | 5.22% | 5.50% |
| Kestrel | 225.53 | 8.90 | 4.72 | 229 | 1349.300 | 1349.400 | 1288.400–1379.500 | 99.98% | 99.99% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.47 | 4.69 | 5.24 | 5.24–5.25 | 3/3 | 3.70 | 3.58 |
| Tokio | 2.69 | 4.31 | 9.19 | 9.18–9.19 | 0/3 | 7.53 | 7.40 |
| C++ epoll | 3.52 | 4.33 | 6.75 | 6.75–6.75 | 3/3 | 4.10 | 3.71 |
| libuv | 2.11 | 3.48 | 7.59 | 7.59–7.59 | 0/3 | 6.17 | 6.06 |
| Netty | 72.27 | 84.20 | 96.25 | 93.06–96.63 | 0/3 | 94.33 | 94.19 |
| Kestrel | 53.60 | 61.48 | 80.44 | 80.41–80.67 | 0/3 | 58.83 | 43.21 |
