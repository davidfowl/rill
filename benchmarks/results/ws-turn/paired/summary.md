# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before uses the previous scheduler in the same source tree. Both versions enable FinishReadyBatch. The candidate keeps a new batch in the poll buffer when the run queue is empty.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 287.07 | 275.16–351.15 | 0/4 | 5.64 | 0.71 | 4.92 | 8.25 | 256 | 364 | 97.2% | 5.41 | 0.00 |
| Rill | 319.39 | 283.22–347.26 | 0/4 | 5.55 | 0.67 | 4.86 | 6.98 | 233 | 337 | 97.8% | 5.41 | 0.00 |
| Tokio | 286.04 | 267.16–344.86 | 0/4 | 5.73 | 0.94 | 4.84 | 8.20 | 255 | 374 | 98.2% | 9.13 | 0.00 |
| C++ epoll | 318.54 | 293.27–362.21 | 0/4 | 5.37 | 0.33 | 5.04 | 7.17 | 239 | 366 | 97.3% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 101.62 | 99.79–103.51 | 4/4 | 164.29 | 3.89 | 160.46 | 164.44 | 1570 | 1929 | 94.5% | 5.50 | 0.00 |
| Rill | 101.63 | 99.65–103.79 | 4/4 | 164.14 | 3.92 | 160.30 | 164.35 | 1590 | 1926 | 94.0% | 5.51 | 0.00 |
| Tokio | 101.94 | 100.38–103.24 | 4/4 | 164.15 | 5.65 | 158.50 | 163.25 | 1568 | 1914 | 93.8% | 3.47 | 0.00 |
| C++ epoll | 102.61 | 101.34–104.46 | 4/4 | 161.04 | 1.81 | 159.41 | 163.97 | 1570 | 1924 | 93.3% | 4.57 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.40 | 3.33–3.45 | 0/4 | 0.541 | 0.059 | 0.482 | 0.630 | 681 | 1299 | 86.6% | 4.57 | 0.00 |
| Rill | 3.69 | 3.27–3.72 | 0/4 | 0.533 | 0.056 | 0.477 | 0.548 | 570 | 1335 | 88.6% | 4.55 | 0.00 |
| Tokio | 3.44 | 3.39–3.74 | 0/4 | 0.536 | 0.062 | 0.473 | 0.624 | 631 | 1291 | 87.3% | 2.64 | 0.00 |
| C++ epoll | 3.57 | 3.32–3.77 | 0/4 | 0.524 | 0.026 | 0.498 | 0.590 | 648 | 1335 | 88.0% | 3.65 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 291.02 | 5.57 | 8.15 | 256 | 153.755 | 153.964 | 4.115–293.700 | 83.24% | 84.06% |
| Rill | 293.62 | 5.54 | 8.07 | 251 | 147.260 | 147.469 | 3.028–235.500 | 85.26% | 86.16% |
| Tokio | 284.70 | 5.74 | 8.26 | 258 | 238.750 | 238.950 | 5.476–359.700 | 100.00% | 100.00% |
| C++ epoll | 298.83 | 5.30 | 8.08 | 246 | 38.196 | 38.409 | 10.948–171.500 | 50.89% | 53.16% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.63 | 4.83 | 5.41 | 5.41–5.42 | 4/4 | 3.87 | 3.76 |
| Rill | 4.63 | 4.83 | 5.41 | 5.40–5.42 | 4/4 | 3.87 | 3.76 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.14–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.77–6.78 | 4/4 | 4.09 | 3.71 |
