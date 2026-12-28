# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The 315K/s test uses pooled groups of 16 after a paced primer. At saturation each reply opens one slot.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 218.90 | 217.45–227.43 | 0/3 | 7.25 | 0.75 | 6.51 | 9.08 | 179 | 324 | 99.1% | 5.31 | 0.00 |
| Tokio | 232.66 | 231.88–240.32 | 0/3 | 7.56 | 1.15 | 6.35 | 8.48 | 168 | 243 | 98.7% | 9.18 | 0.00 |
| C++ epoll | 212.68 | 212.45–220.69 | 0/3 | 7.01 | 0.45 | 6.57 | 9.35 | 180 | 261 | 99.1% | 6.75 | 0.00 |
| libuv | 217.70 | 210.99–219.31 | 0/3 | 7.34 | 0.68 | 6.66 | 9.15 | 180 | 321 | 99.0% | 7.59 | 0.00 |
| Netty | 159.79 | 158.70–162.64 | 0/3 | 11.86 | 2.69 | 9.09 | 9.72 | 321 | 930 | 97.5% | 122.47 | 0.00 |
| Kestrel | 114.55 | 114.54–122.82 | 0/3 | 17.33 | 4.98 | 12.29 | 10.99 | 514 | 1091 | 98.2% | 81.46 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 102.62 | 100.99–102.83 | 3/3 | 162.63 | 2.04 | 160.59 | 159.02 | 1216 | 2404 | 93.0% | 5.41 | 0.00 |
| Tokio | 99.48 | 97.24–101.36 | 3/3 | 167.55 | 2.69 | 164.18 | 161.42 | 1191 | 1775 | 98.7% | 3.52 | 0.00 |
| C++ epoll | 100.03 | 97.04–102.31 | 3/3 | 163.03 | 1.02 | 162.00 | 160.67 | 1736 | 2171 | 36.8% | 4.53 | 0.00 |
| libuv | 102.41 | 96.96–102.99 | 3/3 | 162.36 | 1.43 | 160.92 | 157.61 | 1209 | 2215 | 92.7% | 2.98 | 0.00 |
| Netty | 92.07 | 91.36–93.84 | 3/3 | 181.28 | 9.34 | 171.94 | 162.71 | 1033 | 2681 | 98.3% | 86.46 | 0.00 |
| Kestrel | 42.37 | 41.63–42.74 | 0/3 | 389.41 | 152.53 | 236.52 | 202.60 | 3288 | 5138 | 96.5% | 72.53 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.17 | 3.12–3.21 | 0/3 | 0.478 | 0.042 | 0.436 | 0.629 | 232 | 3084 | 88.4% | 4.48 | 0.00 |
| Tokio | 3.29 | 3.28–3.32 | 0/3 | 0.534 | 0.080 | 0.452 | 0.594 | 220 | 324 | 91.5% | 2.67 | 0.00 |
| C++ epoll | 3.08 | 3.06–3.26 | 0/3 | 0.452 | 0.023 | 0.428 | 0.613 | 244 | 2345 | 85.1% | 3.63 | 0.00 |
| libuv | 3.09 | 2.94–3.22 | 0/3 | 0.476 | 0.030 | 0.443 | 0.624 | 239 | 3104 | 82.0% | 2.11 | 0.00 |
| Netty | 2.80 | 2.74–2.85 | 0/3 | 0.711 | 0.129 | 0.581 | 0.608 | 200 | 590 | 97.9% | 110.27 | 0.00 |
| Kestrel | 1.68 | 1.63–1.73 | 0/3 | 1.183 | 0.343 | 0.840 | 0.684 | 492 | 3155 | 98.6% | 59.73 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 209.09 | 7.15 | 9.07 | 139 | 1966.700 | 1966.800 | 1941.000–2002.900 | 99.99% | 100.00% |
| Tokio | 171.80 | 9.18 | 9.49 | 138 | 3334.000 | 3334.100 | 3221.300–3518.400 | 99.99% | 100.00% |
| C++ epoll | 211.33 | 6.96 | 9.12 | 139 | 1928.000 | 1928.100 | 1881.800–2063.400 | 99.99% | 99.99% |
| libuv | 203.97 | 7.40 | 9.28 | 140 | 2112.200 | 2112.300 | 2036.400–2418.000 | 100.00% | 100.00% |
| Netty | 136.72 | 12.70 | 10.23 | 192 | 5071.900 | 5072.000 | 4954.800–5174.800 | 100.00% | 100.00% |
| Kestrel | 96.72 | 19.34 | 13.06 | 418 | 8767.900 | 8768.100 | 7802.900–8954.300 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.50 | 0.70 | 6.47 | 1.91 | 0.71 | 8.37 | 0/3 |
| Tokio | 1.57 | 1.49 | 7.69 | 1.62 | 0.78 | 8.71 | 0/3 |
| C++ epoll | 1.47 | 0.48 | 6.51 | 1.93 | 0.73 | 8.42 | 0/3 |
| libuv | 1.52 | 0.64 | 6.75 | 1.90 | 0.73 | 8.56 | 0/3 |
| Netty | 1.75 | 2.84 | 9.86 | 1.40 | 0.84 | 9.34 | 0/3 |
| Kestrel | 1.91 | 6.25 | 13.10 | 1.26 | 0.94 | 12.07 | 0/3 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.54 | 4.76 | 5.31 | 5.31–5.31 | 3/3 | 3.77 | 3.65 |
| Tokio | 2.69 | 4.31 | 9.19 | 9.17–9.19 | 0/3 | 7.53 | 7.40 |
| C++ epoll | 3.52 | 4.33 | 6.75 | 6.75–6.75 | 3/3 | 4.10 | 3.71 |
| libuv | 2.11 | 3.48 | 7.59 | 7.59–7.59 | 0/3 | 6.17 | 6.06 |
| Netty | 72.29 | 84.38 | 93.23 | 92.93–95.03 | 0/3 | 91.29 | 91.16 |
| Kestrel | 53.63 | 61.52 | 80.63 | 80.56–80.84 | 0/3 | 59.06 | 43.33 |
