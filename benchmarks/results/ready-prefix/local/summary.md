# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before links all ready slots. The candidate keeps the front of an otherwise empty FIFO directly in the poll buffer. Only Scheduler.cs differs between the two servers.

Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 472.64 | 439.13–487.34 | 4/4 | 3.69 | 0.61 | 3.08 | 4.74 | 278 | 890 | 93.9% | 4.74 | 2.76 |
| Rill | 466.89 | 434.35–500.51 | 4/4 | 3.64 | 0.59 | 3.04 | 4.83 | 286 | 931 | 94.3% | 4.75 | 2.89 |
| Tokio | 419.40 | 411.10–474.65 | 4/4 | 4.14 | 1.00 | 3.04 | 5.26 | 314 | 1147 | 91.4% | 8.39 | 3.94 |
| C++ epoll | 481.53 | 449.41–535.03 | 4/4 | 3.47 | 0.35 | 3.12 | 4.81 | 263 | 1131 | 91.5% | 5.19 | 3.02 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 131.95 | 128.34–145.47 | 4/4 | 151.25 | 4.05 | 147.21 | 94.45 | 1128 | 3395 | 57.5% | 4.93 | 2.94 |
| Rill | 137.54 | 121.38–160.80 | 4/4 | 149.85 | 4.82 | 144.71 | 90.64 | 1105 | 4891 | 62.1% | 4.92 | 3.22 |
| Tokio | 128.31 | 117.20–137.31 | 4/4 | 160.33 | 5.94 | 154.47 | 93.47 | 1165 | 3529 | 67.8% | 2.91 | 3.17 |
| C++ epoll | 127.27 | 114.81–135.80 | 4/4 | 158.54 | 2.73 | 155.90 | 97.72 | 1129 | 3411 | 60.0% | 3.11 | 3.22 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 7.66 | 7.63–8.41 | 4/4 | 0.250 | 0.040 | 0.211 | 0.269 | 124 | 521 | 89.9% | 4.01 | 3.37 |
| Rill | 8.33 | 7.92–8.67 | 4/4 | 0.232 | 0.040 | 0.194 | 0.248 | 121 | 407 | 87.8% | 3.98 | 3.49 |
| Tokio | 8.22 | 8.11–8.61 | 4/4 | 0.230 | 0.037 | 0.192 | 0.254 | 120 | 371 | 91.1% | 2.03 | 3.37 |
| C++ epoll | 8.54 | 7.77–9.65 | 4/4 | 0.212 | 0.019 | 0.194 | 0.255 | 118 | 356 | 91.9% | 2.21 | 3.44 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 314.98 | 3.80 | 6.18 | 199 | 1.942 | 2.145 | 0.451–2.796 | 2.30% | 2.72% |
| Rill | 314.99 | 3.62 | 5.98 | 206 | 0.642 | 0.798 | 0.674–2.979 | 1.31% | 1.71% |
| Tokio | 314.98 | 4.12 | 5.85 | 216 | 1.521 | 1.719 | 0.414–28.103 | 1.55% | 1.93% |
| C++ epoll | 314.99 | 3.74 | 6.22 | 207 | 0.710 | 0.915 | 0.704–15.343 | 1.16% | 1.54% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 1.20 | 0.61 | 3.19 | 1.95 | 0.77 | 5.41 | 1/4 |
| Rill | 1.14 | 0.62 | 3.04 | 1.88 | 0.79 | 5.18 | 0/4 |
| Tokio | 1.30 | 1.06 | 3.06 | 1.84 | 0.72 | 5.14 | 1/4 |
| C++ epoll | 1.18 | 0.37 | 3.37 | 1.96 | 0.75 | 5.42 | 0/4 |

## Sender load at the same scheduled rate

The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.

| Server | Sender | Verified k/s | Server µs | Client µs | Added µs | Busy | Dispatch p99 ms | Scheduled p99 ms | Passes |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | ordinary | 314.98 | 3.80 | 6.18 | 0.00 | 48.9% | 1.942 | 2.145 | 1/4 |
| Rill before | loaded | 314.98 | 3.71 | 6.99 | 1.05 | 55.5% | 2.228 | 2.371 | 0/4 |
| Rill | ordinary | 314.99 | 3.62 | 5.98 | 0.00 | 47.2% | 0.642 | 0.798 | 0/4 |
| Rill | loaded | 314.98 | 3.58 | 6.94 | 1.05 | 54.8% | 1.427 | 1.572 | 1/4 |
| Tokio | ordinary | 314.98 | 4.12 | 5.85 | 0.00 | 46.4% | 1.521 | 1.719 | 1/4 |
| Tokio | loaded | 314.98 | 4.23 | 7.00 | 1.06 | 55.1% | 2.155 | 2.304 | 0/4 |
| C++ epoll | ordinary | 314.99 | 3.74 | 6.22 | 0.00 | 49.2% | 0.710 | 0.915 | 0/4 |
| C++ epoll | loaded | 314.99 | 3.58 | 6.96 | 1.05 | 55.0% | 3.071 | 3.224 | 0/4 |

## TCP counters

Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.

| Server | Mode | Request data/update | Reply data/update | Extra out/1K | Extra in/1K | Retransmits |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Rill before | saturated | 1.0000 | 1.0000 | 0.64 | 0.00 | 0.0 |
| Rill before | fixed | 1.0000 | 1.0000 | 7.76 | 0.00 | 0.0 |
| Rill before | loaded | 1.0000 | 1.0000 | 7.22 | 0.00 | 0.0 |
| Rill | saturated | 1.0000 | 1.0000 | 0.95 | 0.00 | 0.0 |
| Rill | fixed | 1.0000 | 1.0000 | 7.89 | 0.00 | 0.0 |
| Rill | loaded | 1.0000 | 1.0000 | 7.40 | 0.00 | 0.0 |
| Tokio | saturated | 1.0000 | 1.0000 | 2.74 | 0.00 | 0.0 |
| Tokio | fixed | 1.0000 | 1.0000 | 8.48 | 0.00 | 0.0 |
| Tokio | loaded | 1.0000 | 1.0000 | 6.97 | 0.00 | 0.0 |
| C++ epoll | saturated | 1.0000 | 1.0000 | 0.10 | 0.00 | 0.0 |
| C++ epoll | fixed | 1.0000 | 1.0000 | 7.25 | 0.00 | 0.0 |
| C++ epoll | loaded | 1.0000 | 1.0000 | 7.03 | 0.00 | 0.0 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.92 | 4.14 | 4.72 | 4.69–4.75 | 4/4 | 3.90 | 3.81 |
| Rill | 3.94 | 4.16 | 4.74 | 4.68–4.75 | 4/4 | 3.92 | 3.83 |
| Tokio | 1.89 | 3.52 | 8.40 | 8.29–8.48 | 0/4 | 7.62 | 7.56 |
| C++ epoll | 1.94 | 2.77 | 5.19 | 5.19–5.19 | 4/4 | 4.11 | 3.70 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
