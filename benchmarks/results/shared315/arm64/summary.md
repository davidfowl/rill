# Shared CPU mask

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. The client and each server share four logical CPUs under SCHED_OTHER. Workers use their native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 196.86 | 189.83–198.34 | 0/3 | 8.47 | 0.87 | 7.59 | 11.16 | 663 | 1027 | 96.9% | 5.66 | 0.00 |
| Tokio | 192.87 | 189.54–201.16 | 0/3 | 7.76 | 1.20 | 6.55 | 10.24 | 1111 | 1774 | 98.4% | 9.23 | 0.00 |
| C++ epoll | 196.33 | 188.95–202.70 | 0/3 | 8.21 | 0.47 | 7.75 | 10.99 | 617 | 928 | 98.4% | 6.78 | 0.00 |
| libuv | 189.53 | 186.15–199.83 | 0/3 | 8.57 | 0.73 | 7.86 | 10.96 | 631 | 981 | 96.0% | 7.83 | 0.00 |
| Netty | 146.46 | 144.32–146.59 | 0/3 | 12.66 | 2.97 | 9.67 | 10.29 | 998 | 1329 | 97.9% | 153.57 | 0.00 |
| Kestrel | 102.71 | 99.65–103.13 | 0/3 | 20.30 | 8.20 | 12.09 | 12.93 | 2305 | 3640 | 94.2% | 90.28 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 98.79 | 97.63–101.62 | 3/3 | 165.33 | 3.61 | 161.72 | 171.81 | 1651 | 2859 | 73.2% | 5.74 | 0.00 |
| Tokio | 95.49 | 92.00–97.18 | 3/3 | 168.41 | 4.79 | 163.58 | 170.71 | 1954 | 2902 | 98.0% | 3.55 | 0.00 |
| C++ epoll | 99.35 | 97.25–100.12 | 3/3 | 163.35 | 1.69 | 161.66 | 166.91 | 1642 | 2707 | 43.2% | 4.55 | 0.00 |
| libuv | 99.45 | 98.03–100.93 | 3/3 | 164.65 | 3.37 | 161.28 | 170.55 | 1714 | 2800 | 67.0% | 3.11 | 0.00 |
| Netty | 95.47 | 94.23–95.80 | 3/3 | 178.55 | 13.40 | 165.15 | 170.80 | 1689 | 2630 | 75.7% | 101.64 | 0.00 |
| Kestrel | 58.02 | 58.01–58.95 | 0/3 | 379.51 | 172.05 | 207.47 | 177.32 | 2762 | 4160 | 97.3% | 72.39 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 2.94 | 2.87–2.96 | 0/3 | 0.644 | 0.054 | 0.590 | 0.705 | 536 | 1364 | 58.2% | 4.81 | 0.00 |
| Tokio | 2.66 | 2.63–2.75 | 0/3 | 0.610 | 0.075 | 0.534 | 0.684 | 503 | 1153 | 96.9% | 2.70 | 0.00 |
| C++ epoll | 2.91 | 2.88–2.98 | 0/3 | 0.643 | 0.030 | 0.612 | 0.716 | 550 | 1276 | 33.6% | 3.67 | 0.00 |
| libuv | 2.93 | 2.88–2.96 | 0/3 | 0.637 | 0.043 | 0.596 | 0.717 | 555 | 1331 | 62.2% | 2.23 | 0.00 |
| Netty | 2.50 | 2.49–2.55 | 0/3 | 0.840 | 0.157 | 0.682 | 0.748 | 664 | 1671 | 58.9% | 123.20 | 0.00 |
| Kestrel | 1.85 | 1.81–1.88 | 0/3 | 1.263 | 0.366 | 0.891 | 0.870 | 835 | 2450 | 87.2% | 59.83 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 168.67 | 8.63 | 9.80 | 544 | 3377.700 | 3377.900 | 3181.600–3473.400 | 100.00% | 100.00% |
| Tokio | 197.82 | 8.90 | 7.69 | 518 | 2336.800 | 2337.000 | 2174.100–3061.800 | 100.00% | 100.00% |
| C++ epoll | 188.44 | 7.93 | 8.54 | 519 | 2660.000 | 2660.200 | 2586.900–3102.700 | 100.00% | 100.00% |
| libuv | 173.31 | 8.52 | 9.70 | 550 | 3218.500 | 3218.800 | 3015.800–3597.200 | 100.00% | 100.00% |
| Netty | 135.06 | 12.79 | 9.97 | 765 | 5209.800 | 5210.200 | 4556.200–6018.800 | 99.99% | 100.00% |
| Kestrel | 96.99 | 21.02 | 11.99 | 1224 | 8854.700 | 8855.200 | 8149.800–11148.124 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.46 | 0.85 | 7.78 | 1.71 | 0.83 | 9.00 | 0/3 |
| Tokio | 1.77 | 1.37 | 7.45 | 1.52 | 0.75 | 6.94 | 0/3 |
| C++ epoll | 1.49 | 0.48 | 7.45 | 1.61 | 0.75 | 7.79 | 0/3 |
| libuv | 1.49 | 0.73 | 7.79 | 1.60 | 0.83 | 8.86 | 0/3 |
| Netty | 1.74 | 2.92 | 9.87 | 1.36 | 0.86 | 9.11 | 0/3 |
| Kestrel | 2.05 | 8.96 | 12.06 | 1.17 | 0.91 | 11.09 | 0/3 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | ordinary | 168.67 | 8.63 | 9.80 | 0.00 | 42.9% | 3377.700 | 3377.900 | 0/3 |
| Rill | loaded | 174.21 | 8.26 | 9.53 | 1.03 | 41.6% | 3180.800 | 3181.000 | 0/3 |
| Tokio | ordinary | 197.82 | 8.90 | 7.69 | 0.00 | 38.1% | 2336.800 | 2337.000 | 0/3 |
| Tokio | loaded | 186.11 | 8.72 | 8.70 | 1.03 | 40.8% | 2708.400 | 2708.600 | 0/3 |
| C++ epoll | ordinary | 188.44 | 7.93 | 8.54 | 0.00 | 40.3% | 2660.000 | 2660.200 | 0/3 |
| C++ epoll | loaded | 168.19 | 8.21 | 11.16 | 1.03 | 47.0% | 3433.300 | 3433.500 | 0/3 |
| libuv | ordinary | 173.31 | 8.52 | 9.70 | 0.00 | 40.0% | 3218.500 | 3218.800 | 0/3 |
| libuv | loaded | 163.92 | 8.56 | 10.10 | 1.03 | 41.9% | 3588.400 | 3588.700 | 0/3 |
| Netty | ordinary | 135.06 | 12.79 | 9.97 | 0.00 | 34.0% | 5209.800 | 5210.200 | 0/3 |
| Netty | loaded | 133.98 | 12.75 | 9.86 | 1.02 | 33.2% | 5304.100 | 5304.500 | 0/3 |
| Kestrel | ordinary | 96.99 | 21.02 | 11.99 | 0.00 | 29.4% | 8854.700 | 8855.200 | 0/3 |
| Kestrel | loaded | 88.69 | 20.39 | 16.19 | 1.04 | 35.6% | 10315.571 | 10315.879 | 0/3 |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill | saturated | 1.0000 | 1.0000 | 1.39 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 6.45 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 6.76 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 0.39 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 5.92 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 6.50 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 2.04 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 5.22 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 6.55 | 0.00 | 0.0 |
| libuv | saturated | 1.0000 | 1.0000 | 2.88 | 0.00 | 0.0 |
| libuv | fixed | 1.0000 | 1.0000 | 6.26 | 0.00 | 0.0 |
| libuv | loaded | 1.0000 | 1.0000 | 6.79 | 0.00 | 0.0 |
| Netty | saturated | 1.0000 | 1.0000 | 14.24 | 0.00 | 0.0 |
| Netty | fixed | 1.0000 | 1.0000 | 7.88 | 0.00 | 0.0 |
| Netty | loaded | 1.0000 | 1.0000 | 7.95 | 0.00 | 0.0 |
| Kestrel | saturated | 1.0000 | 1.0000 | 587.35 | 0.00 | 0.0 |
| Kestrel | fixed | 1.0000 | 1.0000 | 754.08 | 0.00 | 0.0 |
| Kestrel | loaded | 1.0000 | 1.0000 | 970.60 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.86 | 5.06 | 5.65 | 5.64–5.66 | 3/3 | 4.11 | 4.00 |
| Tokio | 2.72 | 4.34 | 9.22 | 9.22–9.23 | 0/3 | 7.57 | 7.44 |
| C++ epoll | 3.54 | 4.37 | 6.78 | 6.77–6.78 | 3/3 | 4.09 | 3.75 |
| libuv | 2.21 | 3.63 | 7.82 | 7.81–7.83 | 0/3 | 6.40 | 6.29 |
| Netty | 73.12 | 93.22 | 121.64 | 115.73–122.59 | 0/3 | 119.66 | 119.52 |
| Kestrel | 54.40 | 65.04 | 88.63 | 88.61–88.66 | 0/3 | 61.34 | 48.93 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
