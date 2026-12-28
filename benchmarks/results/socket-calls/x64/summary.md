# Paired workers and senders

Each cell is the median over 5 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four workers each share a logical CPU with their assigned client threads under SCHED_BATCH. WebSockets use one sender per worker.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill uses normal P/Invoke binding. Direct links recv and send to libc. Bridge links two native wrappers that capture errno on failure. At 315K/s senders reserve groups of 16, sleep until due and verify the entire group before refilling. At saturation each reply frees one slot.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 175.03 | 170.24–180.70 | 0/5 | 10.80 | 0.98 | 9.83 | 11.88 | 426 | 1877 | 95.4% | 6.17 | 0.00 |
| Direct | 176.82 | 170.09–180.72 | 0/5 | 10.83 | 1.02 | 9.83 | 11.59 | 440 | 2199 | 96.0% | 6.15 | 0.00 |
| Bridge | 177.75 | 171.73–180.37 | 0/5 | 10.79 | 1.04 | 9.75 | 11.54 | 436 | 1997 | 97.1% | 6.20 | 0.00 |
| C++ epoll | 182.34 | 181.35–185.60 | 0/5 | 10.31 | 0.63 | 9.68 | 11.39 | 424 | 1614 | 97.2% | 7.23 | 0.00 |
| Tokio | 176.46 | 166.11–178.20 | 0/5 | 11.16 | 1.56 | 9.64 | 11.39 | 444 | 1850 | 97.1% | 9.66 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 48.23 | 43.47–48.55 | 0/5 | 535.41 | 1.93 | 533.25 | 153.69 | 1798 | 4271 | 95.3% | 6.33 | 0.00 |
| Direct | 48.07 | 43.56–49.08 | 0/5 | 533.53 | 1.74 | 531.77 | 155.57 | 1814 | 4481 | 94.5% | 6.33 | 0.00 |
| Bridge | 48.22 | 42.83–48.73 | 0/5 | 534.37 | 2.17 | 532.63 | 157.65 | 1809 | 4371 | 94.9% | 6.36 | 0.00 |
| C++ epoll | 84.37 | 83.53–85.76 | 5/5 | 247.55 | 0.99 | 246.56 | 145.80 | 1210 | 3151 | 95.9% | 5.01 | 0.00 |
| Tokio | 85.39 | 82.09–86.08 | 5/5 | 246.99 | 2.46 | 244.31 | 142.87 | 1188 | 3497 | 96.0% | 4.13 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 2.29 | 2.25–2.31 | 0/5 | 0.837 | 0.069 | 0.767 | 0.897 | 748 | 1699 | 94.9% | 5.38 | 0.00 |
| Direct | 2.30 | 2.29–2.32 | 0/5 | 0.837 | 0.071 | 0.765 | 0.894 | 754 | 1618 | 95.9% | 5.37 | 0.00 |
| Bridge | 2.29 | 2.29–2.32 | 0/5 | 0.835 | 0.068 | 0.765 | 0.895 | 735 | 1638 | 95.7% | 5.39 | 0.00 |
| C++ epoll | 2.36 | 2.36–2.37 | 0/5 | 0.795 | 0.039 | 0.756 | 0.886 | 793 | 1531 | 95.8% | 4.13 | 0.00 |
| Tokio | 2.32 | 2.32–2.33 | 0/5 | 0.825 | 0.079 | 0.746 | 0.886 | 753 | 1524 | 96.5% | 3.30 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 182.88 | 10.56 | 11.08 | 342 | 2836.500 | 2836.800 | 2787.600–2903.500 | 100.00% | 100.00% |
| Direct | 181.93 | 10.67 | 11.08 | 343 | 2869.500 | 2869.800 | 2831.300–3552.600 | 100.00% | 100.00% |
| Bridge | 178.01 | 10.67 | 11.48 | 351 | 2997.400 | 2997.700 | 2850.800–3200.600 | 100.00% | 100.00% |
| C++ epoll | 187.38 | 10.11 | 10.98 | 333 | 2661.700 | 2662.000 | 2586.400–2924.800 | 100.00% | 100.00% |
| Tokio | 174.17 | 11.27 | 11.40 | 369 | 3322.000 | 3322.300 | 3041.100–3552.000 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.94 | 0.94 | 9.60 | 2.03 | 0.90 | 10.17 | 0/5 |
| Direct | 1.95 | 0.99 | 9.71 | 2.02 | 0.95 | 10.14 | 0/5 |
| Bridge | 1.91 | 1.00 | 9.69 | 2.04 | 0.95 | 10.52 | 0/5 |
| C++ epoll | 1.90 | 0.60 | 9.48 | 2.07 | 0.88 | 10.06 | 0/5 |
| Tokio | 1.94 | 1.51 | 9.74 | 1.97 | 0.95 | 10.40 | 0/5 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.38 | 5.58 | 6.16 | 6.05–6.22 | 5/5 | 4.03 | 3.92 |
| Direct | 5.32 | 5.52 | 6.11 | 6.06–6.24 | 5/5 | 4.04 | 3.93 |
| Bridge | 5.44 | 5.64 | 6.22 | 6.16–6.26 | 5/5 | 4.11 | 4.00 |
| C++ epoll | 4.01 | 4.85 | 7.27 | 7.24–7.29 | 0/5 | 4.10 | 3.75 |
| Tokio | 3.21 | 4.84 | 9.71 | 9.66–9.72 | 0/5 | 7.70 | 7.58 |
