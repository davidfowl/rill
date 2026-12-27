# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Both builds use the same runtime source. Rill before submits a ReadOnlyMemory slice. The candidate passes the array, offset and length directly.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 594.58 | 548.22–606.42 | 4/4 | 2.90 | 0.50 | 2.42 | 3.82 | 232 | 599 | 94.8% | 4.53 | 3.02 |
| Rill | 576.22 | 565.70–592.67 | 4/4 | 2.97 | 0.52 | 2.44 | 3.97 | 245 | 711 | 94.7% | 4.54 | 3.37 |
| Tokio | 578.06 | 445.01–588.56 | 4/4 | 3.13 | 0.90 | 2.25 | 3.78 | 236 | 565 | 95.8% | 8.37 | 2.54 |
| C++ epoll | 592.92 | 558.11–619.43 | 4/4 | 2.82 | 0.34 | 2.50 | 3.92 | 220 | 584 | 96.1% | 5.19 | 2.69 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 116.11 | 108.39–148.53 | 4/4 | 174.72 | 5.65 | 169.07 | 106.81 | 1223 | 3626 | 60.5% | 4.77 | 3.13 |
| Rill | 115.36 | 92.58–131.29 | 4/4 | 180.19 | 6.25 | 174.10 | 110.69 | 1219 | 3389 | 75.1% | 4.75 | 2.80 |
| Tokio | 126.01 | 111.59–140.59 | 4/4 | 163.49 | 6.00 | 157.49 | 98.61 | 1141 | 2814 | 72.7% | 2.82 | 3.00 |
| C++ epoll | 126.93 | 120.28–136.08 | 4/4 | 158.87 | 2.63 | 156.22 | 95.13 | 1090 | 3288 | 63.2% | 3.11 | 2.87 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 9.64 | 9.43–10.01 | 4/4 | 0.199 | 0.033 | 0.167 | 0.215 | 98 | 265 | 95.2% | 3.80 | 2.55 |
| Rill | 9.68 | 9.43–9.99 | 4/4 | 0.199 | 0.032 | 0.167 | 0.214 | 100 | 257 | 96.2% | 3.83 | 2.67 |
| Tokio | 9.48 | 8.67–10.01 | 4/4 | 0.203 | 0.039 | 0.166 | 0.219 | 103 | 262 | 97.4% | 2.07 | 2.67 |
| C++ epoll | 10.21 | 9.92–10.71 | 4/4 | 0.179 | 0.015 | 0.164 | 0.212 | 96 | 263 | 94.2% | 2.21 | 2.75 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 299.99 | 3.12 | 10.21 | 326 | 7.534 | 7.747 | 2.061–11.933 | 3.26% | 3.82% |
| Rill | 299.99 | 3.05 | 10.27 | 328 | 5.196 | 5.408 | 1.642–73.007 | 3.36% | 3.92% |
| Tokio | 299.98 | 3.83 | 9.45 | 365 | 9.910 | 10.122 | 4.770–21.193 | 7.46% | 8.41% |
| C++ epoll | 299.99 | 3.28 | 10.01 | 348 | 19.642 | 19.854 | 8.436–62.883 | 8.22% | 9.05% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.74 | 3.94 | 4.53 | 4.40–4.53 | 4/4 | 3.72 | 3.63 |
| Rill | 3.80 | 4.00 | 4.58 | 4.53–4.59 | 4/4 | 3.77 | 3.68 |
| Tokio | 1.89 | 3.53 | 8.40 | 8.40–8.42 | 0/4 | 7.63 | 7.56 |
| C++ epoll | 1.94 | 2.77 | 5.19 | 5.18–5.19 | 4/4 | 4.11 | 3.70 |
