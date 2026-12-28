# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill is the retained implementation. Candidate inlines receive span preparation and keeps pool rental and compaction out of line.

## Same-binary calibration

0/8 [blinded pairs](blind/summary.md) met all budgets. 15/16 trials verified at least 99% by cutoff. The calibration failed. Treat TCP results as descriptive.

## Isolated input replay

Median ns per visit to one of 4,096 slots. Each pair alternates order. All measured loops used zero managed bytes. The [call sites](input-code.txt) come from the Native AOT replay and the matched TCP server.

| Compiler | Read pattern | Before | Candidate | Lower pairs |
|---|---:|---:|---:|---:|
| JIT | Whole | 12.80 | 11.13 | 9/10 |
| JIT | Split | 16.41 | 11.57 | 10/10 |
| JIT | Compact | 18.47 | 19.21 | 4/10 |
| Native AOT | Whole | 12.72 | 10.91 | 9/10 |
| Native AOT | Split | 16.35 | 11.87 | 10/10 |
| Native AOT | Compact | 18.79 | 15.98 | 9/10 |

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 418.96 | 388.10–490.68 | 4/4 | 3.92 | 0.64 | 3.28 | 5.59 | 270 | 1323 | 94.1% | 4.75 | 2.84 |
| Candidate | 435.86 | 406.05–543.99 | 4/4 | 3.80 | 0.54 | 3.25 | 5.34 | 297 | 1378 | 94.6% | 4.75 | 3.24 |
| Tokio | 388.66 | 378.92–463.99 | 2/4 | 4.54 | 1.24 | 3.31 | 5.73 | 285 | 1136 | 95.7% | 8.35 | 2.85 |
| C++ epoll | 442.44 | 406.85–530.05 | 4/4 | 3.64 | 0.39 | 3.24 | 5.39 | 258 | 941 | 94.6% | 5.19 | 2.49 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 94.01 | 76.50–124.41 | 3/4 | 225.21 | 7.59 | 217.62 | 125.75 | 1493 | 5350 | 70.2% | 4.94 | 2.17 |
| Candidate | 94.67 | 73.16–129.67 | 3/4 | 217.47 | 7.15 | 209.69 | 132.18 | 1519 | 5332 | 67.7% | 4.94 | 2.39 |
| Tokio | 99.10 | 87.64–121.32 | 4/4 | 206.69 | 7.60 | 199.25 | 127.53 | 1361 | 3441 | 67.3% | 2.87 | 1.85 |
| C++ epoll | 106.98 | 87.73–116.88 | 4/4 | 187.89 | 2.98 | 185.34 | 121.42 | 1330 | 4385 | 73.4% | 3.11 | 3.17 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 7.30 | 6.80–9.21 | 4/4 | 0.263 | 0.040 | 0.223 | 0.283 | 106 | 286 | 95.4% | 4.00 | 2.07 |
| Candidate | 7.03 | 6.78–8.30 | 4/4 | 0.276 | 0.043 | 0.232 | 0.292 | 118 | 345 | 93.3% | 4.02 | 2.62 |
| Tokio | 7.75 | 6.78–8.76 | 4/4 | 0.246 | 0.041 | 0.206 | 0.268 | 109 | 346 | 92.9% | 2.06 | 2.59 |
| C++ epoll | 7.71 | 7.04–9.26 | 4/4 | 0.238 | 0.018 | 0.220 | 0.282 | 107 | 334 | 93.5% | 2.21 | 2.94 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 314.98 | 4.28 | 7.09 | 221 | 1.590 | 1.761 | 0.508–42.408 | 3.18% | 3.89% |
| Candidate | 314.98 | 4.06 | 6.92 | 217 | 4.551 | 4.703 | 0.655–9.130 | 3.59% | 4.16% |
| Tokio | 314.98 | 4.68 | 6.82 | 227 | 15.924 | 16.062 | 1.672–20.747 | 9.23% | 10.25% |
| C++ epoll | 314.99 | 3.79 | 6.57 | 187 | 0.492 | 0.652 | 0.340–5.060 | 0.96% | 1.32% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.35 | 0.66 | 3.62 | 2.23 | 0.85 | 6.26 | 0/4 |
| Candidate | 1.28 | 0.69 | 3.42 | 2.18 | 0.88 | 6.04 | 0/4 |
| Tokio | 1.47 | 1.37 | 3.36 | 2.15 | 0.82 | 5.93 | 0/4 |
| C++ epoll | 1.19 | 0.43 | 3.33 | 2.07 | 0.84 | 5.68 | 1/4 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | ordinary | 314.98 | 4.28 | 7.09 | 0.00 | 55.8% | 1.590 | 1.761 | 0/4 |
| Rill | loaded | 314.99 | 4.00 | 7.76 | 1.06 | 61.1% | 38.384 | 38.513 | 0/4 |
| Candidate | ordinary | 314.98 | 4.06 | 6.92 | 0.00 | 54.6% | 4.551 | 4.703 | 0/4 |
| Candidate | loaded | 314.98 | 4.06 | 7.79 | 1.05 | 61.6% | 7.415 | 7.549 | 0/4 |
| Tokio | ordinary | 314.98 | 4.68 | 6.82 | 0.00 | 53.5% | 15.924 | 16.062 | 0/4 |
| Tokio | loaded | 314.98 | 4.78 | 7.60 | 1.06 | 60.0% | 19.994 | 20.151 | 0/4 |
| C++ epoll | ordinary | 314.99 | 3.79 | 6.57 | 0.00 | 52.0% | 0.492 | 0.652 | 1/4 |
| C++ epoll | loaded | 314.98 | 4.08 | 8.05 | 1.06 | 63.3% | 9.929 | 10.068 | 0/4 |

