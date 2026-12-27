# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The candidate skips publication when an owner has an unchanged read watch and no outstanding timer hint. Both builds use the same single lookup to dequeue a connection.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 539.34 | 526.25–620.31 | 4/4 | 3.11 | 0.53 | 2.58 | 4.31 | 239 | 887 | 94.9% | 4.54 | 3.19 |
| Rill | 528.70 | 498.44–607.62 | 4/4 | 3.13 | 0.54 | 2.57 | 4.41 | 255 | 992 | 92.9% | 4.54 | 3.54 |
| Tokio | 510.22 | 454.69–536.43 | 4/4 | 3.51 | 0.97 | 2.52 | 4.33 | 251 | 718 | 95.5% | 8.40 | 2.69 |
| C++ epoll | 567.09 | 528.44–658.19 | 4/4 | 2.92 | 0.33 | 2.55 | 4.15 | 235 | 659 | 94.0% | 5.19 | 2.69 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 140.17 | 125.07–145.42 | 4/4 | 140.15 | 4.41 | 136.11 | 99.76 | 1086 | 2923 | 58.6% | 4.75 | 2.95 |
| Rill | 119.76 | 97.21–124.93 | 4/4 | 168.16 | 5.43 | 162.74 | 106.97 | 1260 | 3462 | 67.4% | 4.75 | 3.17 |
| Tokio | 131.88 | 127.24–136.07 | 4/4 | 151.37 | 6.22 | 144.92 | 101.26 | 1090 | 2607 | 67.7% | 2.90 | 2.72 |
| C++ epoll | 130.19 | 122.42–141.61 | 4/4 | 151.80 | 2.70 | 149.11 | 101.39 | 1168 | 2847 | 54.8% | 3.10 | 2.87 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 9.92 | 9.52–10.08 | 4/4 | 0.193 | 0.032 | 0.162 | 0.209 | 98 | 253 | 93.6% | 3.82 | 2.17 |
| Rill | 9.74 | 9.33–10.13 | 4/4 | 0.197 | 0.031 | 0.167 | 0.213 | 98 | 245 | 96.8% | 3.81 | 2.50 |
| Tokio | 9.82 | 9.46–10.09 | 4/4 | 0.196 | 0.035 | 0.160 | 0.211 | 100 | 296 | 94.5% | 2.08 | 2.82 |
| C++ epoll | 10.20 | 9.65–10.41 | 4/4 | 0.181 | 0.016 | 0.165 | 0.211 | 97 | 249 | 93.8% | 2.21 | 2.40 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 299.98 | 3.09 | 10.22 | 335 | 7.706 | 7.918 | 2.048–24.984 | 3.96% | 4.59% |
| Rill | 299.99 | 3.11 | 10.19 | 324 | 11.329 | 11.541 | 4.742–16.607 | 4.60% | 5.22% |
| Tokio | 299.98 | 3.58 | 9.73 | 345 | 11.818 | 12.028 | 1.559–37.965 | 4.93% | 5.72% |
| C++ epoll | 299.99 | 3.15 | 10.14 | 334 | 16.467 | 16.680 | 1.443–53.770 | 5.89% | 6.65% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.77 | 3.97 | 4.56 | 4.53–4.59 | 4/4 | 3.75 | 3.66 |
| Rill | 3.72 | 3.92 | 4.50 | 4.46–4.54 | 4/4 | 3.69 | 3.60 |
| Tokio | 1.90 | 3.53 | 8.41 | 8.38–8.48 | 0/4 | 7.63 | 7.57 |
| C++ epoll | 1.94 | 2.77 | 5.19 | 5.18–5.19 | 4/4 | 4.11 | 3.70 |
