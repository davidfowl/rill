# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before looks up the connection to dequeue it, then looks it up again to run the turn. The candidate reuses one lookup for both operations when stealing is disabled. Both use the same intrusive FIFO.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 595.68 | 570.18–647.16 | 4/4 | 2.89 | 0.50 | 2.39 | 3.82 | 218 | 555 | 95.2% | 4.54 | 2.44 |
| Rill | 605.02 | 573.23–640.26 | 4/4 | 2.81 | 0.46 | 2.34 | 3.67 | 211 | 588 | 93.3% | 4.55 | 2.99 |
| Tokio | 559.12 | 533.04–583.53 | 4/4 | 3.26 | 0.87 | 2.38 | 3.90 | 231 | 697 | 97.0% | 8.41 | 2.65 |
| C++ epoll | 622.47 | 588.29–651.53 | 4/4 | 2.69 | 0.31 | 2.38 | 3.73 | 211 | 541 | 94.7% | 5.19 | 2.42 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 132.25 | 112.16–154.23 | 4/4 | 150.63 | 3.97 | 146.66 | 99.27 | 1082 | 3386 | 62.9% | 4.78 | 2.54 |
| Rill | 134.96 | 130.53–150.22 | 4/4 | 147.35 | 4.76 | 142.72 | 97.98 | 987 | 2449 | 68.6% | 4.74 | 2.30 |
| Tokio | 135.55 | 114.50–151.65 | 4/4 | 147.77 | 6.35 | 141.41 | 94.71 | 1083 | 2961 | 59.7% | 2.88 | 2.72 |
| C++ epoll | 146.87 | 137.19–156.52 | 4/4 | 130.19 | 2.28 | 127.91 | 96.41 | 982 | 1801 | 51.4% | 3.11 | 2.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 9.99 | 8.56–10.21 | 4/4 | 0.192 | 0.030 | 0.161 | 0.209 | 97 | 241 | 95.7% | 3.82 | 2.37 |
| Rill | 10.14 | 9.10–10.29 | 4/4 | 0.190 | 0.031 | 0.160 | 0.204 | 96 | 210 | 96.9% | 3.84 | 1.90 |
| Tokio | 9.82 | 8.43–10.15 | 4/4 | 0.196 | 0.035 | 0.162 | 0.212 | 102 | 251 | 94.5% | 2.05 | 2.54 |
| C++ epoll | 10.54 | 9.51–10.81 | 4/4 | 0.174 | 0.017 | 0.158 | 0.205 | 95 | 219 | 95.1% | 2.21 | 2.15 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 299.99 | 3.04 | 10.27 | 325 | 6.715 | 6.928 | 2.601–9.794 | 3.76% | 4.31% |
| Rill | 299.99 | 3.25 | 10.07 | 331 | 20.321 | 20.534 | 6.084–51.744 | 6.04% | 6.64% |
| Tokio | 299.99 | 3.32 | 9.99 | 310 | 9.287 | 9.497 | 2.159–22.595 | 3.55% | 4.11% |
| C++ epoll | 299.99 | 3.02 | 10.28 | 328 | 16.511 | 16.724 | 2.262–39.404 | 5.89% | 6.40% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.75 | 3.95 | 4.54 | 4.50–4.59 | 4/4 | 3.72 | 3.63 |
| Rill | 3.76 | 3.96 | 4.54 | 4.52–4.57 | 4/4 | 3.73 | 3.64 |
| Tokio | 1.88 | 3.52 | 8.39 | 8.29–8.48 | 0/4 | 7.62 | 7.56 |
| C++ epoll | 1.93 | 2.77 | 5.19 | 5.18–5.19 | 4/4 | 4.11 | 3.70 |