## When did replies cross 500 µs?

Counts pool all four trials through drain. The first category was already late before encoding. The second crossed the threshold between dispatch and verification. Earlier requests can delay later dispatch.

| Server | Sender | Late before dispatch | Late after dispatch | Total late | Share already late |
|---|---:|---:|---:|---:|---:|
| Rill | ordinary | 320148 | 33522 | 353670 | 90.52% |
| Rill | loaded | 1747819 | 29993 | 1777812 | 98.31% |
| Candidate | ordinary | 213813 | 40243 | 254056 | 84.16% |
| Candidate | loaded | 427292 | 64203 | 491495 | 86.94% |
| Tokio | ordinary | 508633 | 62160 | 570793 | 89.11% |
| Tokio | loaded | 1428036 | 77979 | 1506015 | 94.82% |
| C++ epoll | ordinary | 72650 | 20641 | 93291 | 77.87% |
| C++ epoll | loaded | 1048382 | 56526 | 1104908 | 94.88% |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill | saturated | 1.0000 | 1.0000 | 0.83 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 8.93 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 11.48 | 0.00 | 0.0 |
| Candidate | saturated | 1.0000 | 1.0000 | 0.34 | 0.00 | 0.0 |
| Candidate | fixed | 1.0000 | 1.0000 | 8.16 | 0.00 | 0.0 |
| Candidate | loaded | 1.0000 | 1.0000 | 9.17 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 2.95 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 6.73 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 7.63 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 1.20 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 7.88 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 8.28 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.95 | 4.17 | 4.75 | 4.74–4.75 | 4/4 | 3.93 | 3.84 |
| Candidate | 3.95 | 4.16 | 4.75 | 4.74–4.75 | 4/4 | 3.93 | 3.84 |
| Tokio | 1.91 | 3.54 | 8.42 | 8.29–8.48 | 0/4 | 7.64 | 7.58 |
| C++ epoll | 1.93 | 2.77 | 5.19 | 5.19–5.19 | 4/4 | 4.11 | 3.70 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
