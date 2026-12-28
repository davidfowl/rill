# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before links all ready slots. The candidate keeps the front of an otherwise empty FIFO directly in the poll buffer. Only Scheduler.cs differs between the two servers.

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 279.12 | 248.18–291.10 | 0/4 | 5.71 | 0.68 | 5.02 | 8.55 | 260 | 428 | 97.5% | 5.66 | 0.00 |
| Rill | 266.51 | 261.12–283.47 | 0/4 | 5.78 | 0.65 | 5.16 | 9.10 | 272 | 487 | 98.9% | 5.65 | 0.00 |
| Tokio | 270.64 | 256.72–272.32 | 0/4 | 5.82 | 0.95 | 4.88 | 8.90 | 271 | 429 | 97.9% | 9.14 | 0.00 |
| C++ epoll | 282.27 | 270.34–283.95 | 0/4 | 5.37 | 0.32 | 5.06 | 8.74 | 256 | 375 | 98.4% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 103.16 | 97.53–105.29 | 4/4 | 158.46 | 3.32 | 155.01 | 164.29 | 1610 | 2743 | 95.2% | 5.75 | 0.00 |
| Rill | 104.03 | 97.33–105.17 | 4/4 | 157.33 | 3.62 | 153.90 | 163.37 | 1601 | 2407 | 93.8% | 5.75 | 0.00 |
| Tokio | 104.68 | 97.05–104.94 | 4/4 | 157.65 | 5.50 | 151.94 | 160.58 | 1607 | 2357 | 94.8% | 3.46 | 0.00 |
| C++ epoll | 105.20 | 98.91–106.30 | 4/4 | 154.87 | 1.74 | 153.07 | 161.87 | 1606 | 2075 | 93.0% | 4.57 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.22 | 3.15–3.33 | 0/4 | 0.558 | 0.057 | 0.498 | 0.676 | 772 | 1369 | 88.2% | 4.82 | 0.00 |
| Rill | 3.24 | 3.22–3.31 | 0/4 | 0.542 | 0.055 | 0.486 | 0.680 | 597 | 1359 | 88.9% | 4.82 | 0.00 |
| Tokio | 3.24 | 3.13–3.28 | 0/4 | 0.556 | 0.068 | 0.487 | 0.676 | 715 | 1360 | 89.1% | 2.64 | 0.00 |
| C++ epoll | 3.28 | 3.27–3.32 | 0/4 | 0.526 | 0.026 | 0.500 | 0.683 | 668 | 1396 | 87.7% | 3.67 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 308.53 | 5.64 | 7.20 | 207 | 96.486 | 96.611 | 6.894–167.100 | 99.98% | 100.00% |
| Rill | 306.14 | 5.61 | 7.25 | 209 | 116.800 | 116.950 | 17.761–283.800 | 92.52% | 92.82% |
| Tokio | 314.98 | 5.72 | 6.53 | 208 | 50.405 | 50.553 | 26.683–187.900 | 53.90% | 54.24% |
| C++ epoll | 314.90 | 5.36 | 6.88 | 194 | 19.235 | 19.384 | 4.032–506.200 | 44.42% | 45.23% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 1.75 | 0.69 | 4.95 | 2.22 | 0.68 | 6.52 | 0/4 |
| Rill | 1.73 | 0.64 | 4.97 | 2.22 | 0.69 | 6.58 | 0/4 |
| Tokio | 1.80 | 0.92 | 4.80 | 2.06 | 0.68 | 5.84 | 0/4 |
| C++ epoll | 1.68 | 0.33 | 5.04 | 2.17 | 0.74 | 6.18 | 0/4 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | ordinary | 308.53 | 5.64 | 7.20 | 0.00 | 55.8% | 96.486 | 96.611 | 0/4 |
| Rill before | loaded | 302.87 | 5.64 | 7.45 | 1.03 | 56.5% | 157.650 | 157.750 | 0/4 |
| Rill | ordinary | 306.14 | 5.61 | 7.25 | 0.00 | 55.7% | 116.800 | 116.950 | 0/4 |
| Rill | loaded | 292.11 | 5.59 | 8.06 | 1.02 | 58.6% | 318.751 | 318.918 | 0/4 |
| Tokio | ordinary | 314.98 | 5.72 | 6.53 | 0.00 | 51.5% | 50.405 | 50.553 | 0/4 |
| Tokio | loaded | 287.35 | 5.76 | 8.06 | 1.02 | 57.7% | 397.600 | 397.700 | 0/4 |
| C++ epoll | ordinary | 314.90 | 5.36 | 6.88 | 0.00 | 54.5% | 19.235 | 19.384 | 0/4 |
| C++ epoll | loaded | 288.78 | 5.29 | 8.47 | 1.02 | 61.4% | 358.000 | 358.200 | 0/4 |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill before | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill before | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill before | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.87 | 5.07 | 5.65 | 5.64–5.66 | 4/4 | 4.11 | 4.00 |
| Rill | 4.87 | 5.07 | 5.65 | 5.64–5.66 | 4/4 | 4.11 | 4.00 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.13–9.14 | 0/4 | 7.59 | 7.48 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.77–6.78 | 4/4 | 4.08 | 3.74 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
