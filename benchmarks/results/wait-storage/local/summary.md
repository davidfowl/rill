# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before reserves native events on the stack per wait. The candidate keeps one native buffer on the stack per event loop. At 315K/s each sender sleeps until its group of 16 is due, with 1 ns timer slack. Each reply frees one slot at saturation.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 414.29 | 383.66–428.16 | 4/4 | 3.98 | 0.64 | 3.36 | 5.68 | 328 | 1928 | 89.4% | 4.69 | 3.27 |
| Rill | 401.74 | 388.23–415.12 | 4/4 | 4.18 | 0.65 | 3.47 | 5.82 | 307 | 1253 | 93.1% | 4.71 | 2.94 |
| Tokio | 387.42 | 364.75–449.43 | 2/4 | 4.54 | 1.10 | 3.33 | 5.74 | 300 | 1073 | 95.3% | 8.36 | 2.77 |
| C++ epoll | 429.16 | 406.41–436.09 | 4/4 | 3.77 | 0.45 | 3.33 | 5.56 | 304 | 1288 | 91.1% | 5.19 | 3.29 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 109.23 | 90.92–124.27 | 4/4 | 191.41 | 6.39 | 184.56 | 111.82 | 1457 | 5029 | 62.5% | 4.90 | 3.37 |
| Rill | 108.73 | 96.49–129.49 | 4/4 | 187.29 | 5.61 | 181.67 | 115.50 | 1325 | 5451 | 70.3% | 4.91 | 2.89 |
| Tokio | 120.93 | 115.55–123.95 | 4/4 | 171.99 | 7.45 | 165.32 | 99.36 | 1194 | 3877 | 63.3% | 2.85 | 3.35 |
| C++ epoll | 106.93 | 101.68–128.01 | 4/4 | 195.66 | 3.13 | 191.98 | 110.76 | 1381 | 4417 | 73.0% | 3.11 | 3.64 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 8.09 | 7.41–8.97 | 4/4 | 0.237 | 0.039 | 0.198 | 0.256 | 117 | 374 | 93.6% | 3.99 | 3.41 |
| Rill | 8.28 | 7.58–8.88 | 4/4 | 0.234 | 0.038 | 0.196 | 0.250 | 118 | 416 | 93.2% | 4.01 | 3.85 |
| Tokio | 8.15 | 7.72–8.56 | 4/4 | 0.234 | 0.039 | 0.196 | 0.256 | 124 | 322 | 91.3% | 2.06 | 3.57 |
| C++ epoll | 8.34 | 6.25–8.55 | 4/4 | 0.220 | 0.019 | 0.201 | 0.259 | 115 | 303 | 87.9% | 2.21 | 2.77 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 314.99 | 3.83 | 6.49 | 215 | 3.646 | 3.788 | 1.880–35.776 | 3.51% | 3.99% |
| Rill | 314.98 | 3.77 | 6.36 | 208 | 7.194 | 7.364 | 0.757–24.373 | 2.01% | 2.43% |
| Tokio | 314.89 | 4.33 | 6.22 | 229 | 3.796 | 3.981 | 1.179–65.200 | 3.98% | 4.45% |
| C++ epoll | 314.99 | 3.81 | 6.63 | 212 | 10.970 | 11.116 | 0.480–55.440 | 3.67% | 4.43% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 1.20 | 0.66 | 3.17 | 2.04 | 0.84 | 5.65 | 0/4 |
| Rill | 1.19 | 0.59 | 3.14 | 2.00 | 0.88 | 5.52 | 0/4 |
| Tokio | 1.36 | 1.25 | 3.08 | 1.96 | 0.84 | 5.39 | 0/4 |
| C++ epoll | 1.20 | 0.45 | 3.36 | 2.09 | 0.91 | 5.72 | 1/4 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.95 | 4.15 | 4.74 | 4.73–4.74 | 4/4 | 3.92 | 3.83 |
| Rill | 3.95 | 4.17 | 4.75 | 4.72–4.75 | 4/4 | 3.93 | 3.84 |
| Tokio | 1.85 | 3.48 | 8.36 | 8.29–8.39 | 0/4 | 7.58 | 7.52 |
| C++ epoll | 1.93 | 2.77 | 5.19 | 5.19–5.19 | 4/4 | 4.11 | 3.70 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
