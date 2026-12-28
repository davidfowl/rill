# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before reserves native events on the stack per wait. The candidate keeps one native buffer on the stack per event loop. At 315K/s each sender sleeps until its group of 16 is due, with 1 ns timer slack. Each reply frees one slot at saturation.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 250.11 | 241.38–277.32 | 0/4 | 6.12 | 0.75 | 5.36 | 9.77 | 292 | 820 | 97.7% | 5.66 | 0.00 |
| Rill | 256.92 | 245.96–282.12 | 0/4 | 5.91 | 0.69 | 5.23 | 9.52 | 284 | 501 | 97.2% | 5.66 | 0.00 |
| Tokio | 248.10 | 238.63–255.08 | 0/4 | 6.26 | 1.09 | 5.19 | 9.71 | 298 | 673 | 97.7% | 9.14 | 0.00 |
| C++ epoll | 266.77 | 251.21–273.68 | 0/4 | 5.62 | 0.35 | 5.29 | 9.29 | 279 | 407 | 98.5% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 96.37 | 92.92–98.12 | 4/4 | 170.14 | 4.41 | 165.57 | 176.20 | 1659 | 2544 | 95.9% | 5.74 | 0.00 |
| Rill | 96.70 | 93.04–98.35 | 4/4 | 168.69 | 4.19 | 164.35 | 176.27 | 1630 | 2489 | 97.0% | 5.75 | 0.00 |
| Tokio | 96.59 | 92.85–97.54 | 4/4 | 170.20 | 5.89 | 164.45 | 175.28 | 1645 | 2267 | 96.2% | 3.47 | 0.00 |
| C++ epoll | 96.71 | 94.37–98.03 | 4/4 | 168.05 | 1.99 | 165.88 | 176.71 | 1640 | 2394 | 96.9% | 4.56 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.23 | 3.21–3.24 | 0/4 | 0.553 | 0.056 | 0.497 | 0.681 | 637 | 1358 | 87.7% | 4.81 | 0.00 |
| Rill | 3.16 | 3.13–3.21 | 0/4 | 0.562 | 0.056 | 0.507 | 0.699 | 695 | 1366 | 87.8% | 4.82 | 0.00 |
| Tokio | 3.12 | 3.07–3.19 | 0/4 | 0.573 | 0.068 | 0.503 | 0.702 | 744 | 1360 | 89.8% | 2.64 | 0.00 |
| C++ epoll | 3.27 | 3.18–3.30 | 0/4 | 0.536 | 0.027 | 0.509 | 0.690 | 693 | 1384 | 87.9% | 3.67 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 278.57 | 5.99 | 8.38 | 228 | 516.900 | 517.050 | 240.900–723.900 | 99.99% | 100.00% |
| Rill | 276.58 | 5.91 | 8.54 | 232 | 559.150 | 559.300 | 478.600–783.300 | 99.99% | 100.00% |
| Tokio | 278.95 | 6.23 | 8.00 | 230 | 500.950 | 501.150 | 363.400–952.300 | 99.99% | 100.00% |
| C++ epoll | 279.58 | 5.70 | 8.49 | 229 | 496.250 | 496.350 | 128.300–881.300 | 99.99% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 1.64 | 0.72 | 5.27 | 2.33 | 0.75 | 7.63 | 0/4 |
| Rill | 1.62 | 0.69 | 5.22 | 2.36 | 0.76 | 7.78 | 0/4 |
| Tokio | 1.74 | 1.13 | 5.11 | 2.24 | 0.80 | 7.20 | 0/4 |
| C++ epoll | 1.60 | 0.35 | 5.35 | 2.38 | 0.74 | 7.75 | 0/4 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.87 | 5.07 | 5.66 | 5.66–5.66 | 4/4 | 4.11 | 4.00 |
| Rill | 4.87 | 5.07 | 5.66 | 5.64–5.66 | 4/4 | 4.11 | 4.00 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.14–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.78–6.78 | 4/4 | 4.09 | 3.75 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
