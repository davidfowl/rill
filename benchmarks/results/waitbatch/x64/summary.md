# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Only the initialization of the Linux epoll event buffer changes. The candidate decodes the records written by the kernel without first clearing the full buffer.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 215.57 | 207.45–219.17 | 0/4 | 8.34 | 0.81 | 7.53 | 10.16 | 375 | 783 | 98.4% | 6.15 | 0.00 |
| Rill | 215.19 | 209.85–225.46 | 0/4 | 8.26 | 0.75 | 7.52 | 10.18 | 354 | 774 | 98.3% | 6.08 | 0.00 |
| Tokio | 206.98 | 205.60–211.76 | 0/4 | 8.91 | 1.30 | 7.63 | 10.36 | 339 | 540 | 98.5% | 9.67 | 0.00 |
| C++ epoll | 218.06 | 213.14–232.30 | 0/4 | 7.96 | 0.49 | 7.47 | 10.30 | 330 | 748 | 98.2% | 7.26 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 98.90 | 98.65–101.00 | 4/4 | 198.45 | 1.70 | 196.88 | 137.68 | 1149 | 2423 | 96.9% | 6.23 | 0.00 |
| Rill | 98.73 | 97.30–99.86 | 4/4 | 199.01 | 1.59 | 197.42 | 139.11 | 1225 | 2995 | 96.7% | 6.32 | 0.00 |
| Tokio | 101.26 | 99.78–103.17 | 4/4 | 190.53 | 1.95 | 188.65 | 138.40 | 1107 | 1724 | 97.8% | 4.14 | 0.00 |
| C++ epoll | 100.69 | 99.95–104.42 | 4/4 | 192.30 | 0.94 | 191.36 | 137.26 | 1162 | 2327 | 96.4% | 4.99 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.17 | 3.12–3.19 | 0/4 | 0.612 | 0.048 | 0.563 | 0.643 | 370 | 1584 | 96.9% | 5.31 | 0.00 |
| Rill | 3.19 | 3.19–3.23 | 0/4 | 0.609 | 0.048 | 0.560 | 0.641 | 366 | 1577 | 96.8% | 5.34 | 0.00 |
| Tokio | 3.20 | 3.18–3.20 | 0/4 | 0.605 | 0.051 | 0.554 | 0.643 | 448 | 1484 | 95.7% | 3.28 | 0.00 |
| C++ epoll | 3.27 | 3.26–3.28 | 0/4 | 0.578 | 0.026 | 0.551 | 0.641 | 502 | 1382 | 96.3% | 4.13 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 214.53 | 8.33 | 10.25 | 328 | 1586.750 | 1587.050 | 1509.700–1689.800 | 100.00% | 100.00% |
| Rill | 213.95 | 8.29 | 10.30 | 357 | 1598.800 | 1599.100 | 1422.400–1833.400 | 100.00% | 100.00% |
| Tokio | 207.84 | 8.90 | 10.25 | 343 | 1785.250 | 1785.550 | 1550.000–1847.300 | 100.00% | 100.00% |
| C++ epoll | 220.72 | 7.91 | 10.16 | 322 | 1491.550 | 1491.850 | 1316.700–1545.400 | 100.00% | 100.00% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 5.31 | 5.51 | 6.10 | 5.91–6.16 | 4/4 | 4.09 | 3.97 |
| Rill | 5.30 | 5.50 | 6.09 | 6.07–6.21 | 4/4 | 4.04 | 3.93 |
| Tokio | 3.16 | 4.79 | 9.67 | 9.64–9.74 | 0/4 | 7.66 | 7.54 |
| C++ epoll | 4.02 | 4.86 | 7.28 | 7.20–7.29 | 0/4 | 4.09 | 3.70 |
