# WebSocket sender schedules

One listener, four worker and sender pairs under SCHED_BATCH. Every server runs the same compiled WebSocket parser. Rill runs the speed-optimized Native AOT build with wheel deadlines and reuse of drained reply arrays. All 4,096 sockets start active. Four go silent and must expire.

## Ordinary client

Each entry is the median of 3 four-second runs. Rates count replies verified strictly inside the interval. Latency and CPU include all catch-up work. RSS is the process sample after the last timed reply.

| Case | Server | Offered k/s | Verified k/s | Send p99 µs | Scheduled p99 ms (range) | Late at dispatch | Late at verification | Client cores | Server cores | Client µs/update | Server µs/update | RSS MiB | Steal % |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| fixed | Rill | 300 | 299.98 | 323 | 24.944 (16.774–36.460) | 10.26% | 11.12% | 2.63 | 1.36 | 8.76 | 4.55 | 6.93 | 1.50 |
| fixed | Tokio | 300 | 299.41 | 378 | 95.078 (48.417–228.200) | 33.48% | 34.58% | 2.43 | 1.52 | 8.15 | 5.10 | 10.79 | 1.89 |
| fixed | C++ | 300 | 299.98 | 354 | 22.325 (11.984–164.000) | 8.07% | 9.19% | 2.75 | 1.24 | 9.17 | 4.14 | 7.62 | 2.65 |
| full | Rill | 300 | 299.99 | 197 | 17.114 (6.864–21.579) | 7.93% | 8.25% | 2.64 | 1.33 | 8.81 | 4.44 | 6.93 | 1.55 |
| batch | Rill | 300 | 299.98 | 173 | 19.503 (19.231–25.410) | 13.37% | 14.41% | 2.63 | 1.36 | 8.77 | 4.53 | 6.91 | 1.44 |
| sleep | Rill | 300 | 299.98 | 151 | 18.348 (16.702–154.100) | 7.11% | 7.47% | 2.10 | 1.36 | 7.00 | 4.53 | 6.94 | 1.12 |
| sleep | Tokio | 300 | 299.98 | 161 | 24.537 (13.792–326.700) | 9.05% | 9.50% | 2.03 | 1.46 | 6.75 | 4.88 | 10.76 | 1.13 |
| sleep | C++ | 300 | 299.98 | 156 | 20.577 (9.248–22.094) | 8.56% | 8.91% | 2.08 | 1.27 | 6.93 | 4.23 | 7.62 | 0.54 |
| low-fixed | Rill | 200 | 199.99 | 475 | 10.758 (7.224–17.251) | 5.54% | 6.53% | 3.09 | 0.91 | 15.44 | 4.55 | 6.94 | 3.04 |
| low-sleep | Rill | 200 | 199.99 | 157 | 2.271 (1.467–5.438) | 1.96% | 2.44% | 1.58 | 0.93 | 7.88 | 4.67 | 6.93 | 0.74 |

## Diagnostic client

One separate eight-second Rill trial per case. A run starts when one sender goes from on time to at least 500 µs late at dispatch. It ends when that sender gets below 500 µs again. The longest interval before the first miss labels the whole run. Buildup means every interval was below the threshold. The labels include descheduling and do not identify a root cause.

| Case | Late starts | Runs | Longest run | First gap in send | In verify | In pacing | Startup or other | Buildup | Scheduled p99 ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| fixed | 415437 | 423 | 69248 | 43 | 51 | 8 | 5 | 316 | 96.245 |
| full | 224227 | 373 | 19706 | 29 | 61 | 8 | 5 | 270 | 23.237 |
| batch | 211009 | 581 | 18722 | 48 | 74 | 17 | 3 | 439 | 15.339 |
| sleep | 129431 | 372 | 15690 | 16 | 23 | 15 | 2 | 316 | 13.237 |
| low-fixed | 60691 | 331 | 5688 | 55 | 91 | 44 | 5 | 136 | 9.982 |
| low-sleep | 33763 | 538 | 897 | 33 | 48 | 92 | 1 | 364 | 1.687 |

### Linux scheduler samples

The middle six seconds of each diagnostic trial. Each percentage is summed thread time divided by four times the sample duration. Runnable time can overlap another thread’s CPU time. TCP retransmissions include the network namespace. Throttling and guest steal cover the full timed trial.

| Case | Client on CPU | Client runnable, waiting | Worker on CPU | Worker runnable, waiting | Retransmissions | Cgroup throttled ms | Guest steal % |
|---|---:|---:|---:|---:|---:|---:|---:|
| fixed | 64.94% | 29.02% | 34.32% | 61.89% | 0 | 201.7 | 1.87 |
| full | 65.72% | 28.06% | 33.64% | 58.06% | 0 | 172.7 | 1.60 |
| batch | 66.37% | 27.75% | 33.24% | 39.49% | 0 | 77.6 | 1.77 |
| sleep | 50.98% | 27.16% | 32.97% | 38.93% | 0 | 3.7 | 0.91 |
| low-fixed | 76.71% | 19.18% | 22.85% | 74.52% | 0 | 153.2 | 1.60 |
| low-sleep | 39.68% | 19.34% | 23.44% | 27.50% | 0 | 0.0 | 1.27 |
