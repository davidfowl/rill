# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Both builds use the same runtime source. Rill before submits a ReadOnlyMemory slice. The candidate passes the array, offset and length directly.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 604.79 | 602.43–607.08 | 4/4 | 3.11 | 0.46 | 2.66 | 3.48 | 116 | 147 | 96.8% | 5.41 | 0.00 |
| Rill | 609.17 | 606.28–609.67 | 4/4 | 3.08 | 0.44 | 2.64 | 3.47 | 113 | 146 | 96.6% | 5.41 | 0.00 |
| Tokio | 597.33 | 594.58–599.19 | 4/4 | 3.15 | 0.59 | 2.57 | 3.53 | 116 | 153 | 96.7% | 9.13 | 0.00 |
| C++ epoll | 632.63 | 613.23–635.72 | 4/4 | 2.84 | 0.25 | 2.59 | 3.47 | 109 | 144 | 97.6% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 139.65 | 138.58–140.90 | 4/4 | 149.63 | 1.44 | 148.20 | 89.83 | 758 | 1068 | 96.2% | 5.50 | 0.00 |
| Rill | 139.33 | 138.71–139.45 | 4/4 | 151.00 | 1.58 | 149.49 | 89.62 | 770 | 1116 | 96.4% | 5.51 | 0.00 |
| Tokio | 139.56 | 138.38–140.89 | 4/4 | 150.71 | 1.86 | 148.99 | 89.25 | 708 | 838 | 98.5% | 3.47 | 0.00 |
| C++ epoll | 139.44 | 139.25–140.26 | 4/4 | 150.99 | 0.98 | 149.86 | 88.80 | 723 | 1065 | 96.6% | 4.57 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 8.58 | 8.56–8.59 | 4/4 | 0.223 | 0.031 | 0.192 | 0.243 | 235 | 1034 | 94.6% | 4.57 | 0.00 |
| Rill | 8.64 | 8.54–8.67 | 4/4 | 0.221 | 0.031 | 0.190 | 0.242 | 190 | 952 | 94.8% | 4.56 | 0.00 |
| Tokio | 8.66 | 8.58–8.79 | 4/4 | 0.219 | 0.030 | 0.188 | 0.243 | 227 | 1028 | 94.3% | 2.64 | 0.00 |
| C++ epoll | 8.90 | 8.82–8.97 | 4/4 | 0.207 | 0.015 | 0.192 | 0.242 | 218 | 1060 | 94.4% | 3.67 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 299.99 | 3.12 | 10.19 | 217 | 0.151 | 0.363 | 0.256–1.414 | 0.49% | 0.68% |
| Rill | 299.99 | 3.08 | 10.22 | 217 | 0.044 | 0.257 | 0.256–0.258 | 0.40% | 0.46% |
| Tokio | 299.99 | 3.17 | 10.14 | 217 | 0.045 | 0.259 | 0.258–0.260 | 0.30% | 0.38% |
| C++ epoll | 299.99 | 2.84 | 10.44 | 217 | 0.040 | 0.254 | 0.251–2.877 | 0.40% | 0.46% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.63 | 4.83 | 5.42 | 5.41–5.42 | 4/4 | 3.87 | 3.76 |
| Rill | 4.63 | 4.83 | 5.42 | 5.41–5.42 | 4/4 | 3.87 | 3.76 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.14–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.53 | 4.36 | 6.78 | 6.78–6.78 | 4/4 | 4.09 | 3.71 |
