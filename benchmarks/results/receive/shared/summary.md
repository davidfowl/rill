# Shared CPU mask

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. The client and each server share four logical CPUs under SCHED_OTHER. Workers use their native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Shutdown counters are enabled on Rill.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill scratch | 187.62 | 181.94–194.16 | 0/3 | 9.47 | 1.00 | 8.47 | 11.47 | 789 | 1226 | 97.8% | 10.25 | 0.00 |
| Tokio | 169.17 | 167.76–171.28 | 0/3 | 9.77 | 1.46 | 8.32 | 11.05 | 1216 | 2003 | 97.1% | 14.10 | 0.00 |
| C++ epoll | 190.69 | 186.59–192.67 | 0/3 | 9.05 | 0.72 | 8.34 | 11.29 | 894 | 1354 | 97.8% | 11.53 | 0.00 |
| libuv | 187.35 | 183.34–187.50 | 0/3 | 9.82 | 0.94 | 8.91 | 11.17 | 831 | 1218 | 98.4% | 12.46 | 0.00 |
| Netty | 152.53 | 151.17–156.56 | 0/3 | 11.41 | 2.70 | 8.70 | 11.66 | 946 | 1224 | 98.7% | 176.04 | 0.00 |
| Kestrel | 128.13 | 121.11–129.77 | 0/3 | 16.91 | 5.56 | 11.39 | 13.31 | 1341 | 2987 | 91.9% | 86.51 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill scratch | 103.70 | 103.41–104.38 | 3/3 | 198.30 | 1.82 | 196.48 | 123.92 | 1461 | 2841 | 61.4% | 7.80 | 0.00 |
| Tokio | 102.05 | 98.66–103.75 | 3/3 | 198.06 | 2.05 | 196.03 | 124.33 | 2043 | 4245 | 98.0% | 5.92 | 0.00 |
| C++ epoll | 106.08 | 104.83–106.68 | 3/3 | 193.90 | 0.99 | 192.91 | 120.93 | 1611 | 3109 | 36.5% | 6.64 | 0.00 |
| libuv | 104.46 | 104.39–105.95 | 3/3 | 195.11 | 1.39 | 193.71 | 123.46 | 1397 | 2550 | 71.1% | 5.16 | 0.00 |
| Netty | 101.23 | 99.59–103.42 | 3/3 | 202.16 | 6.08 | 196.84 | 126.69 | 1555 | 2980 | 85.9% | 106.67 | 0.00 |
| Kestrel | 58.76 | 58.60–59.31 | 0/3 | 406.61 | 163.67 | 242.54 | 150.97 | 2681 | 4062 | 96.1% | 73.76 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill scratch | 3.01 | 3.00–3.02 | 0/3 | 0.669 | 0.052 | 0.617 | 0.646 | 748 | 1823 | 63.2% | 6.87 | 0.00 |
| Tokio | 2.78 | 2.74–2.79 | 0/3 | 0.670 | 0.056 | 0.614 | 0.680 | 491 | 1677 | 85.6% | 5.05 | 0.00 |
| C++ epoll | 3.11 | 3.08–3.12 | 0/3 | 0.632 | 0.028 | 0.604 | 0.642 | 715 | 1863 | 57.2% | 5.74 | 0.00 |
| libuv | 2.99 | 2.95–3.06 | 0/3 | 0.670 | 0.042 | 0.628 | 0.642 | 653 | 1672 | 66.2% | 4.26 | 0.00 |
| Netty | 2.86 | 2.86–2.87 | 0/3 | 0.735 | 0.114 | 0.621 | 0.655 | 832 | 1921 | 57.3% | 125.73 | 0.00 |
| Kestrel | 2.24 | 2.20–2.27 | 0/3 | 0.990 | 0.217 | 0.772 | 0.755 | 779 | 2306 | 80.3% | 61.00 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill scratch | 187.16 | 9.45 | 11.34 | 897 | 2363.700 | 2364.000 | 2228.400–2482.200 | 100.00% | 100.00% |
| Tokio | 169.81 | 9.84 | 10.98 | 1243 | 3061.700 | 3062.400 | 2950.500–3187.700 | 100.00% | 100.00% |
| C++ epoll | 189.11 | 9.10 | 11.37 | 806 | 2316.800 | 2317.300 | 2206.900–2332.800 | 100.00% | 100.00% |
| libuv | 184.75 | 9.95 | 11.35 | 812 | 2498.000 | 2498.300 | 2461.400–2516.300 | 100.00% | 100.00% |
| Netty | 149.55 | 11.48 | 11.60 | 962 | 3909.300 | 3909.700 | 3651.400–4042.400 | 100.00% | 100.00% |
| Kestrel | 127.04 | 17.64 | 13.19 | 1375 | 5507.000 | 5507.200 | 5461.500–5609.800 | 100.00% | 100.00% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill scratch | 9.54 | 9.75 | 10.34 | 10.21–10.36 | 0/3 | 4.92 | 4.53 |
| Tokio | 7.59 | 9.21 | 14.09 | 14.03–14.10 | 0/3 | 8.57 | 8.15 |
| C++ epoll | 8.24 | 9.09 | 11.49 | 11.48–11.53 | 0/3 | 5.06 | 4.37 |
| libuv | 6.84 | 8.25 | 12.45 | 12.44–12.45 | 0/3 | 7.29 | 6.90 |
| Netty | 79.46 | 113.52 | 138.89 | 117.83–140.35 | 0/3 | 132.80 | 132.34 |
| Kestrel | 58.24 | 66.24 | 85.16 | 85.03–85.36 | 0/3 | 59.28 | 43.09 |

## Rill readiness counters

Includes admission, warm-up, final protocol checks and shutdown. These counters cover a longer period than the CPU and latency samples.

| Workload | Server | Polls per 1,000 turns | Repeated events | Turns |
| --- | --- | ---: | ---: | ---: |
| saturated | Rill scratch | 395.15 | 0 | 1529668 |
| fixed | Rill scratch | 392.28 | 0 | 1995944 |
| http | Rill scratch | 616.00 | 0 | 99314 |
| redis | Rill scratch | 309.52 | 0 | 1518647 |
| idle | Rill scratch | 1012.45 | 0 | 20480 |
