# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 433.96 | 429.64–435.97 | 3/3 | 4.38 | 0.42 | 3.97 | 3.98 | 109 | 129 | 99.1% | 5.23 | 0.00 |
| Tokio | 372.33 | 370.79–373.24 | 0/3 | 4.94 | 0.78 | 4.18 | 4.07 | 113 | 152 | 99.5% | 9.19 | 0.00 |
| C++ epoll | 470.19 | 466.19–472.69 | 3/3 | 4.09 | 0.23 | 3.85 | 3.92 | 100 | 158 | 98.9% | 6.74 | 0.00 |
| libuv | 435.33 | 429.86–438.04 | 3/3 | 4.36 | 0.31 | 4.06 | 3.97 | 109 | 141 | 98.4% | 7.59 | 0.00 |
| Netty | 352.53 | 344.07–354.91 | 0/3 | 5.37 | 1.25 | 4.19 | 4.08 | 138 | 250 | 99.1% | 222.14 | 0.00 |
| Kestrel | 224.29 | 222.76–224.76 | 0/3 | 8.89 | 3.13 | 5.77 | 4.64 | 227 | 575 | 98.6% | 81.59 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 142.11 | 141.78–142.14 | 3/3 | 117.45 | 0.59 | 116.86 | 117.38 | 815 | 1325 | 85.8% | 5.35 | 0.00 |
| Tokio | 142.26 | 141.01–143.42 | 3/3 | 117.48 | 1.02 | 116.59 | 117.65 | 842 | 1130 | 95.7% | 3.52 | 0.00 |
| C++ epoll | 151.89 | 143.03–154.67 | 3/3 | 109.06 | 0.28 | 108.78 | 109.24 | 1099 | 1275 | 25.0% | 4.53 | 0.00 |
| libuv | 142.56 | 138.14–145.48 | 3/3 | 117.08 | 0.44 | 116.64 | 116.92 | 886 | 2362 | 88.3% | 2.99 | 0.00 |
| Netty | 140.41 | 138.27–141.23 | 3/3 | 118.88 | 2.43 | 116.10 | 118.85 | 715 | 1765 | 97.5% | 87.45 | 0.00 |
| Kestrel | 54.36 | 54.31–54.61 | 0/3 | 301.62 | 125.90 | 175.66 | 139.12 | 2497 | 4209 | 96.7% | 71.71 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.62 | 5.48–5.65 | 3/3 | 0.339 | 0.029 | 0.311 | 0.353 | 124 | 263 | 83.5% | 4.41 | 0.00 |
| Tokio | 5.19 | 5.18–5.19 | 3/3 | 0.363 | 0.045 | 0.318 | 0.365 | 128 | 146 | 98.2% | 2.67 | 0.00 |
| C++ epoll | 5.62 | 5.62–5.63 | 3/3 | 0.323 | 0.013 | 0.310 | 0.355 | 134 | 173 | 58.7% | 3.63 | 0.00 |
| libuv | 5.60 | 5.57–5.61 | 3/3 | 0.334 | 0.018 | 0.316 | 0.356 | 127 | 240 | 87.8% | 2.11 | 0.00 |
| Netty | 5.27 | 5.26–5.27 | 3/3 | 0.378 | 0.066 | 0.311 | 0.366 | 88 | 162 | 96.2% | 186.30 | 0.00 |
| Kestrel | 2.91 | 2.86–3.07 | 0/3 | 0.685 | 0.255 | 0.430 | 0.398 | 265 | 3076 | 98.5% | 59.55 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 299.99 | 4.74 | 6.60 | 106 | 2.826 | 2.932 | 1.101–7.036 | 2.51% | 2.66% |
| Tokio | 299.99 | 5.76 | 6.64 | 106 | 0.682 | 0.789 | 0.205–2.632 | 1.15% | 1.26% |
| C++ epoll | 299.99 | 4.55 | 6.63 | 106 | 1.161 | 1.268 | 1.075–1.292 | 1.34% | 1.45% |
| libuv | 299.99 | 4.77 | 6.63 | 106 | 1.078 | 1.185 | 1.151–1.259 | 1.39% | 1.52% |
| Netty | 299.99 | 5.54 | 6.43 | 128 | 6.299 | 6.406 | 5.025–7.331 | 8.75% | 9.08% |
| Kestrel | 220.96 | 9.05 | 4.85 | 238 | 1432.900 | 1433.000 | 1420.800–1462.300 | 100.00% | 100.00% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.47 | 4.69 | 5.24 | 5.23–5.25 | 3/3 | 3.69 | 3.58 |
| Tokio | 2.69 | 4.31 | 9.19 | 9.19–9.19 | 0/3 | 7.53 | 7.40 |
| C++ epoll | 3.52 | 4.33 | 6.75 | 6.74–6.75 | 3/3 | 4.10 | 3.71 |
| libuv | 2.11 | 3.48 | 7.59 | 7.59–7.59 | 0/3 | 6.17 | 6.06 |
| Netty | 72.29 | 84.19 | 91.46 | 91.33–97.13 | 0/3 | 89.48 | 89.34 |
| Kestrel | 53.61 | 61.45 | 80.38 | 80.32–80.42 | 0/3 | 58.77 | 43.25 |
