# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before looks up the connection to dequeue it, then looks it up again to run the turn. The candidate reuses one lookup for both operations when stealing is disabled. Both use the same intrusive FIFO.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 261.76 | 253.97–268.03 | 0/4 | 5.86 | 0.72 | 5.13 | 9.36 | 279 | 363 | 98.1% | 5.42 | 0.00 |
| Rill | 264.55 | 256.42–268.11 | 0/4 | 5.76 | 0.67 | 5.09 | 9.31 | 276 | 377 | 97.7% | 5.41 | 0.00 |
| Tokio | 250.76 | 245.35–255.14 | 0/4 | 6.14 | 1.06 | 5.09 | 9.77 | 292 | 401 | 98.4% | 9.13 | 0.00 |
| C++ epoll | 267.42 | 250.90–276.66 | 0/4 | 5.60 | 0.36 | 5.24 | 9.31 | 281 | 443 | 98.2% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 97.98 | 96.22–101.34 | 4/4 | 167.48 | 3.87 | 163.82 | 173.54 | 1602 | 1975 | 98.2% | 5.51 | 0.00 |
| Rill | 99.56 | 97.81–100.87 | 4/4 | 164.48 | 3.76 | 160.38 | 171.31 | 1588 | 1932 | 97.0% | 5.51 | 0.00 |
| Tokio | 99.52 | 97.25–101.26 | 4/4 | 165.41 | 5.37 | 160.08 | 170.09 | 1593 | 1895 | 96.1% | 3.47 | 0.00 |
| C++ epoll | 100.59 | 98.76–102.83 | 4/4 | 161.67 | 1.76 | 160.00 | 170.39 | 1580 | 1897 | 96.8% | 4.57 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.17 | 3.16–3.31 | 0/4 | 0.555 | 0.059 | 0.495 | 0.700 | 730 | 1357 | 87.6% | 4.56 | 0.00 |
| Rill | 3.20 | 3.19–3.25 | 0/4 | 0.545 | 0.059 | 0.487 | 0.695 | 611 | 1342 | 86.4% | 4.57 | 0.00 |
| Tokio | 3.18 | 3.15–3.19 | 0/4 | 0.557 | 0.067 | 0.488 | 0.700 | 660 | 1357 | 87.5% | 2.64 | 0.00 |
| C++ epoll | 3.22 | 3.20–3.30 | 0/4 | 0.536 | 0.027 | 0.509 | 0.694 | 706 | 1393 | 89.4% | 3.67 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 249.54 | 5.99 | 9.95 | 298 | 830.000 | 830.300 | 702.300–950.300 | 100.00% | 100.00% |
| Rill | 252.19 | 5.95 | 9.90 | 288 | 777.200 | 777.500 | 495.300–919.500 | 100.00% | 100.00% |
| Tokio | 243.53 | 6.28 | 10.11 | 298 | 934.000 | 934.250 | 697.500–1022.500 | 100.00% | 100.00% |
| C++ epoll | 259.26 | 5.72 | 9.59 | 285 | 622.550 | 622.850 | 495.100–778.300 | 100.00% | 100.00% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.63 | 4.83 | 5.41 | 5.41–5.42 | 4/4 | 3.87 | 3.75 |
| Rill | 4.63 | 4.83 | 5.41 | 5.40–5.42 | 4/4 | 3.87 | 3.76 |
| Tokio | 2.63 | 4.26 | 9.13 | 9.13–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.53 | 4.35 | 6.78 | 6.77–6.78 | 4/4 | 4.09 | 3.71 |
