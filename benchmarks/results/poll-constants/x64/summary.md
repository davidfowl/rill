# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Both Rill builds keep the ready prefix. The baseline sizes its stack buffers at runtime. The candidate reserves constant capacities and slices the tags to the configured poll limit.

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 211.30 | 204.89–214.01 | 0/4 | 8.27 | 0.77 | 7.53 | 10.54 | 347 | 1176 | 96.9% | 6.21 | 0.00 |
| Rill | 212.53 | 210.43–213.39 | 0/4 | 8.21 | 0.71 | 7.49 | 10.48 | 359 | 1456 | 97.6% | 6.15 | 0.00 |
| Tokio | 208.74 | 202.84–214.32 | 0/4 | 8.87 | 1.28 | 7.59 | 10.17 | 346 | 908 | 96.9% | 9.69 | 0.00 |
| C++ epoll | 218.09 | 212.92–223.56 | 0/4 | 7.90 | 0.50 | 7.39 | 10.36 | 343 | 833 | 97.7% | 7.26 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 104.82 | 104.18–105.55 | 4/4 | 189.27 | 1.59 | 187.67 | 127.35 | 1084 | 3001 | 97.3% | 6.31 | 0.00 |
| Rill | 104.96 | 102.04–107.79 | 4/4 | 188.37 | 1.42 | 186.88 | 129.40 | 1062 | 2952 | 95.7% | 6.32 | 0.00 |
| Tokio | 105.73 | 103.31–106.58 | 4/4 | 190.06 | 1.90 | 188.01 | 125.17 | 1067 | 2500 | 96.8% | 4.13 | 0.00 |
| C++ epoll | 105.54 | 104.80–106.07 | 4/4 | 189.25 | 0.80 | 188.36 | 126.82 | 1060 | 2469 | 96.3% | 5.03 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.18 | 3.13–3.19 | 0/4 | 0.609 | 0.044 | 0.565 | 0.641 | 395 | 1551 | 96.4% | 5.39 | 0.00 |
| Rill | 3.18 | 3.18–3.18 | 0/4 | 0.609 | 0.045 | 0.564 | 0.642 | 379 | 1598 | 95.9% | 5.43 | 0.00 |
| Tokio | 3.19 | 3.17–3.20 | 0/4 | 0.605 | 0.051 | 0.554 | 0.643 | 484 | 1512 | 96.7% | 3.29 | 0.00 |
| C++ epoll | 3.26 | 3.24–3.27 | 0/4 | 0.579 | 0.026 | 0.553 | 0.642 | 522 | 1386 | 96.2% | 4.14 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 217.59 | 8.22 | 9.89 | 287 | 1746.000 | 1746.200 | 1686.400–1830.600 | 100.00% | 100.00% |
| Rill | 222.13 | 8.19 | 9.79 | 287 | 1671.700 | 1671.900 | 1652.000–1795.500 | 99.99% | 100.00% |
| Tokio | 211.25 | 8.87 | 9.91 | 297 | 1933.500 | 1933.800 | 1773.100–1991.300 | 99.99% | 100.00% |
| C++ epoll | 227.46 | 7.86 | 9.63 | 275 | 1526.450 | 1526.650 | 1520.400–1695.700 | 99.99% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 1.80 | 0.70 | 7.54 | 2.16 | 0.77 | 9.10 | 0/4 |
| Rill | 1.81 | 0.71 | 7.49 | 2.17 | 0.76 | 9.07 | 0/4 |
| Tokio | 1.88 | 1.26 | 7.61 | 2.10 | 0.74 | 9.17 | 0/4 |
| C++ epoll | 1.78 | 0.50 | 7.38 | 2.19 | 0.77 | 8.86 | 0/4 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | ordinary | 217.59 | 8.22 | 9.89 | 0.00 | 54.4% | 1746.000 | 1746.200 | 0/4 |
| Rill before | loaded | 204.52 | 8.25 | 11.19 | 1.04 | 57.3% | 2141.650 | 2141.850 | 0/4 |
| Rill | ordinary | 222.13 | 8.19 | 9.79 | 0.00 | 54.5% | 1671.700 | 1671.900 | 0/4 |
| Rill | loaded | 206.02 | 8.27 | 11.06 | 1.03 | 57.0% | 2136.800 | 2137.000 | 0/4 |
| Tokio | ordinary | 211.25 | 8.87 | 9.91 | 0.00 | 52.5% | 1933.500 | 1933.800 | 0/4 |
| Tokio | loaded | 198.53 | 8.87 | 11.16 | 1.04 | 55.5% | 2328.400 | 2328.650 | 0/4 |
| C++ epoll | ordinary | 227.46 | 7.86 | 9.63 | 0.00 | 54.9% | 1526.450 | 1526.650 | 0/4 |
| C++ epoll | loaded | 207.34 | 7.96 | 11.18 | 1.03 | 58.2% | 2049.500 | 2049.750 | 0/4 |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill before | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill before | fixed | 1.0000 | 1.0000 | 0.95 | 0.00 | 0.0 |
| Rill before | loaded | 1.0000 | 1.0000 | 3.50 | 0.00 | 0.0 |
| Rill | saturated | 1.0000 | 1.0000 | 0.59 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 0.33 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 0.93 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 0.18 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 0.08 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 0.74 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 0.04 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 5.37 | 5.58 | 6.16 | 6.09–6.24 | 4/4 | 4.10 | 3.98 |
| Rill | 5.34 | 5.56 | 6.14 | 6.09–6.15 | 4/4 | 4.07 | 3.95 |
| Tokio | 3.19 | 4.82 | 9.70 | 9.68–9.71 | 0/4 | 7.67 | 7.54 |
| C++ epoll | 4.00 | 4.84 | 7.26 | 7.22–7.28 | 0/4 | 4.07 | 3.71 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
