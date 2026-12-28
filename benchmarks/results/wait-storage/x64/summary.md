# Paired workers and senders

Each cell is the median over 4 trials on a single Linux runner. Ranges span every trial. Each trial has 2 seconds of warm-up and four measured seconds. Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

Rill before reserves native events on the stack per wait. The candidate keeps one native buffer on the stack per event loop. At 315K/s each sender sleeps until its group of 16 is due, with 1 ns timer slack. Each reply frees one slot at saturation.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 211.96 | 208.64–217.03 | 0/4 | 8.36 | 0.76 | 7.60 | 10.39 | 336 | 1222 | 96.9% | 6.17 | 0.00 |
| Rill | 211.13 | 207.13–220.68 | 0/4 | 8.35 | 0.79 | 7.54 | 10.46 | 338 | 1177 | 97.3% | 6.18 | 0.00 |
| Tokio | 207.56 | 201.77–215.29 | 0/4 | 8.89 | 1.33 | 7.55 | 10.20 | 350 | 1158 | 97.3% | 9.66 | 0.00 |
| C++ epoll | 217.91 | 214.90–219.76 | 0/4 | 7.93 | 0.50 | 7.44 | 10.29 | 326 | 1021 | 96.5% | 7.24 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 107.08 | 105.02–107.17 | 4/4 | 187.93 | 1.48 | 186.37 | 123.62 | 1050 | 2934 | 96.9% | 6.34 | 0.00 |
| Rill | 106.24 | 103.21–107.48 | 4/4 | 187.85 | 1.49 | 186.37 | 125.72 | 1059 | 3175 | 97.3% | 6.31 | 0.00 |
| Tokio | 106.04 | 102.70–106.93 | 4/4 | 188.85 | 2.01 | 186.67 | 125.33 | 1063 | 2999 | 96.1% | 4.12 | 0.00 |
| C++ epoll | 106.76 | 103.37–108.53 | 4/4 | 187.96 | 0.79 | 187.17 | 122.29 | 1043 | 2662 | 97.5% | 5.00 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 3.18 | 3.17–3.19 | 0/4 | 0.610 | 0.046 | 0.564 | 0.641 | 360 | 1581 | 96.2% | 5.37 | 0.00 |
| Rill | 3.15 | 3.12–3.23 | 0/4 | 0.609 | 0.045 | 0.563 | 0.641 | 392 | 1663 | 96.8% | 5.37 | 0.00 |
| Tokio | 3.20 | 3.19–3.20 | 0/4 | 0.603 | 0.049 | 0.554 | 0.641 | 449 | 1537 | 95.9% | 3.28 | 0.00 |
| C++ epoll | 3.26 | 3.25–3.26 | 0/4 | 0.578 | 0.025 | 0.552 | 0.644 | 514 | 1387 | 95.4% | 4.12 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 216.33 | 8.35 | 10.11 | 290 | 1835.700 | 1835.950 | 1714.300–1912.600 | 99.99% | 100.00% |
| Rill | 216.56 | 8.33 | 10.00 | 287 | 1794.900 | 1795.150 | 1642.400–1941.000 | 99.99% | 100.00% |
| Tokio | 207.16 | 9.00 | 10.04 | 302 | 2032.850 | 2033.050 | 1849.400–2229.400 | 99.99% | 100.00% |
| C++ epoll | 220.72 | 7.98 | 9.96 | 281 | 1671.300 | 1671.500 | 1455.000–1890.600 | 99.99% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 1.80 | 0.80 | 7.56 | 2.17 | 0.77 | 9.33 | 0/4 |
| Rill | 1.81 | 0.77 | 7.55 | 2.17 | 0.74 | 9.25 | 0/4 |
| Tokio | 1.87 | 1.40 | 7.60 | 2.09 | 0.76 | 9.31 | 0/4 |
| C++ epoll | 1.77 | 0.49 | 7.48 | 2.21 | 0.73 | 9.20 | 0/4 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill before | 5.36 | 5.57 | 6.15 | 6.09–6.18 | 4/4 | 4.09 | 3.97 |
| Rill | 5.33 | 5.54 | 6.13 | 6.04–6.28 | 4/4 | 4.07 | 3.96 |
| Tokio | 3.15 | 4.78 | 9.65 | 9.64–9.67 | 0/4 | 7.68 | 7.56 |
| C++ epoll | 4.00 | 4.84 | 7.26 | 7.23–7.28 | 0/4 | 4.10 | 3.74 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
