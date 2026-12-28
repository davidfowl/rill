# Paired workers and senders

Each cell is the median over 5 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four workers each share a logical CPU with their assigned client threads under SCHED_BATCH. WebSockets use one sender per worker.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill uses normal P/Invoke binding. Direct links recv and send to libc. Bridge links two native wrappers that capture errno on failure. At 315K/s senders reserve groups of 16, sleep until due and verify the entire group before refilling. At saturation each reply frees one slot.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 472.83 | 456.58–488.63 | 5/5 | 3.69 | 0.57 | 3.14 | 4.73 | 277 | 875 | 88.3% | 4.68 | 3.39 |
| Direct | 467.90 | 426.93–508.29 | 5/5 | 3.63 | 0.59 | 3.05 | 4.88 | 276 | 1182 | 90.6% | 4.67 | 3.33 |
| Bridge | 470.35 | 443.73–475.60 | 5/5 | 3.67 | 0.61 | 3.10 | 4.80 | 286 | 1111 | 92.5% | 4.70 | 3.39 |
| C++ epoll | 486.30 | 423.18–530.12 | 5/5 | 3.40 | 0.34 | 3.04 | 4.78 | 263 | 744 | 92.8% | 5.19 | 3.29 |
| Tokio | 450.32 | 440.73–465.98 | 5/5 | 4.04 | 0.94 | 3.09 | 4.82 | 286 | 943 | 91.6% | 8.41 | 3.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 112.45 | 110.69–128.33 | 5/5 | 183.72 | 5.83 | 178.04 | 107.39 | 1388 | 3953 | 69.9% | 4.88 | 3.89 |
| Direct | 124.20 | 107.47–134.97 | 5/5 | 168.18 | 5.13 | 162.84 | 99.55 | 1160 | 4712 | 71.2% | 4.89 | 3.59 |
| Bridge | 123.70 | 101.55–143.29 | 5/5 | 166.96 | 6.61 | 160.35 | 100.26 | 1087 | 3589 | 69.5% | 4.89 | 2.90 |
| C++ epoll | 131.81 | 118.26–149.05 | 5/5 | 150.80 | 1.97 | 148.24 | 97.04 | 1047 | 3251 | 67.1% | 3.11 | 2.64 |
| Tokio | 142.00 | 99.70–149.15 | 5/5 | 145.89 | 6.72 | 141.16 | 94.46 | 1179 | 3374 | 54.9% | 2.85 | 2.90 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 8.43 | 7.29–9.32 | 5/5 | 0.228 | 0.039 | 0.191 | 0.247 | 116 | 315 | 91.4% | 3.95 | 3.15 |
| Direct | 8.14 | 7.07–8.41 | 5/5 | 0.235 | 0.039 | 0.193 | 0.252 | 116 | 328 | 87.9% | 3.95 | 2.44 |
| Bridge | 8.27 | 7.01–9.07 | 5/5 | 0.231 | 0.040 | 0.190 | 0.251 | 116 | 306 | 93.1% | 3.93 | 2.95 |
| C++ epoll | 8.76 | 8.55–9.46 | 5/5 | 0.201 | 0.017 | 0.185 | 0.252 | 113 | 294 | 92.2% | 2.21 | 3.24 |
| Tokio | 8.41 | 8.21–8.50 | 5/5 | 0.223 | 0.035 | 0.188 | 0.251 | 119 | 310 | 91.9% | 2.05 | 3.10 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 314.98 | 3.63 | 5.65 | 197 | 0.736 | 0.933 | 0.441–4.617 | 1.20% | 1.59% |
| Direct | 314.98 | 3.72 | 5.62 | 193 | 0.283 | 0.455 | 0.377–3.227 | 0.57% | 0.86% |
| Bridge | 314.98 | 3.62 | 5.74 | 197 | 0.521 | 0.698 | 0.449–8.009 | 1.02% | 1.30% |
| C++ epoll | 314.98 | 3.53 | 5.69 | 196 | 0.287 | 0.478 | 0.378–2.527 | 0.60% | 0.93% |
| Tokio | 314.98 | 4.15 | 5.65 | 223 | 0.914 | 1.100 | 0.459–30.577 | 2.14% | 2.95% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.14 | 0.66 | 2.97 | 1.78 | 0.72 | 4.91 | 1/5 |
| Direct | 1.17 | 0.63 | 3.07 | 1.77 | 0.70 | 4.87 | 3/5 |
| Bridge | 1.14 | 0.63 | 2.99 | 1.81 | 0.68 | 5.06 | 2/5 |
| C++ epoll | 1.11 | 0.35 | 3.17 | 1.79 | 0.71 | 4.97 | 4/5 |
| Tokio | 1.31 | 1.03 | 3.06 | 1.78 | 0.71 | 4.93 | 1/5 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.89 | 4.09 | 4.68 | 4.66–4.68 | 5/5 | 3.87 | 3.78 |
| Direct | 3.89 | 4.09 | 4.68 | 4.66–4.74 | 5/5 | 3.87 | 3.78 |
| Bridge | 3.89 | 4.09 | 4.68 | 4.61–4.74 | 5/5 | 3.87 | 3.78 |
| C++ epoll | 1.93 | 2.77 | 5.19 | 5.19–5.19 | 5/5 | 4.11 | 3.70 |
| Tokio | 1.91 | 3.55 | 8.42 | 8.30–8.48 | 0/5 | 7.65 | 7.59 |
