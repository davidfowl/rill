# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The candidate requests inline consumption, output range checks and common deadline conversions. Only IProtocol.cs differs between Rill builds. The scheduled test uses pooled groups of 16 with a paced primer. The saturation test refills one slot at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 662.70 | 661.00–664.11 | 4/4 | 2.88 | 0.38 | 2.49 | 3.14 | 104 | 132 | 98.2% | 5.48 | 0.00 |
| Rill | 661.73 | 660.26–664.45 | 4/4 | 2.88 | 0.39 | 2.49 | 3.14 | 104 | 131 | 97.9% | 5.48 | 0.00 |
| Tokio | 649.60 | 648.14–651.42 | 4/4 | 2.97 | 0.53 | 2.45 | 3.17 | 105 | 132 | 98.1% | 9.13 | 0.00 |
| C++ epoll | 687.45 | 683.47–689.56 | 4/4 | 2.67 | 0.22 | 2.46 | 3.13 | 100 | 128 | 97.9% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 138.00 | 137.29–138.31 | 4/4 | 153.24 | 1.37 | 151.80 | 88.46 | 728 | 1242 | 97.7% | 5.57 | 0.00 |
| Rill | 138.27 | 137.83–138.83 | 4/4 | 153.03 | 1.29 | 151.74 | 88.73 | 736 | 1165 | 97.2% | 5.57 | 0.00 |
| Tokio | 138.73 | 138.40–138.96 | 4/4 | 152.96 | 1.51 | 151.45 | 88.31 | 661 | 914 | 98.9% | 3.47 | 0.00 |
| C++ epoll | 138.56 | 138.46–138.83 | 4/4 | 153.59 | 0.83 | 152.83 | 87.83 | 683 | 1111 | 97.4% | 4.56 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 9.01 | 8.91–9.06 | 4/4 | 0.213 | 0.028 | 0.185 | 0.231 | 174 | 890 | 95.0% | 4.63 | 0.00 |
| Rill | 9.03 | 8.97–9.07 | 4/4 | 0.212 | 0.028 | 0.184 | 0.230 | 180 | 916 | 94.5% | 4.63 | 0.00 |
| Tokio | 9.06 | 8.95–9.09 | 4/4 | 0.209 | 0.026 | 0.182 | 0.231 | 192 | 995 | 94.5% | 2.64 | 0.00 |
| C++ epoll | 9.22 | 9.12–9.27 | 4/4 | 0.201 | 0.014 | 0.188 | 0.232 | 264 | 1079 | 94.5% | 3.67 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 314.99 | 2.87 | 9.82 | 90 | 0.048 | 0.138 | 0.138–0.138 | 0.00% | 0.02% |
| Rill | 314.99 | 2.86 | 9.82 | 90 | 0.048 | 0.138 | 0.137–0.139 | 0.00% | 0.03% |
| Tokio | 314.99 | 2.95 | 9.73 | 92 | 0.048 | 0.140 | 0.139–0.140 | 0.00% | 0.03% |
| C++ epoll | 314.99 | 2.64 | 10.03 | 86 | 0.048 | 0.134 | 0.134–0.134 | 0.01% | 0.02% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.70 | 4.90 | 5.48 | 5.47–5.48 | 4/4 | 3.93 | 3.82 |
| Rill | 4.70 | 4.90 | 5.48 | 5.46–5.48 | 4/4 | 3.93 | 3.82 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.12–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.77–6.78 | 4/4 | 4.09 | 3.71 |
