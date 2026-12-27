# Shared CPU mask

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. The client and each server share four logical CPUs under SCHED_OTHER. Workers use their native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 197.63 | 178.67–202.46 | 0/3 | 8.64 | 0.91 | 7.77 | 11.05 | 660 | 980 | 97.7% | 5.41 | 0.00 |
| Tokio | 198.02 | 194.12–203.68 | 0/3 | 7.82 | 1.17 | 6.65 | 9.28 | 997 | 1681 | 98.0% | 9.23 | 0.00 |
| C++ epoll | 195.05 | 190.97–200.40 | 0/3 | 8.55 | 0.54 | 8.01 | 11.67 | 585 | 891 | 95.0% | 6.78 | 0.00 |
| libuv | 182.46 | 177.57–203.75 | 0/3 | 8.59 | 0.82 | 7.78 | 10.75 | 650 | 982 | 98.5% | 7.83 | 0.00 |
| Netty | 138.60 | 135.51–140.64 | 0/3 | 13.15 | 3.15 | 9.92 | 11.84 | 1040 | 1426 | 98.5% | 140.67 | 0.00 |
| Kestrel | 117.14 | 108.37–121.73 | 0/3 | 19.53 | 6.96 | 12.57 | 13.32 | 1229 | 2408 | 94.9% | 82.10 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 96.87 | 95.74–97.83 | 3/3 | 170.34 | 3.86 | 166.10 | 174.56 | 1632 | 2429 | 74.7% | 5.50 | 0.00 |
| Tokio | 92.38 | 89.15–93.57 | 3/3 | 175.45 | 4.54 | 170.91 | 175.94 | 2052 | 3140 | 98.2% | 3.55 | 0.00 |
| C++ epoll | 97.43 | 94.65–99.59 | 3/3 | 168.08 | 1.55 | 166.14 | 174.22 | 1885 | 3085 | 44.1% | 4.56 | 0.00 |
| libuv | 97.77 | 93.51–97.78 | 3/3 | 168.75 | 3.22 | 165.54 | 172.75 | 1688 | 2404 | 80.1% | 3.12 | 0.00 |
| Netty | 92.72 | 89.11–92.84 | 3/3 | 184.97 | 13.65 | 171.19 | 174.87 | 1758 | 2619 | 80.0% | 101.57 | 0.00 |
| Kestrel | 57.61 | 55.56–57.73 | 0/3 | 391.94 | 185.24 | 206.99 | 179.53 | 2680 | 3982 | 96.6% | 72.09 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 2.83 | 2.80–3.04 | 0/3 | 0.656 | 0.061 | 0.599 | 0.745 | 555 | 1319 | 51.7% | 4.56 | 0.00 |
| Tokio | 2.53 | 2.53–2.57 | 0/3 | 0.625 | 0.077 | 0.549 | 0.713 | 507 | 1155 | 97.6% | 2.70 | 0.00 |
| C++ epoll | 2.94 | 2.74–3.06 | 0/3 | 0.644 | 0.027 | 0.616 | 0.738 | 570 | 1262 | 28.4% | 3.67 | 0.00 |
| libuv | 2.90 | 2.83–2.91 | 0/3 | 0.663 | 0.045 | 0.618 | 0.718 | 554 | 1319 | 52.1% | 2.23 | 0.00 |
| Netty | 2.43 | 2.42–2.48 | 0/3 | 0.863 | 0.164 | 0.698 | 0.765 | 644 | 1436 | 68.2% | 123.74 | 0.00 |
| Kestrel | 1.85 | 1.78–1.87 | 0/3 | 1.261 | 0.366 | 0.895 | 0.885 | 1031 | 2420 | 75.9% | 59.36 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 185.39 | 8.72 | 11.15 | 629 | 2556.600 | 2556.800 | 2111.600–2583.200 | 100.00% | 100.00% |
| Tokio | 189.04 | 7.87 | 10.12 | 1186 | 2358.000 | 2358.400 | 1993.600–2500.100 | 100.00% | 100.00% |
| C++ epoll | 200.87 | 8.43 | 11.18 | 601 | 1978.500 | 1978.800 | 1951.600–2450.900 | 100.00% | 100.00% |
| libuv | 184.53 | 8.47 | 10.49 | 700 | 2515.500 | 2515.800 | 2403.200–2789.300 | 100.00% | 100.00% |
| Netty | 138.06 | 13.02 | 11.03 | 1035 | 4552.100 | 4552.500 | 4258.800–4638.200 | 100.00% | 100.00% |
| Kestrel | 116.22 | 19.52 | 13.31 | 1293 | 6318.800 | 6319.000 | 6175.800–6937.600 | 100.00% | 100.00% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.61 | 4.82 | 5.40 | 5.40–5.41 | 3/3 | 3.87 | 3.75 |
| Tokio | 2.73 | 4.35 | 9.22 | 9.21–9.23 | 0/3 | 7.57 | 7.44 |
| C++ epoll | 3.54 | 4.37 | 6.78 | 6.77–6.78 | 3/3 | 4.13 | 3.75 |
| libuv | 2.21 | 3.63 | 7.82 | 7.81–7.83 | 0/3 | 6.40 | 6.29 |
| Netty | 73.34 | 93.24 | 114.78 | 111.88–117.64 | 0/3 | 112.80 | 112.66 |
| Kestrel | 53.85 | 61.86 | 81.17 | 80.71–81.19 | 0/3 | 59.40 | 43.66 |
