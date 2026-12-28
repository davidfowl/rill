# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before links all ready slots. The candidate keeps the front of an otherwise empty FIFO directly in the poll buffer. Only Scheduler.cs differs between the two servers.

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 176.67 | 174.97–177.16 | 0/4 | 10.91 | 1.02 | 9.89 | 11.58 | 448 | 1322 | 96.6% | 6.29 | 0.00 |
| Rill | 177.01 | 154.52–178.53 | 0/4 | 10.87 | 0.98 | 9.90 | 11.64 | 453 | 1404 | 96.3% | 6.23 | 0.00 |
| Tokio | 172.86 | 168.27–175.33 | 0/4 | 11.31 | 1.50 | 9.79 | 11.75 | 467 | 1298 | 97.6% | 9.69 | 0.00 |
| C++ epoll | 180.69 | 177.33–182.89 | 0/4 | 10.45 | 0.63 | 9.82 | 11.56 | 436 | 1088 | 98.0% | 7.25 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 83.66 | 78.95–86.33 | 3/4 | 241.87 | 1.65 | 240.25 | 146.49 | 1793 | 4561 | 95.3% | 6.39 | 0.00 |
| Rill | 86.88 | 85.68–87.68 | 4/4 | 243.11 | 2.04 | 240.94 | 141.37 | 1169 | 2917 | 97.4% | 6.39 | 0.00 |
| Tokio | 86.87 | 86.57–87.43 | 4/4 | 243.92 | 2.30 | 241.51 | 141.04 | 1170 | 2455 | 97.9% | 4.10 | 0.00 |
| C++ epoll | 86.09 | 85.76–87.53 | 4/4 | 243.30 | 1.09 | 242.20 | 144.75 | 1175 | 2509 | 97.3% | 5.00 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 2.29 | 2.28–2.30 | 0/4 | 0.839 | 0.068 | 0.770 | 0.897 | 735 | 1569 | 95.9% | 5.50 | 0.00 |
| Rill | 2.29 | 2.17–2.31 | 0/4 | 0.835 | 0.071 | 0.764 | 0.894 | 797 | 1659 | 95.8% | 5.50 | 0.00 |
| Tokio | 2.33 | 2.31–2.33 | 0/4 | 0.826 | 0.078 | 0.749 | 0.886 | 747 | 1494 | 97.1% | 3.32 | 0.00 |
| C++ epoll | 2.36 | 2.35–2.38 | 0/4 | 0.797 | 0.035 | 0.763 | 0.887 | 759 | 1505 | 95.6% | 4.11 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 180.07 | 10.69 | 11.33 | 348 | 2942.900 | 2943.150 | 2933.300–3000.300 | 100.00% | 100.00% |
| Rill | 180.32 | 10.67 | 11.31 | 347 | 2926.000 | 2926.250 | 2912.900–3377.400 | 100.00% | 100.00% |
| Tokio | 175.51 | 11.33 | 11.37 | 367 | 3204.850 | 3205.200 | 3096.500–3644.400 | 100.00% | 100.00% |
| C++ epoll | 185.43 | 10.21 | 11.17 | 340 | 2741.300 | 2741.550 | 2736.900–2807.900 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 1.93 | 0.98 | 9.71 | 2.05 | 0.96 | 10.39 | 0/4 |
| Rill | 1.92 | 0.99 | 9.67 | 2.04 | 0.95 | 10.33 | 0/4 |
| Tokio | 1.97 | 1.56 | 9.80 | 1.97 | 1.00 | 10.39 | 0/4 |
| C++ epoll | 1.90 | 0.62 | 9.60 | 2.08 | 0.94 | 10.24 | 0/4 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | ordinary | 180.07 | 10.69 | 11.33 | 0.00 | 51.2% | 2942.900 | 2943.150 | 0/4 |
| Rill before | loaded | 171.53 | 10.73 | 12.40 | 1.04 | 53.4% | 3287.600 | 3287.900 | 0/4 |
| Rill | ordinary | 180.32 | 10.67 | 11.31 | 0.00 | 51.3% | 2926.000 | 2926.250 | 0/4 |
| Rill | loaded | 171.09 | 10.68 | 12.49 | 1.04 | 53.7% | 3300.350 | 3300.600 | 0/4 |
| Tokio | ordinary | 175.51 | 11.33 | 11.37 | 0.00 | 49.7% | 3204.850 | 3205.200 | 0/4 |
| Tokio | loaded | 160.47 | 11.31 | 12.71 | 1.04 | 52.5% | 3748.050 | 3748.350 | 0/4 |
| C++ epoll | ordinary | 185.43 | 10.21 | 11.17 | 0.00 | 52.1% | 2741.300 | 2741.550 | 0/4 |
| C++ epoll | loaded | 176.83 | 10.18 | 12.27 | 1.04 | 54.4% | 3072.700 | 3073.000 | 0/4 |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill before | saturated | 1.0000 | 1.0000 | 11.52 | 0.00 | 0.0 |
| Rill before | fixed | 1.0000 | 1.0000 | 10.08 | 0.00 | 0.0 |
| Rill before | loaded | 1.0000 | 1.0000 | 9.54 | 0.00 | 0.0 |
| Rill | saturated | 1.0000 | 1.0000 | 15.69 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 12.14 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 9.55 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 15.40 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 14.79 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 19.17 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 6.71 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 8.56 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 8.91 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 5.40 | 5.62 | 6.20 | 6.17–6.28 | 4/4 | 4.11 | 3.99 |
| Rill | 5.46 | 5.68 | 6.26 | 6.20–6.26 | 4/4 | 4.16 | 4.04 |
| Tokio | 3.16 | 4.80 | 9.67 | 9.63–9.71 | 0/4 | 7.67 | 7.54 |
| C++ epoll | 4.01 | 4.84 | 7.27 | 7.23–7.28 | 0/4 | 4.09 | 3.74 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
