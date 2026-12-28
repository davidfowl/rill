# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill is the retained implementation. Candidate inlines receive span preparation and keeps pool rental and compaction out of line.

## Same-binary calibration

6/8 [blinded pairs](blind/summary.md) met all budgets. 0/16 trials verified at least 99% by cutoff. The calibration failed. Treat TCP results as descriptive.

## Isolated input replay

Median ns per visit to one of 4,096 slots. Each pair alternates order. All measured loops used zero managed bytes. The [call sites](input-code.txt) come from the Native AOT replay and the matched TCP server.

| Compiler | Read pattern | Before | Candidate | Lower pairs |
|---|---:|---:|---:|---:|
| JIT | Whole | 10.62 | 9.14 | 10/10 |
| JIT | Split | 13.88 | 10.17 | 10/10 |
| JIT | Compact | 16.00 | 14.82 | 10/10 |
| Native AOT | Whole | 10.75 | 9.61 | 9/10 |
| Native AOT | Split | 14.16 | 9.98 | 10/10 |
| Native AOT | Compact | 16.11 | 13.79 | 10/10 |

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 231.67 | 230.75–232.42 | 0/4 | 8.05 | 0.70 | 7.35 | 9.10 | 312 | 665 | 97.2% | 6.16 | 0.00 |
| Candidate | 231.82 | 230.93–232.33 | 0/4 | 7.99 | 0.70 | 7.30 | 9.14 | 313 | 821 | 97.6% | 6.16 | 0.00 |
| Tokio | 222.46 | 220.28–223.82 | 0/4 | 8.66 | 1.25 | 7.39 | 9.17 | 324 | 1011 | 97.3% | 9.69 | 0.00 |
| C++ epoll | 236.88 | 236.52–237.43 | 0/4 | 7.68 | 0.47 | 7.21 | 9.10 | 300 | 675 | 97.9% | 7.27 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 107.91 | 107.18–108.67 | 4/4 | 185.95 | 1.46 | 184.54 | 122.68 | 1029 | 2894 | 96.2% | 6.31 | 0.00 |
| Candidate | 107.78 | 106.49–109.37 | 4/4 | 185.80 | 1.27 | 184.53 | 123.14 | 1039 | 2967 | 95.1% | 6.31 | 0.00 |
| Tokio | 106.93 | 105.51–107.95 | 4/4 | 187.50 | 2.06 | 185.31 | 123.39 | 1044 | 2609 | 97.1% | 4.10 | 0.00 |
| C++ epoll | 107.97 | 107.53–108.78 | 4/4 | 186.70 | 0.78 | 185.92 | 122.17 | 1020 | 2808 | 96.4% | 5.01 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.17 | 3.17–3.18 | 0/4 | 0.611 | 0.046 | 0.565 | 0.641 | 367 | 1617 | 96.4% | 5.41 | 0.00 |
| Candidate | 3.17 | 3.14–3.18 | 0/4 | 0.609 | 0.046 | 0.563 | 0.641 | 372 | 1608 | 96.4% | 5.47 | 0.00 |
| Tokio | 3.20 | 3.18–3.21 | 0/4 | 0.603 | 0.049 | 0.554 | 0.641 | 448 | 1477 | 97.2% | 3.26 | 0.00 |
| C++ epoll | 3.25 | 3.25–3.27 | 0/4 | 0.579 | 0.026 | 0.553 | 0.643 | 525 | 1396 | 95.9% | 4.12 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 231.22 | 8.09 | 9.02 | 270 | 1422.750 | 1422.950 | 1366.300–1591.800 | 99.99% | 100.00% |
| Candidate | 229.95 | 8.07 | 9.20 | 272 | 1489.100 | 1489.300 | 1301.300–1704.900 | 99.99% | 100.00% |
| Tokio | 221.12 | 8.73 | 9.27 | 285 | 1694.750 | 1694.950 | 1530.400–1820.800 | 99.99% | 100.00% |
| C++ epoll | 238.32 | 7.73 | 8.90 | 266 | 1253.400 | 1253.600 | 1222.400–1434.300 | 99.99% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.87 | 0.70 | 7.38 | 2.10 | 0.72 | 8.30 | 0/4 |
| Candidate | 1.85 | 0.68 | 7.41 | 2.11 | 0.74 | 8.45 | 0/4 |
| Tokio | 1.93 | 1.35 | 7.38 | 2.05 | 0.72 | 8.55 | 0/4 |
| C++ epoll | 1.85 | 0.46 | 7.27 | 2.13 | 0.72 | 8.17 | 0/4 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | ordinary | 231.22 | 8.09 | 9.02 | 0.00 | 52.4% | 1422.750 | 1422.950 | 0/4 |
| Rill | loaded | 218.83 | 8.05 | 10.04 | 1.04 | 55.2% | 1723.500 | 1723.700 | 0/4 |
| Candidate | ordinary | 229.95 | 8.07 | 9.20 | 0.00 | 52.9% | 1489.100 | 1489.300 | 0/4 |
| Candidate | loaded | 216.71 | 8.04 | 10.25 | 1.03 | 55.6% | 1789.000 | 1789.200 | 0/4 |
| Tokio | ordinary | 221.12 | 8.73 | 9.27 | 0.00 | 51.3% | 1694.750 | 1694.950 | 0/4 |
| Tokio | loaded | 210.73 | 8.67 | 10.19 | 1.03 | 53.8% | 1965.500 | 1965.700 | 0/4 |
| C++ epoll | ordinary | 238.32 | 7.73 | 8.90 | 0.00 | 53.3% | 1253.400 | 1253.600 | 0/4 |
| C++ epoll | loaded | 223.68 | 7.71 | 10.07 | 1.03 | 56.5% | 1611.600 | 1611.800 | 0/4 |

## When did replies cross 500 µs?

Counts pool all four trials through drain. The first category was already late before encoding. The second crossed the threshold between dispatch and verification. Earlier requests can delay later dispatch.

| Server | Sender | Late before dispatch | Late after dispatch | Total late | Share already late |
|---|---:|---:|---:|---:|---:|
| Rill | ordinary | 5039496 | 485 | 5039981 | 99.99% |
| Rill | loaded | 5039719 | 265 | 5039984 | 99.99% |
| Candidate | ordinary | 5039685 | 315 | 5040000 | 99.99% |
| Candidate | loaded | 5039670 | 298 | 5039968 | 99.99% |
| Tokio | ordinary | 5039622 | 362 | 5039984 | 99.99% |
| Tokio | loaded | 5039757 | 243 | 5040000 | 100.00% |
| C++ epoll | ordinary | 5039586 | 414 | 5040000 | 99.99% |
| C++ epoll | loaded | 5039725 | 275 | 5040000 | 99.99% |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 0.51 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Candidate | saturated | 1.0000 | 1.0000 | 1.52 | 0.00 | 0.0 |
| Candidate | fixed | 1.0000 | 1.0000 | 2.59 | 0.00 | 0.0 |
| Candidate | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 0.14 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.37 | 5.59 | 6.17 | 6.09–6.28 | 4/4 | 4.14 | 4.04 |
| Candidate | 5.38 | 5.60 | 6.18 | 6.16–6.21 | 4/4 | 4.15 | 4.05 |
| Tokio | 3.18 | 4.81 | 9.69 | 9.68–9.70 | 0/4 | 7.69 | 7.58 |
| C++ epoll | 3.97 | 4.81 | 7.23 | 7.22–7.24 | 0/4 | 4.09 | 3.75 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
