# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The 315K/s test uses pooled groups of 16 after a paced primer. At saturation each reply opens one slot.

After the initial 24 slots, refill 16 while eight positions remain outstanding. The senders sleep until the last arrival in each refill is due, with 1 ns timer slack. Each request keeps its own deadline.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 182.67 | 182.27–184.83 | 0/3 | 9.66 | 0.96 | 8.71 | 10.83 | 252 | 538 | 98.9% | 6.05 | 0.00 |
| Tokio | 188.17 | 187.44–190.11 | 0/3 | 9.92 | 1.53 | 8.36 | 10.53 | 220 | 397 | 98.9% | 9.77 | 0.00 |
| C++ epoll | 181.76 | 181.22–182.33 | 0/3 | 9.34 | 0.67 | 8.66 | 10.91 | 246 | 577 | 98.9% | 7.23 | 0.00 |
| libuv | 183.37 | 181.96–192.13 | 0/3 | 9.91 | 0.89 | 8.97 | 10.78 | 234 | 606 | 98.4% | 7.95 | 0.00 |
| Netty | 172.38 | 169.77–172.56 | 0/3 | 11.04 | 2.71 | 8.32 | 11.05 | 374 | 1162 | 97.6% | 130.63 | 0.00 |
| Kestrel | 109.46 | 109.02–109.91 | 0/3 | 18.13 | 6.03 | 12.08 | 13.37 | 750 | 1394 | 98.1% | 88.28 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 67.76 | 67.04–68.11 | 0/3 | 246.31 | 1.25 | 245.07 | 180.69 | 1916 | 3477 | 77.0% | 6.18 | 0.00 |
| Tokio | 69.16 | 68.55–69.92 | 0/3 | 241.62 | 1.22 | 240.41 | 165.74 | 1773 | 3267 | 96.3% | 4.25 | 0.00 |
| C++ epoll | 66.89 | 66.85–67.45 | 0/3 | 248.57 | 0.63 | 247.95 | 183.54 | 1947 | 3396 | 71.1% | 4.98 | 0.00 |
| libuv | 67.11 | 66.59–67.68 | 0/3 | 249.63 | 0.94 | 248.38 | 183.17 | 1949 | 2694 | 82.7% | 3.41 | 0.00 |
| Netty | 66.71 | 66.13–66.83 | 0/3 | 250.35 | 4.39 | 246.09 | 179.90 | 1530 | 3055 | 99.1% | 88.53 | 0.00 |
| Kestrel | 35.91 | 35.38–39.93 | 0/3 | 464.04 | 150.60 | 313.45 | 231.56 | 3749 | 4980 | 98.6% | 70.74 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 2.95 | 2.94–2.97 | 0/3 | 0.646 | 0.042 | 0.603 | 0.673 | 255 | 899 | 95.5% | 5.18 | 0.00 |
| Tokio | 2.99 | 2.97–3.01 | 0/3 | 0.652 | 0.053 | 0.599 | 0.664 | 239 | 406 | 96.5% | 3.43 | 0.00 |
| C++ epoll | 2.93 | 2.93–2.93 | 0/3 | 0.620 | 0.025 | 0.596 | 0.679 | 252 | 615 | 91.7% | 4.10 | 0.00 |
| libuv | 2.96 | 2.96–2.98 | 0/3 | 0.645 | 0.034 | 0.611 | 0.670 | 244 | 620 | 95.0% | 2.53 | 0.00 |
| Netty | 2.81 | 2.80–2.81 | 0/3 | 0.700 | 0.103 | 0.597 | 0.693 | 214 | 1421 | 95.8% | 113.76 | 0.00 |
| Kestrel | 1.98 | 1.97–1.98 | 0/3 | 1.001 | 0.192 | 0.812 | 0.825 | 354 | 3146 | 97.5% | 59.13 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 196.02 | 9.25 | 10.16 | 265 | 2455.000 | 2455.200 | 2257.200–2472.800 | 100.00% | 100.00% |
| Tokio | 192.66 | 9.79 | 9.92 | 268 | 2502.400 | 2502.600 | 2500.700–2686.000 | 100.00% | 100.00% |
| C++ epoll | 190.65 | 8.92 | 10.11 | 284 | 2526.300 | 2526.500 | 2139.000–2663.900 | 100.00% | 100.00% |
| libuv | 192.48 | 9.57 | 10.17 | 275 | 2480.200 | 2480.300 | 2470.300–2694.000 | 100.00% | 100.00% |
| Netty | 172.89 | 10.94 | 10.38 | 343 | 3246.800 | 3247.000 | 3158.800–3303.500 | 100.00% | 100.00% |
| Kestrel | 106.83 | 18.20 | 12.93 | 677 | 7633.800 | 7634.100 | 7618.700–7775.900 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.80 | 0.83 | 8.39 | 1.98 | 0.70 | 9.44 | 0/3 |
| Tokio | 1.89 | 1.58 | 8.29 | 1.91 | 0.71 | 9.21 | 0/3 |
| C++ epoll | 1.72 | 0.62 | 8.30 | 1.98 | 0.71 | 9.45 | 0/3 |
| libuv | 1.85 | 0.83 | 8.77 | 1.97 | 0.69 | 9.45 | 0/3 |
| Netty | 1.90 | 2.60 | 8.37 | 1.81 | 0.74 | 9.66 | 0/3 |
| Kestrel | 1.95 | 5.87 | 12.33 | 1.38 | 0.83 | 12.12 | 0/3 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 5.28 | 5.50 | 6.05 | 6.00–6.09 | 3/3 | 4.00 | 3.88 |
| Tokio | 3.23 | 4.85 | 9.72 | 9.71–9.77 | 0/3 | 7.57 | 7.43 |
| C++ epoll | 3.99 | 4.80 | 7.23 | 7.20–7.23 | 0/3 | 4.05 | 3.69 |
| libuv | 2.49 | 3.86 | 7.97 | 7.96–7.98 | 0/3 | 6.15 | 6.04 |
| Netty | 74.41 | 89.90 | 106.74 | 104.35–106.83 | 0/3 | 104.00 | 103.83 |
| Kestrel | 53.04 | 63.30 | 86.96 | 86.85–87.04 | 0/3 | 59.74 | 47.89 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
