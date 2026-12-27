# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Shutdown counters are enabled on Rill.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 173.14 | 164.35–177.73 | 0/4 | 10.96 | 1.13 | 9.84 | 12.00 | 430 | 1019 | 97.4% | 10.35 | 0.00 |
| Rill scratch | 173.70 | 170.45–174.96 | 0/4 | 11.00 | 1.14 | 9.88 | 11.92 | 428 | 1214 | 97.4% | 10.29 | 0.00 |
| Tokio | 172.01 | 169.54–173.49 | 0/4 | 11.29 | 1.48 | 9.83 | 11.84 | 453 | 1029 | 97.9% | 13.90 | 0.00 |
| C++ epoll | 170.95 | 155.74–179.91 | 0/4 | 10.49 | 0.65 | 9.88 | 12.05 | 1145 | 2237 | 91.9% | 11.53 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 48.11 | 47.82–48.98 | 0/4 | 531.85 | 1.96 | 529.89 | 159.28 | 1789 | 4166 | 97.4% | 7.85 | 0.00 |
| Rill scratch | 47.67 | 45.90–48.80 | 0/4 | 528.85 | 2.00 | 526.85 | 159.81 | 1828 | 4508 | 95.3% | 7.83 | 0.00 |
| Tokio | 84.42 | 83.67–84.51 | 4/4 | 245.02 | 2.24 | 242.77 | 149.22 | 1229 | 2262 | 96.8% | 5.76 | 0.00 |
| C++ epoll | 86.18 | 82.22–86.31 | 4/4 | 245.31 | 0.97 | 244.46 | 141.61 | 1176 | 2531 | 97.2% | 6.62 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 2.31 | 2.27–2.33 | 0/4 | 0.834 | 0.072 | 0.763 | 0.888 | 738 | 1583 | 95.6% | 6.97 | 0.00 |
| Rill scratch | 2.30 | 2.13–2.31 | 0/4 | 0.838 | 0.070 | 0.769 | 0.890 | 768 | 1619 | 96.7% | 6.88 | 0.00 |
| Tokio | 2.33 | 2.32–2.34 | 0/4 | 0.825 | 0.080 | 0.744 | 0.883 | 772 | 1494 | 97.6% | 4.90 | 0.00 |
| C++ epoll | 2.38 | 2.37–2.39 | 0/4 | 0.794 | 0.037 | 0.757 | 0.881 | 753 | 1473 | 96.3% | 5.74 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 300K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.2 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 173.95 | 10.94 | 11.97 | 411 | 2878.150 | 2878.500 | 2663.900–3069.800 | 100.00% | 100.00% |
| Rill scratch | 170.60 | 11.09 | 12.24 | 840 | 3381.700 | 3382.150 | 2952.200–3622.700 | 100.00% | 100.00% |
| Tokio | 173.05 | 11.24 | 11.86 | 425 | 2937.650 | 2937.950 | 2771.400–3168.400 | 100.00% | 100.00% |
| C++ epoll | 177.74 | 10.39 | 11.93 | 397 | 2691.550 | 2691.950 | 2495.200–2874.900 | 100.00% | 100.00% |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 9.51 | 9.71 | 10.30 | 10.22–10.35 | 0/4 | 4.85 | 4.45 |
| Rill scratch | 9.52 | 9.72 | 10.31 | 10.24–10.39 | 0/4 | 4.85 | 4.45 |
| Tokio | 7.41 | 9.05 | 13.92 | 13.87–13.99 | 0/4 | 8.58 | 8.19 |
| C++ epoll | 8.27 | 9.10 | 11.53 | 11.48–11.53 | 0/4 | 5.01 | 4.34 |

## Rill readiness counters

Includes admission, warm-up, final protocol checks and shutdown. These counters cover a longer period than the CPU and latency samples.

| Workload | Server | Polls per 1,000 turns | Repeated events | Turns |
| --- | --- | ---: | ---: | ---: |
| saturated | Rill before | 81.05 | 0 | 1060928 |
| saturated | Rill scratch | 81.03 | 0 | 1061934 |
| fixed | Rill before | 75.07 | 0 | 1572283 |
| fixed | Rill scratch | 75.39 | 0 | 1563219 |
| http | Rill before | 515.22 | 0 | 34232 |
| http | Rill scratch | 516.85 | 0 | 34071 |
| redis | Rill before | 190.86 | 0 | 868323 |
| redis | Rill scratch | 188.72 | 0 | 860926 |
| idle | Rill before | 1012.65 | 0 | 20480 |
| idle | Rill scratch | 1012.65 | 0 | 20480 |
