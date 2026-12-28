# Shared CPU mask

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. The client and each server share four logical CPUs under SCHED_OTHER. Workers use their native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 148.36 | 146.83–149.40 | 0/3 | 11.94 | 1.09 | 10.81 | 12.67 | 957 | 1256 | 98.6% | 6.27 | 0.00 |
| Tokio | 151.22 | 136.58–151.76 | 0/3 | 11.97 | 1.58 | 10.43 | 12.10 | 1410 | 2382 | 98.0% | 9.81 | 0.00 |
| C++ epoll | 150.68 | 150.32–151.08 | 0/3 | 11.53 | 0.76 | 10.77 | 12.56 | 936 | 1223 | 98.6% | 7.27 | 0.00 |
| libuv | 143.80 | 142.91–144.55 | 0/3 | 12.51 | 1.03 | 11.45 | 12.87 | 985 | 1270 | 97.9% | 8.19 | 0.00 |
| Netty | 129.79 | 110.44–130.14 | 0/3 | 14.62 | 3.46 | 11.29 | 13.61 | 1110 | 1577 | 97.7% | 151.72 | 0.00 |
| Kestrel | 84.61 | 84.02–85.30 | 0/3 | 22.87 | 9.43 | 13.36 | 20.34 | 3189 | 4590 | 96.4% | 89.00 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 82.49 | 81.36–83.81 | 3/3 | 251.23 | 1.78 | 249.43 | 155.82 | 1780 | 3097 | 63.4% | 6.37 | 0.00 |
| Tokio | 79.36 | 78.75–80.02 | 1/3 | 257.18 | 2.64 | 254.67 | 159.59 | 2364 | 3863 | 97.2% | 4.27 | 0.00 |
| C++ epoll | 83.60 | 82.16–85.51 | 3/3 | 253.25 | 1.00 | 252.27 | 142.17 | 2326 | 3744 | 35.3% | 5.04 | 0.00 |
| libuv | 83.33 | 81.00–83.83 | 3/3 | 257.85 | 1.75 | 256.10 | 142.01 | 1776 | 3379 | 73.2% | 3.55 | 0.00 |
| Netty | 77.71 | 74.03–78.83 | 0/3 | 264.73 | 9.34 | 254.00 | 161.55 | 2118 | 3919 | 70.7% | 109.27 | 0.00 |
| Kestrel | 50.77 | 50.72–51.14 | 0/3 | 471.96 | 162.74 | 309.27 | 169.38 | 3039 | 4695 | 96.2% | 71.16 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 2.22 | 2.17–2.23 | 0/3 | 0.903 | 0.074 | 0.832 | 0.885 | 1029 | 1920 | 68.0% | 5.43 | 0.00 |
| Tokio | 2.08 | 2.08–2.08 | 0/3 | 0.919 | 0.092 | 0.822 | 0.927 | 846 | 1940 | 94.7% | 3.42 | 0.00 |
| C++ epoll | 2.27 | 2.27–2.29 | 0/3 | 0.868 | 0.043 | 0.825 | 0.878 | 834 | 1799 | 47.4% | 4.12 | 0.00 |
| libuv | 2.23 | 2.22–2.23 | 0/3 | 0.913 | 0.059 | 0.854 | 0.878 | 798 | 1717 | 58.6% | 2.63 | 0.00 |
| Netty | 2.06 | 1.98–2.08 | 0/3 | 1.026 | 0.181 | 0.846 | 0.903 | 1003 | 2067 | 57.8% | 121.62 | 0.00 |
| Kestrel | 1.63 | 1.61–1.64 | 0/3 | 1.350 | 0.308 | 1.040 | 1.055 | 1068 | 2548 | 85.8% | 59.19 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 130.84 | 12.62 | 13.46 | 682 | 5543.400 | 5543.600 | 5514.900–5606.200 | 100.00% | 100.00% |
| Tokio | 140.52 | 12.56 | 12.23 | 730 | 4899.500 | 4899.900 | 4877.400–5586.700 | 100.00% | 100.00% |
| C++ epoll | 135.01 | 12.03 | 13.12 | 656 | 5223.900 | 5224.300 | 5185.700–5226.800 | 100.00% | 100.00% |
| libuv | 128.07 | 13.07 | 13.43 | 697 | 5723.900 | 5724.200 | 5662.400–5739.100 | 100.00% | 100.00% |
| Netty | 113.55 | 15.48 | 14.67 | 897 | 7340.900 | 7341.200 | 6916.900–7425.800 | 100.00% | 100.00% |
| Kestrel | 80.42 | 22.02 | 19.68 | 1313 | 11625.336 | 11626.033 | 11547.833–11640.419 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.66 | 1.18 | 11.45 | 1.76 | 1.06 | 12.41 | 0/3 |
| Tokio | 1.76 | 1.66 | 10.93 | 1.72 | 1.04 | 11.19 | 0/3 |
| C++ epoll | 1.64 | 0.76 | 11.27 | 1.78 | 1.03 | 12.09 | 0/3 |
| libuv | 1.69 | 1.11 | 11.96 | 1.73 | 1.07 | 12.33 | 0/3 |
| Netty | 1.71 | 3.62 | 11.90 | 1.62 | 1.14 | 13.54 | 0/3 |
| Kestrel | 1.78 | 8.68 | 13.33 | 1.59 | 1.17 | 18.51 | 0/3 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | ordinary | 130.84 | 12.62 | 13.46 | 0.00 | 44.0% | 5543.400 | 5543.600 | 0/3 |
| Rill | loaded | 125.85 | 12.59 | 14.36 | 1.04 | 45.5% | 5876.100 | 5876.400 | 0/3 |
| Tokio | ordinary | 140.52 | 12.56 | 12.23 | 0.00 | 42.9% | 4899.500 | 4899.900 | 0/3 |
| Tokio | loaded | 133.99 | 12.62 | 13.33 | 1.04 | 44.9% | 5314.500 | 5314.900 | 0/3 |
| C++ epoll | ordinary | 135.01 | 12.03 | 13.12 | 0.00 | 44.5% | 5223.900 | 5224.300 | 0/3 |
| C++ epoll | loaded | 128.64 | 12.10 | 14.34 | 1.04 | 46.4% | 5686.800 | 5687.100 | 0/3 |
| libuv | ordinary | 128.07 | 13.07 | 13.43 | 0.00 | 43.3% | 5723.900 | 5724.200 | 0/3 |
| libuv | loaded | 123.00 | 13.08 | 14.69 | 1.04 | 44.9% | 6266.200 | 6266.500 | 0/3 |
| Netty | ordinary | 113.55 | 15.48 | 14.67 | 0.00 | 40.6% | 7340.900 | 7341.200 | 0/3 |
| Netty | loaded | 110.05 | 15.30 | 15.64 | 1.05 | 43.0% | 7346.000 | 7346.500 | 0/3 |
| Kestrel | ordinary | 80.42 | 22.02 | 19.68 | 0.00 | 39.8% | 11625.336 | 11626.033 | 0/3 |
| Kestrel | loaded | 78.22 | 21.97 | 20.87 | 1.05 | 40.2% | 12394.125 | 12394.470 | 0/3 |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill | saturated | 1.0000 | 1.0000 | 16.58 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 15.51 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 15.98 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 17.33 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 10.42 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 15.20 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 15.52 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 8.80 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 15.71 | 0.00 | 0.0 |
| libuv | saturated | 1.0000 | 1.0000 | 17.76 | 0.00 | 0.0 |
| libuv | fixed | 1.0000 | 1.0000 | 15.48 | 0.00 | 0.0 |
| libuv | loaded | 1.0000 | 1.0000 | 46.43 | 0.00 | 0.0 |
| Netty | saturated | 1.0000 | 1.0000 | 37.74 | 0.01 | 0.0 |
| Netty | fixed | 1.0000 | 1.0000 | 153.56 | 0.01 | 0.0 |
| Netty | loaded | 1.0000 | 1.0000 | 158.25 | 0.02 | 0.0 |
| Kestrel | saturated | 1.0000 | 1.0000 | 995.89 | 0.00 | 0.0 |
| Kestrel | fixed | 1.0000 | 1.0000 | 1000.00 | 0.00 | 0.0 |
| Kestrel | loaded | 1.0000 | 1.0000 | 1000.00 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.41 | 5.63 | 6.22 | 6.21–6.31 | 3/3 | 4.16 | 4.04 |
| Tokio | 3.36 | 4.98 | 9.86 | 9.81–9.87 | 0/3 | 7.65 | 7.49 |
| C++ epoll | 4.00 | 4.85 | 7.26 | 7.23–7.29 | 0/3 | 4.11 | 3.72 |
| libuv | 2.61 | 4.02 | 8.22 | 8.16–8.22 | 0/3 | 6.40 | 6.29 |
| Netty | 75.15 | 98.65 | 137.60 | 134.77–139.76 | 0/3 | 134.80 | 134.62 |
| Kestrel | 53.37 | 63.77 | 87.35 | 87.28–87.37 | 0/3 | 60.17 | 48.30 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
