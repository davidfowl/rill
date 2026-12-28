# Shared CPU mask

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. The client and each server share four logical CPUs under SCHED_OTHER. Workers use their native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 285.91 | 275.21–292.58 | 0/3 | 5.29 | 0.68 | 4.61 | 7.24 | 806 | 3559 | 95.8% | 4.69 | 2.60 |
| Tokio | 262.62 | 257.47–278.36 | 0/3 | 6.78 | 1.45 | 5.46 | 6.48 | 813 | 2388 | 96.1% | 8.34 | 2.45 |
| C++ epoll | 263.31 | 256.13–277.77 | 0/3 | 5.91 | 0.63 | 5.21 | 7.69 | 811 | 3160 | 94.7% | 5.19 | 2.54 |
| libuv | 274.41 | 259.14–284.88 | 0/3 | 6.07 | 0.89 | 5.17 | 7.09 | 825 | 3303 | 89.1% | 6.77 | 2.41 |
| Netty | 219.96 | 216.54–237.14 | 0/3 | 8.23 | 2.67 | 5.45 | 7.52 | 834 | 3253 | 95.0% | 192.59 | 2.60 |
| Kestrel | 109.20 | 102.54–114.61 | 0/3 | 14.88 | 7.71 | 7.16 | 9.51 | 2705 | 5662 | 94.5% | 85.55 | 2.42 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 90.00 | 80.71–99.77 | 3/3 | 174.91 | 2.86 | 170.95 | 163.26 | 3137 | 8055 | 49.6% | 4.88 | 2.75 |
| Tokio | 86.12 | 82.14–93.15 | 3/3 | 175.53 | 3.60 | 171.63 | 163.67 | 3444 | 12749 | 94.5% | 2.89 | 2.68 |
| C++ epoll | 80.52 | 80.38–95.03 | 3/3 | 201.25 | 1.30 | 199.95 | 152.31 | 3625 | 7253 | 44.2% | 3.09 | 2.55 |
| libuv | 112.62 | 86.60–115.63 | 3/3 | 128.34 | 1.86 | 126.37 | 138.95 | 3091 | 9233 | 43.4% | 2.16 | 2.44 |
| Netty | 98.16 | 83.42–111.69 | 3/3 | 154.82 | 8.54 | 146.28 | 149.20 | 2968 | 8733 | 58.1% | 97.90 | 2.36 |
| Kestrel | 39.27 | 38.99–47.02 | 0/3 | 494.62 | 199.46 | 288.76 | 207.87 | 6366 | 16233 | 93.6% | 68.62 | 2.65 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.55 | 3.54–3.64 | 0/3 | 0.623 | 0.047 | 0.580 | 0.493 | 436 | 2059 | 50.6% | 4.01 | 3.44 |
| Tokio | 3.05 | 3.01–3.12 | 0/3 | 0.724 | 0.069 | 0.656 | 0.519 | 510 | 1335 | 90.5% | 1.99 | 2.52 |
| C++ epoll | 4.02 | 3.70–4.06 | 2/3 | 0.531 | 0.019 | 0.512 | 0.461 | 381 | 1337 | 20.0% | 2.21 | 2.89 |
| libuv | 3.88 | 3.58–3.91 | 0/3 | 0.580 | 0.032 | 0.550 | 0.451 | 459 | 1485 | 40.7% | 1.27 | 2.58 |
| Netty | 3.62 | 3.21–3.69 | 0/3 | 0.616 | 0.080 | 0.536 | 0.469 | 452 | 1926 | 49.0% | 132.40 | 3.55 |
| Kestrel | 2.05 | 1.98–2.15 | 0/3 | 0.938 | 0.274 | 0.655 | 0.699 | 968 | 3527 | 90.9% | 56.03 | 2.57 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 240.90 | 6.11 | 7.58 | 447 | 1216.100 | 1216.200 | 1119.800–1625.600 | 100.00% | 100.00% |
| Tokio | 228.06 | 6.76 | 6.52 | 523 | 1521.500 | 1521.600 | 1106.400–1649.400 | 99.99% | 100.00% |
| C++ epoll | 235.92 | 5.90 | 7.61 | 457 | 1252.700 | 1252.800 | 1102.500–1475.400 | 100.00% | 100.00% |
| libuv | 238.37 | 6.46 | 7.37 | 482 | 1262.900 | 1263.100 | 1048.300–1998.200 | 100.00% | 100.00% |
| Netty | 194.50 | 8.43 | 7.32 | 568 | 2230.800 | 2231.000 | 1852.700–2650.400 | 100.00% | 100.00% |
| Kestrel | 106.79 | 14.70 | 9.24 | 1877 | 7717.500 | 7719.700 | 7675.900–7932.000 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.47 | 0.79 | 5.29 | 1.83 | 0.81 | 6.77 | 0/3 |
| Tokio | 1.57 | 1.39 | 5.29 | 1.49 | 0.75 | 5.77 | 0/3 |
| C++ epoll | 1.41 | 0.63 | 5.30 | 1.83 | 0.76 | 6.85 | 0/3 |
| libuv | 1.55 | 1.01 | 5.45 | 1.73 | 0.80 | 6.57 | 0/3 |
| Netty | 1.67 | 2.67 | 5.64 | 1.49 | 0.72 | 6.63 | 0/3 |
| Kestrel | 1.56 | 7.22 | 7.41 | 0.99 | 0.89 | 8.34 | 0/3 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | ordinary | 240.90 | 6.11 | 7.58 | 0.00 | 46.9% | 1216.100 | 1216.200 | 0/3 |
| Rill | loaded | 214.99 | 6.80 | 8.83 | 1.11 | 49.1% | 1891.900 | 1892.000 | 0/3 |
| Tokio | ordinary | 228.06 | 6.76 | 6.52 | 0.00 | 37.2% | 1521.500 | 1521.600 | 0/3 |
| Tokio | loaded | 202.56 | 7.71 | 7.67 | 1.06 | 39.6% | 2173.000 | 2173.300 | 0/3 |
| C++ epoll | ordinary | 235.92 | 5.90 | 7.61 | 0.00 | 46.3% | 1252.700 | 1252.800 | 0/3 |
| C++ epoll | loaded | 194.60 | 6.50 | 9.55 | 1.12 | 49.8% | 2224.300 | 2224.400 | 0/3 |
| libuv | ordinary | 238.37 | 6.46 | 7.37 | 0.00 | 43.9% | 1262.900 | 1263.100 | 0/3 |
| libuv | loaded | 210.00 | 7.35 | 8.93 | 1.10 | 46.0% | 2180.600 | 2180.900 | 0/3 |
| Netty | ordinary | 194.50 | 8.43 | 7.32 | 0.00 | 37.9% | 2230.800 | 2231.000 | 0/3 |
| Netty | loaded | 183.53 | 8.64 | 8.79 | 1.10 | 41.2% | 2682.400 | 2682.700 | 0/3 |
| Kestrel | ordinary | 106.79 | 14.70 | 9.24 | 0.00 | 24.9% | 7717.500 | 7719.700 | 0/3 |
| Kestrel | loaded | 103.27 | 14.27 | 10.16 | 1.09 | 26.7% | 7910.200 | 7910.400 | 0/3 |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill | saturated | 1.0000 | 1.0000 | 11.25 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 12.59 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 18.64 | 0.01 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 7.76 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 6.94 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 10.82 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 7.71 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 15.57 | 0.01 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 29.84 | 0.02 | 0.0 |
| libuv | saturated | 1.0000 | 1.0000 | 15.08 | 0.00 | 0.0 |
| libuv | fixed | 1.0000 | 1.0000 | 22.76 | 0.01 | 0.0 |
| libuv | loaded | 1.0000 | 1.0000 | 12.88 | 0.00 | 0.0 |
| Netty | saturated | 1.0000 | 1.0000 | 4.11 | 0.00 | 0.0 |
| Netty | fixed | 1.0000 | 1.0000 | 11.24 | 0.00 | 0.0 |
| Netty | loaded | 1.0000 | 1.0000 | 15.45 | 0.01 | 0.0 |
| Kestrel | saturated | 1.0000 | 1.0000 | 382.96 | 0.22 | 0.0 |
| Kestrel | fixed | 1.0000 | 1.0000 | 420.02 | 0.19 | 0.0 |
| Kestrel | loaded | 1.0000 | 1.0000 | 430.18 | 0.16 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.90 | 4.12 | 4.71 | 4.69–4.75 | 3/3 | 3.88 | 3.80 |
| Tokio | 1.84 | 3.46 | 8.34 | 8.33–8.39 | 0/3 | 7.54 | 7.48 |
| C++ epoll | 1.94 | 2.78 | 5.19 | 5.18–5.19 | 3/3 | 4.11 | 3.71 |
| libuv | 1.14 | 2.56 | 6.77 | 6.76–6.77 | 3/3 | 6.15 | 6.11 |
| Netty | 69.75 | 93.77 | 130.42 | 119.86–130.45 | 0/3 | 129.00 | 128.50 |
| Kestrel | 49.95 | 60.31 | 83.92 | 83.88–83.97 | 0/3 | 65.64 | 50.11 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
