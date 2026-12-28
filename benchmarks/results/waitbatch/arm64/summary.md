# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Only the initialization of the Linux epoll event buffer changes. The candidate decodes the records written by the kernel without first clearing the full buffer.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 595.04 | 518.08–604.80 | 4/4 | 3.05 | 0.41 | 2.64 | 3.64 | 122 | 160 | 98.0% | 5.48 | 0.00 |
| Rill | 570.68 | 539.32–597.34 | 4/4 | 3.11 | 0.41 | 2.70 | 3.89 | 127 | 162 | 96.8% | 5.48 | 0.00 |
| Tokio | 518.22 | 495.52–540.84 | 4/4 | 3.49 | 0.78 | 2.74 | 4.20 | 141 | 178 | 97.3% | 9.14 | 0.00 |
| C++ epoll | 589.40 | 532.80–614.42 | 4/4 | 2.97 | 0.30 | 2.67 | 3.81 | 125 | 155 | 98.4% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 138.92 | 133.50–139.62 | 4/4 | 151.55 | 1.28 | 150.42 | 90.23 | 760 | 1175 | 94.4% | 5.57 | 0.00 |
| Rill | 138.95 | 137.61–140.00 | 4/4 | 150.91 | 1.44 | 149.40 | 89.99 | 732 | 1144 | 95.2% | 5.57 | 0.00 |
| Tokio | 138.78 | 132.33–138.92 | 4/4 | 151.24 | 1.47 | 149.81 | 90.38 | 805 | 1093 | 94.6% | 3.46 | 0.00 |
| C++ epoll | 139.83 | 137.51–140.79 | 4/4 | 151.01 | 0.90 | 150.26 | 88.92 | 721 | 1055 | 97.0% | 4.57 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 9.06 | 8.99–9.08 | 4/4 | 0.211 | 0.028 | 0.183 | 0.230 | 172 | 890 | 95.4% | 4.63 | 0.00 |
| Rill | 9.01 | 8.99–9.08 | 4/4 | 0.212 | 0.028 | 0.185 | 0.231 | 217 | 993 | 95.4% | 4.62 | 0.00 |
| Tokio | 9.14 | 9.04–9.19 | 4/4 | 0.208 | 0.027 | 0.181 | 0.229 | 203 | 984 | 94.3% | 2.64 | 0.00 |
| C++ epoll | 9.37 | 9.23–9.40 | 4/4 | 0.197 | 0.014 | 0.184 | 0.229 | 205 | 1023 | 93.4% | 3.65 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 299.99 | 3.24 | 10.06 | 219 | 0.052 | 0.265 | 0.261–0.456 | 0.57% | 0.65% |
| Rill | 299.99 | 3.26 | 10.04 | 218 | 0.050 | 0.263 | 0.260–0.295 | 0.51% | 0.59% |
| Tokio | 299.99 | 3.58 | 9.73 | 219 | 0.056 | 0.269 | 0.268–0.269 | 0.47% | 0.54% |
| C++ epoll | 299.99 | 3.16 | 10.12 | 219 | 0.114 | 0.320 | 0.258–0.735 | 0.71% | 0.78% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.69 | 4.90 | 5.48 | 5.47–5.48 | 4/4 | 3.93 | 3.82 |
| Rill | 4.70 | 4.90 | 5.48 | 5.48–5.48 | 4/4 | 3.93 | 3.82 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.14–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.77–6.78 | 4/4 | 4.09 | 3.71 |
