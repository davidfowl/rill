# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill is the retained implementation. Candidate inlines receive span preparation and keeps pool rental and compaction out of line.

## Same-binary calibration

1/8 [blinded pairs](blind/summary.md) met all budgets. 3/16 trials verified at least 99% by cutoff. The calibration failed. Treat TCP results as descriptive.

## Isolated input replay

Median ns per visit to one of 4,096 slots. Each pair alternates order. All measured loops used zero managed bytes. The [call sites](input-code.txt) come from the Native AOT replay and the matched TCP server.

| Compiler | Read pattern | Before | Candidate | Lower pairs |
|---|---:|---:|---:|---:|
| JIT | Whole | 10.30 | 9.01 | 10/10 |
| JIT | Split | 13.61 | 10.54 | 10/10 |
| JIT | Compact | 16.61 | 15.11 | 10/10 |
| Native AOT | Whole | 11.19 | 9.86 | 10/10 |
| Native AOT | Split | 14.18 | 10.83 | 10/10 |
| Native AOT | Compact | 16.87 | 14.77 | 10/10 |

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 267.70 | 265.40–271.71 | 0/4 | 5.78 | 0.64 | 5.15 | 9.05 | 274 | 443 | 96.1% | 5.66 | 0.00 |
| Candidate | 260.75 | 258.04–267.35 | 0/4 | 5.95 | 0.65 | 5.31 | 9.25 | 288 | 517 | 94.8% | 5.66 | 0.00 |
| Tokio | 254.91 | 251.67–262.35 | 0/4 | 6.05 | 0.99 | 5.05 | 9.46 | 283 | 466 | 95.8% | 9.14 | 0.00 |
| C++ epoll | 265.69 | 259.67–269.07 | 0/4 | 5.63 | 0.35 | 5.30 | 9.35 | 275 | 447 | 96.8% | 6.78 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 99.42 | 97.39–99.81 | 4/4 | 165.24 | 3.83 | 161.33 | 170.85 | 1623 | 2454 | 93.0% | 5.69 | 0.00 |
| Candidate | 99.64 | 98.96–100.02 | 4/4 | 165.02 | 3.68 | 161.31 | 169.99 | 1602 | 2481 | 93.1% | 5.69 | 0.00 |
| Tokio | 99.11 | 98.26–99.28 | 4/4 | 166.01 | 5.53 | 160.47 | 170.43 | 1592 | 2025 | 93.9% | 3.41 | 0.00 |
| C++ epoll | 100.50 | 98.81–101.22 | 4/4 | 162.22 | 1.79 | 160.34 | 169.51 | 1588 | 2229 | 93.4% | 4.51 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.13 | 3.05–3.13 | 0/4 | 0.560 | 0.054 | 0.508 | 0.715 | 632 | 1358 | 86.4% | 4.76 | 0.00 |
| Candidate | 3.15 | 3.07–3.16 | 0/4 | 0.564 | 0.056 | 0.509 | 0.699 | 652 | 1354 | 88.2% | 4.76 | 0.00 |
| Tokio | 3.12 | 3.06–3.14 | 0/4 | 0.568 | 0.068 | 0.499 | 0.711 | 703 | 1371 | 88.9% | 2.58 | 0.00 |
| C++ epoll | 3.20 | 3.12–3.22 | 0/4 | 0.547 | 0.027 | 0.520 | 0.700 | 712 | 1388 | 88.4% | 3.60 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 290.11 | 5.75 | 7.94 | 219 | 332.400 | 332.550 | 33.127–344.000 | 99.98% | 100.00% |
| Candidate | 289.98 | 5.82 | 7.90 | 221 | 341.400 | 341.600 | 35.196–429.600 | 99.98% | 100.00% |
| Tokio | 284.72 | 5.89 | 8.09 | 223 | 420.350 | 420.500 | 32.454–491.200 | 99.98% | 99.99% |
| C++ epoll | 302.43 | 5.47 | 7.74 | 210 | 164.650 | 164.800 | 34.039–240.700 | 99.98% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.67 | 0.66 | 5.09 | 2.30 | 0.71 | 7.22 | 0/4 |
| Candidate | 1.68 | 0.65 | 5.16 | 2.29 | 0.71 | 7.19 | 0/4 |
| Tokio | 1.67 | 0.97 | 4.93 | 2.30 | 0.77 | 7.32 | 0/4 |
| C++ epoll | 1.64 | 0.33 | 5.13 | 2.34 | 0.70 | 7.06 | 0/4 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | ordinary | 290.11 | 5.75 | 7.94 | 0.00 | 57.7% | 332.400 | 332.550 | 0/4 |
| Rill | loaded | 262.14 | 5.81 | 9.30 | 1.02 | 61.2% | 788.100 | 788.300 | 0/4 |
| Candidate | ordinary | 289.98 | 5.82 | 7.90 | 0.00 | 57.5% | 341.400 | 341.600 | 0/4 |
| Candidate | loaded | 266.72 | 5.83 | 9.06 | 1.03 | 60.6% | 708.400 | 708.600 | 0/4 |
| Tokio | ordinary | 284.72 | 5.89 | 8.09 | 0.00 | 57.7% | 420.350 | 420.500 | 0/4 |
| Tokio | loaded | 282.69 | 6.08 | 7.93 | 1.03 | 56.3% | 442.350 | 442.450 | 0/4 |
| C++ epoll | ordinary | 302.43 | 5.47 | 7.74 | 0.00 | 58.5% | 164.650 | 164.800 | 0/4 |
| C++ epoll | loaded | 272.25 | 5.58 | 9.10 | 1.02 | 62.2% | 621.300 | 621.500 | 0/4 |

## When did replies cross 500 µs?

Counts pool all four trials through drain. The first category was already late before encoding. The second crossed the threshold between dispatch and verification. Earlier requests can delay later dispatch.

| Server | Sender | Late before dispatch | Late after dispatch | Total late | Share already late |
|---|---:|---:|---:|---:|---:|
| Rill | ordinary | 4106729 | 15118 | 4121847 | 99.63% |
| Rill | loaded | 5039685 | 187 | 5039872 | 100.00% |
| Candidate | ordinary | 4204851 | 16228 | 4221079 | 99.62% |
| Candidate | loaded | 5039640 | 264 | 5039904 | 99.99% |
| Tokio | ordinary | 4773992 | 10402 | 4784394 | 99.78% |
| Tokio | loaded | 5039670 | 202 | 5039872 | 100.00% |
| C++ epoll | ordinary | 4043778 | 4769 | 4048547 | 99.88% |
| C++ epoll | loaded | 5039512 | 330 | 5039842 | 99.99% |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Candidate | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Candidate | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Candidate | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 0.05 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 0.00 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.87 | 5.08 | 5.66 | 5.65–5.66 | 4/4 | 4.14 | 4.06 |
| Candidate | 4.87 | 5.07 | 5.66 | 5.66–5.66 | 4/4 | 4.14 | 4.06 |
| Tokio | 2.63 | 4.26 | 9.14 | 9.14–9.14 | 0/4 | 7.62 | 7.54 |
| C++ epoll | 3.54 | 4.36 | 6.78 | 6.77–6.78 | 4/4 | 4.12 | 3.81 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
