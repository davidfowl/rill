# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before uses the previous relative deadline conversion in the same source tree. The HTTP and Redis runs provide controls without per-request idle resets.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 644.13 | 633.12–649.10 | 4/4 | 2.96 | 0.42 | 2.55 | 3.23 | 122 | 141 | 98.0% | 5.41 | 0.00 |
| Rill | 641.97 | 612.51–651.09 | 4/4 | 2.96 | 0.42 | 2.54 | 3.26 | 123 | 140 | 97.9% | 5.42 | 0.00 |
| Tokio | 620.91 | 606.49–634.33 | 4/4 | 3.08 | 0.58 | 2.49 | 3.35 | 126 | 146 | 97.9% | 9.13 | 0.00 |
| C++ epoll | 668.93 | 663.72–676.00 | 4/4 | 2.73 | 0.23 | 2.49 | 3.23 | 117 | 133 | 98.0% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 139.55 | 137.94–139.96 | 4/4 | 150.63 | 1.43 | 149.12 | 89.15 | 713 | 986 | 98.4% | 5.45 | 0.00 |
| Rill | 139.49 | 138.58–140.48 | 4/4 | 150.33 | 1.43 | 148.90 | 89.49 | 730 | 1135 | 97.4% | 5.44 | 0.00 |
| Tokio | 138.71 | 136.11–139.96 | 4/4 | 151.62 | 1.53 | 149.88 | 89.05 | 748 | 1236 | 97.3% | 3.41 | 0.00 |
| C++ epoll | 140.29 | 139.66–141.39 | 4/4 | 149.77 | 0.82 | 148.94 | 88.54 | 703 | 980 | 98.0% | 4.51 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 8.84 | 8.81–8.88 | 4/4 | 0.217 | 0.030 | 0.188 | 0.234 | 202 | 953 | 95.4% | 4.50 | 0.00 |
| Rill | 8.85 | 8.81–8.87 | 4/4 | 0.217 | 0.029 | 0.188 | 0.234 | 216 | 965 | 96.0% | 4.50 | 0.00 |
| Tokio | 8.91 | 8.86–9.04 | 4/4 | 0.213 | 0.028 | 0.185 | 0.235 | 253 | 1056 | 94.1% | 2.58 | 0.00 |
| C++ epoll | 9.22 | 9.20–9.28 | 4/4 | 0.201 | 0.013 | 0.187 | 0.233 | 203 | 1027 | 93.5% | 3.60 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 299.99 | 3.16 | 10.15 | 221 | 0.047 | 0.261 | 0.257–16.067 | 0.49% | 0.55% |
| Rill | 299.98 | 3.14 | 10.15 | 222 | 0.862 | 1.075 | 0.261–2.159 | 0.93% | 1.00% |
| Tokio | 299.98 | 3.31 | 9.99 | 220 | 0.049 | 0.262 | 0.261–0.266 | 0.35% | 0.42% |
| C++ epoll | 299.99 | 2.96 | 10.34 | 219 | 0.043 | 0.257 | 0.252–0.259 | 0.39% | 0.47% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.63 | 4.83 | 5.41 | 5.40–5.41 | 4/4 | 3.90 | 3.82 |
| Rill | 4.63 | 4.83 | 5.41 | 5.41–5.42 | 4/4 | 3.90 | 3.82 |
| Tokio | 2.63 | 4.26 | 9.13 | 9.13–9.14 | 0/4 | 7.63 | 7.54 |
| C++ epoll | 3.53 | 4.36 | 6.78 | 6.77–6.78 | 4/4 | 4.12 | 3.78 |
