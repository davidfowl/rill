# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 200.86 | 193.34–219.72 | 0/3 | 8.51 | 0.81 | 7.70 | 9.91 | 185 | 314 | 98.9% | 5.80 | 0.00 |
| Tokio | 210.75 | 203.07–219.26 | 0/3 | 8.86 | 1.41 | 7.45 | 9.44 | 178 | 310 | 99.0% | 9.83 | 0.00 |
| C++ epoll | 224.64 | 196.01–228.25 | 0/3 | 7.92 | 0.51 | 7.42 | 8.86 | 173 | 313 | 98.6% | 7.23 | 0.00 |
| libuv | 222.67 | 209.44–240.39 | 0/3 | 8.38 | 0.79 | 7.59 | 8.90 | 196 | 331 | 99.1% | 7.98 | 0.00 |
| Netty | 197.19 | 197.18–208.64 | 0/3 | 9.63 | 2.26 | 7.38 | 9.87 | 232 | 710 | 99.0% | 133.09 | 0.00 |
| Kestrel | 138.51 | 135.87–138.59 | 0/3 | 14.40 | 4.47 | 9.87 | 12.03 | 450 | 1083 | 98.5% | 81.36 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 99.92 | 99.17–100.23 | 3/3 | 167.25 | 1.05 | 166.41 | 129.46 | 1087 | 1754 | 65.0% | 5.95 | 0.00 |
| Tokio | 103.40 | 100.73–104.96 | 3/3 | 162.02 | 1.22 | 160.80 | 115.78 | 1103 | 1645 | 97.5% | 4.30 | 0.00 |
| C++ epoll | 99.42 | 93.88–99.98 | 3/3 | 167.36 | 0.45 | 166.94 | 129.39 | 1755 | 1861 | 22.9% | 5.01 | 0.00 |
| libuv | 99.03 | 98.53–100.42 | 3/3 | 168.97 | 0.64 | 168.12 | 131.22 | 1098 | 1767 | 71.5% | 3.41 | 0.00 |
| Netty | 97.52 | 95.79–98.06 | 3/3 | 171.37 | 2.78 | 168.08 | 132.91 | 820 | 2506 | 99.7% | 88.29 | 0.00 |
| Kestrel | 48.52 | 46.59–49.99 | 0/3 | 341.40 | 114.09 | 227.31 | 157.34 | 3990 | 4758 | 97.2% | 71.89 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.20 | 3.08–3.23 | 0/3 | 0.577 | 0.038 | 0.541 | 0.622 | 258 | 606 | 96.3% | 5.07 | 0.00 |
| Tokio | 3.22 | 3.22–3.24 | 0/3 | 0.597 | 0.057 | 0.539 | 0.617 | 225 | 313 | 97.8% | 3.37 | 0.00 |
| C++ epoll | 3.21 | 3.20–3.29 | 0/3 | 0.555 | 0.022 | 0.533 | 0.616 | 221 | 379 | 75.8% | 4.12 | 0.00 |
| libuv | 3.24 | 3.21–3.36 | 0/3 | 0.582 | 0.030 | 0.552 | 0.615 | 217 | 326 | 97.0% | 2.55 | 0.00 |
| Netty | 3.23 | 3.22–3.31 | 0/3 | 0.610 | 0.074 | 0.531 | 0.614 | 212 | 537 | 96.5% | 126.75 | 0.00 |
| Kestrel | 2.23 | 2.19–2.27 | 0/3 | 0.892 | 0.165 | 0.726 | 0.761 | 433 | 3120 | 98.4% | 59.19 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 244.01 | 7.78 | 8.12 | 167 | 911.800 | 911.900 | 816.800–1180.500 | 100.00% | 100.00% |
| Tokio | 236.30 | 8.15 | 8.13 | 171 | 1077.900 | 1078.000 | 1014.200–1799.400 | 100.00% | 100.00% |
| C++ epoll | 225.00 | 7.83 | 8.83 | 163 | 1308.500 | 1308.600 | 930.300–2081.800 | 100.00% | 100.00% |
| libuv | 221.71 | 8.47 | 9.19 | 224 | 1542.600 | 1542.800 | 921.800–1637.500 | 100.00% | 100.00% |
| Netty | 203.49 | 9.42 | 9.64 | 234 | 1883.000 | 1883.200 | 1605.700–1947.300 | 100.00% | 100.00% |
| Kestrel | 140.96 | 14.01 | 11.29 | 446 | 4405.700 | 4405.900 | 4380.800–4681.100 | 100.00% | 100.00% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.12 | 5.32 | 5.88 | 5.88–5.89 | 3/3 | 3.83 | 3.71 |
| Tokio | 3.27 | 4.89 | 9.77 | 9.74–9.81 | 0/3 | 7.62 | 7.48 |
| C++ epoll | 4.02 | 4.83 | 7.25 | 7.20–7.25 | 0/3 | 4.13 | 3.73 |
| libuv | 2.49 | 3.86 | 7.98 | 7.95–7.98 | 0/3 | 6.16 | 6.06 |
| Netty | 74.81 | 89.97 | 105.50 | 104.84–106.43 | 0/3 | 102.74 | 102.56 |
| Kestrel | 53.80 | 61.69 | 80.40 | 80.20–80.41 | 0/3 | 57.89 | 42.03 |
