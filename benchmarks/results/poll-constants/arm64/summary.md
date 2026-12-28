# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Both Rill builds keep the ready prefix. The baseline sizes its stack buffers at runtime. The candidate reserves constant capacities and slices the tags to the configured poll limit.

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 249.47 | 242.32–263.93 | 0/4 | 6.26 | 0.70 | 5.55 | 9.66 | 299 | 631 | 97.0% | 5.66 | 0.00 |
| Rill | 258.53 | 243.24–262.96 | 0/4 | 6.18 | 0.68 | 5.50 | 9.23 | 281 | 429 | 98.3% | 5.66 | 0.00 |
| Tokio | 246.10 | 229.35–264.85 | 0/4 | 6.46 | 1.05 | 5.42 | 9.76 | 291 | 498 | 97.1% | 9.14 | 0.00 |
| C++ epoll | 252.25 | 237.21–266.35 | 0/4 | 6.08 | 0.41 | 5.67 | 9.67 | 298 | 557 | 98.2% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 94.05 | 90.91–95.86 | 4/4 | 177.69 | 3.76 | 174.13 | 177.10 | 1677 | 2781 | 93.7% | 5.69 | 0.00 |
| Rill | 93.61 | 92.87–97.48 | 4/4 | 178.74 | 4.14 | 174.36 | 177.71 | 1703 | 2746 | 94.9% | 5.69 | 0.00 |
| Tokio | 94.08 | 92.15–94.62 | 4/4 | 178.00 | 6.21 | 171.78 | 176.03 | 1706 | 2261 | 94.2% | 3.40 | 0.00 |
| C++ epoll | 95.19 | 93.86–97.64 | 4/4 | 174.47 | 1.86 | 172.71 | 175.65 | 1671 | 2139 | 93.7% | 4.51 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.12 | 3.06–3.23 | 0/4 | 0.572 | 0.056 | 0.515 | 0.704 | 718 | 1370 | 87.2% | 4.76 | 0.00 |
| Rill | 3.16 | 3.12–3.24 | 0/4 | 0.568 | 0.057 | 0.512 | 0.687 | 720 | 1363 | 90.1% | 4.76 | 0.00 |
| Tokio | 3.07 | 3.01–3.12 | 0/4 | 0.588 | 0.071 | 0.518 | 0.706 | 812 | 1375 | 88.5% | 2.58 | 0.00 |
| C++ epoll | 3.16 | 3.07–3.39 | 0/4 | 0.555 | 0.028 | 0.526 | 0.705 | 684 | 1366 | 88.7% | 3.61 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 270.83 | 6.19 | 8.57 | 235 | 652.600 | 652.800 | 212.200–1030.100 | 99.99% | 100.00% |
| Rill | 281.75 | 6.23 | 7.74 | 229 | 440.850 | 441.000 | 49.002–689.200 | 99.99% | 100.00% |
| Tokio | 265.19 | 6.48 | 8.40 | 239 | 721.600 | 721.800 | 635.200–879.100 | 99.99% | 100.00% |
| C++ epoll | 300.72 | 5.94 | 7.29 | 215 | 186.222 | 186.398 | 38.143–834.900 | 99.99% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 1.66 | 0.69 | 5.50 | 2.32 | 0.80 | 7.77 | 0/4 |
| Rill | 1.78 | 0.69 | 5.54 | 2.19 | 0.76 | 6.94 | 0/4 |
| Tokio | 1.72 | 1.08 | 5.42 | 2.26 | 0.76 | 7.64 | 0/4 |
| C++ epoll | 1.78 | 0.41 | 5.52 | 2.19 | 0.77 | 6.52 | 0/4 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | ordinary | 270.83 | 6.19 | 8.57 | 0.00 | 58.0% | 652.600 | 652.800 | 0/4 |
| Rill before | loaded | 262.48 | 6.14 | 8.95 | 1.02 | 58.3% | 796.100 | 796.300 | 0/4 |
| Rill | ordinary | 281.75 | 6.23 | 7.74 | 0.00 | 55.1% | 440.850 | 441.000 | 0/4 |
| Rill | loaded | 261.26 | 6.17 | 8.98 | 1.03 | 58.4% | 793.850 | 794.050 | 0/4 |
| Tokio | ordinary | 265.19 | 6.48 | 8.40 | 0.00 | 56.5% | 721.600 | 721.800 | 0/4 |
| Tokio | loaded | 244.08 | 6.53 | 9.62 | 1.03 | 58.6% | 1141.750 | 1141.900 | 0/4 |
| C++ epoll | ordinary | 300.72 | 5.94 | 7.29 | 0.00 | 55.1% | 186.222 | 186.398 | 0/4 |
| C++ epoll | loaded | 269.59 | 5.93 | 8.90 | 1.03 | 59.7% | 690.200 | 690.350 | 0/4 |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill before | saturated | 1.0000 | 1.0000 | 0.08 | 0.00 | 0.0 |
| Rill before | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill before | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 0.04 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 0.23 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 4.87 | 5.07 | 5.66 | 5.66–5.66 | 4/4 | 4.14 | 4.06 |
| Rill | 4.87 | 5.07 | 5.65 | 5.64–5.66 | 4/4 | 4.14 | 4.06 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.14–9.14 | 0/4 | 7.63 | 7.54 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.78–6.78 | 4/4 | 4.12 | 3.81 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
