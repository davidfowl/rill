# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before uses the previous scheduler in the same source tree. Both versions enable FinishReadyBatch. The candidate keeps a new batch in the poll buffer when the run queue is empty.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 627.19 | 608.99–642.20 | 4/4 | 2.99 | 0.41 | 2.57 | 3.35 | 127 | 154 | 97.2% | 5.41 | 0.00 |
| Rill | 620.37 | 566.69–639.00 | 4/4 | 3.00 | 0.42 | 2.58 | 3.43 | 127 | 149 | 97.9% | 5.41 | 0.00 |
| Tokio | 603.06 | 567.72–636.55 | 4/4 | 3.14 | 0.61 | 2.53 | 3.47 | 133 | 166 | 97.5% | 9.13 | 0.00 |
| C++ epoll | 656.43 | 622.20–675.01 | 4/4 | 2.76 | 0.25 | 2.51 | 3.32 | 122 | 143 | 97.2% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 140.59 | 139.95–141.24 | 4/4 | 149.00 | 1.42 | 147.58 | 88.81 | 737 | 1220 | 97.0% | 5.51 | 0.00 |
| Rill | 140.90 | 137.73–141.20 | 4/4 | 149.33 | 1.28 | 147.99 | 88.99 | 748 | 1172 | 97.8% | 5.51 | 0.00 |
| Tokio | 140.54 | 134.41–141.45 | 4/4 | 149.65 | 1.42 | 148.24 | 88.72 | 724 | 1057 | 97.7% | 3.47 | 0.00 |
| C++ epoll | 141.40 | 138.01–141.67 | 4/4 | 148.74 | 0.82 | 147.93 | 88.59 | 714 | 1024 | 97.9% | 4.57 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 9.02 | 8.99–9.05 | 4/4 | 0.213 | 0.029 | 0.184 | 0.229 | 179 | 885 | 94.9% | 4.57 | 0.00 |
| Rill | 8.98 | 8.96–9.07 | 4/4 | 0.214 | 0.029 | 0.184 | 0.230 | 232 | 980 | 95.4% | 4.57 | 0.00 |
| Tokio | 9.08 | 9.02–9.14 | 4/4 | 0.209 | 0.026 | 0.183 | 0.231 | 213 | 1006 | 94.2% | 2.64 | 0.00 |
| C++ epoll | 9.32 | 9.28–9.35 | 4/4 | 0.198 | 0.014 | 0.185 | 0.230 | 217 | 1054 | 94.2% | 3.67 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 299.99 | 3.18 | 10.12 | 258 | 8.643 | 8.857 | 0.258–24.569 | 3.69% | 3.78% |
| Rill | 299.99 | 3.11 | 10.18 | 220 | 0.048 | 0.261 | 0.256–0.726 | 0.48% | 0.54% |
| Tokio | 299.99 | 3.41 | 9.89 | 254 | 7.246 | 7.459 | 0.263–29.767 | 2.48% | 2.63% |
| C++ epoll | 299.99 | 2.88 | 10.43 | 219 | 0.042 | 0.255 | 0.255–0.256 | 0.40% | 0.45% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.63 | 4.83 | 5.41 | 5.40–5.42 | 4/4 | 3.87 | 3.75 |
| Rill | 4.63 | 4.83 | 5.42 | 5.41–5.42 | 4/4 | 3.87 | 3.76 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.13–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.77–6.78 | 4/4 | 4.09 | 3.71 |
