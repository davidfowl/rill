# Separate client and server CPU masks

Each cell is the median over 3 trials on a single Linux runner. Ranges span every trial. Each trial has 4 seconds of warm-up and four measured seconds. Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.

Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching. Rill runs without diagnostic lifetime counters.

The 315K/s test uses pooled groups of 16 after a paced primer. At saturation each reply opens one slot.

After the initial 24 slots, refill 16 while eight positions remain outstanding. The senders sleep until the last arrival in each refill is due, with 1 ns timer slack. Each request keeps its own deadline.

## Stateful WebSocket saturation

| Server | Verified k/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 189.70 | 189.20–193.73 | 0/3 | 7.79 | 0.78 | 6.99 | 10.45 | 213 | 604 | 99.5% | 5.49 | 0.00 |
| Tokio | 213.37 | 206.64–215.04 | 0/3 | 8.15 | 1.30 | 6.85 | 9.31 | 190 | 294 | 98.0% | 9.19 | 0.00 |
| C++ epoll | 185.52 | 185.10–187.50 | 0/3 | 7.66 | 0.51 | 7.19 | 10.64 | 218 | 621 | 97.3% | 6.75 | 0.00 |
| libuv | 190.19 | 187.68–197.55 | 0/3 | 7.90 | 0.75 | 7.14 | 10.42 | 217 | 735 | 98.4% | 7.58 | 0.00 |
| Netty | 157.52 | 154.59–157.71 | 0/3 | 12.06 | 2.67 | 9.42 | 10.41 | 370 | 1238 | 98.7% | 122.36 | 0.00 |
| Kestrel | 97.15 | 96.73–100.01 | 0/3 | 19.94 | 6.64 | 13.23 | 13.02 | 730 | 1381 | 97.9% | 89.54 | 0.00 |

Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## HTTP, 1 MiB bodies

| Server | Gbit/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 93.61 | 91.00–100.94 | 3/3 | 177.61 | 2.46 | 175.14 | 167.20 | 1282 | 2929 | 93.4% | 5.59 | 0.00 |
| Tokio | 93.48 | 91.45–94.91 | 3/3 | 177.87 | 2.87 | 175.18 | 168.13 | 1260 | 2274 | 98.3% | 3.51 | 0.00 |
| C++ epoll | 89.80 | 76.63–96.57 | 2/3 | 176.20 | 0.87 | 175.38 | 171.55 | 1484 | 2940 | 87.5% | 4.53 | 0.00 |
| libuv | 96.77 | 91.70–99.06 | 3/3 | 171.60 | 1.52 | 170.08 | 164.65 | 1273 | 3078 | 92.8% | 3.00 | 0.00 |
| Netty | 83.90 | 83.00–87.19 | 3/3 | 198.41 | 11.11 | 186.67 | 172.06 | 1168 | 2942 | 98.5% | 87.38 | 0.00 |
| Kestrel | 38.96 | 38.67–39.41 | 0/3 | 426.13 | 172.71 | 256.40 | 216.88 | 3646 | 5964 | 98.3% | 71.63 | 0.00 |

Passes require over 80 Gbit/s of verified body bytes with ordinary writes.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## Redis, pipelines of 16 GETs

| Server | M GET/s | Range | Passes | Server µs | User µs | Kernel µs | Client µs | p99 µs | p99.9 µs | Progress | Active RSS MiB | Guest steal % |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 3.03 | 2.91–3.12 | 0/3 | 0.494 | 0.040 | 0.455 | 0.651 | 268 | 3099 | 79.2% | 4.66 | 0.00 |
| Tokio | 3.15 | 3.06–3.23 | 0/3 | 0.555 | 0.088 | 0.471 | 0.625 | 234 | 382 | 92.9% | 2.67 | 0.00 |
| C++ epoll | 3.02 | 2.97–3.21 | 0/3 | 0.459 | 0.023 | 0.437 | 0.622 | 244 | 875 | 86.2% | 3.64 | 0.00 |
| libuv | 2.92 | 2.88–3.06 | 0/3 | 0.476 | 0.029 | 0.445 | 0.651 | 265 | 3113 | 92.6% | 2.11 | 0.00 |
| Netty | 2.71 | 2.70–2.73 | 0/3 | 0.731 | 0.128 | 0.595 | 0.665 | 227 | 942 | 97.4% | 109.79 | 0.00 |
| Kestrel | 1.61 | 1.61–1.65 | 0/3 | 1.229 | 0.341 | 0.892 | 0.714 | 473 | 3177 | 97.7% | 60.25 | 0.00 |

Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.

Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.

## 315K scheduled WebSocket updates/s

Throughput counts replies verified before the four-second deadline. CPU and latency include all 1.26 million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.

| Server | Verified in 4 s, k/s | Server µs | Client µs | Send p99 µs | Dispatch delay p99 ms | Scheduled p99 ms | Scheduled range ms | Late at dispatch | Late at verification |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 225.50 | 7.27 | 8.72 | 236 | 1567.100 | 1567.300 | 749.400–1647.000 | 100.00% | 100.00% |
| Tokio | 212.55 | 8.21 | 8.85 | 240 | 1903.100 | 1903.200 | 1752.700–1914.100 | 100.00% | 100.00% |
| C++ epoll | 228.15 | 6.93 | 8.64 | 226 | 1468.700 | 1468.800 | 1026.300–1597.200 | 100.00% | 100.00% |
| libuv | 227.93 | 7.39 | 8.57 | 227 | 1445.600 | 1445.800 | 787.800–1747.800 | 100.00% | 100.00% |
| Netty | 147.75 | 12.61 | 9.93 | 370 | 4432.700 | 4432.900 | 4344.800–4503.300 | 100.00% | 100.00% |
| Kestrel | 98.17 | 19.80 | 12.12 | 688 | 8762.300 | 8762.600 | 8411.200–8767.700 | 100.00% | 100.00% |

## Scheduled WebSocket CPU by process

CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.

| Server | Server cores | Server user | Server system | Client cores | Client user | Client system | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 1.64 | 0.69 | 6.58 | 1.97 | 0.67 | 8.05 | 0/3 |
| Tokio | 1.75 | 1.29 | 6.87 | 1.88 | 0.69 | 8.16 | 0/3 |
| C++ epoll | 1.59 | 0.44 | 6.47 | 1.98 | 0.67 | 7.98 | 0/3 |
| libuv | 1.71 | 0.68 | 6.68 | 1.98 | 0.67 | 7.90 | 0/3 |
| Netty | 1.87 | 2.87 | 9.72 | 1.48 | 0.86 | 9.07 | 0/3 |
| Kestrel | 1.96 | 6.69 | 12.94 | 1.19 | 0.88 | 11.24 | 0/3 |

## Idle WebSockets

Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.

| Server | RSS at 1 | RSS at 1,024 | RSS at 4,096 | Range at 4,096 | Under 7 MiB | PSS at 4,096 | Private at 4,096 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 4.72 | 4.93 | 5.49 | 5.49–5.49 | 3/3 | 3.94 | 3.83 |
| Tokio | 2.68 | 4.30 | 9.18 | 9.17–9.19 | 0/3 | 7.53 | 7.40 |
| C++ epoll | 3.52 | 4.33 | 6.75 | 6.75–6.75 | 3/3 | 4.06 | 3.71 |
| libuv | 2.11 | 3.48 | 7.59 | 7.59–7.59 | 0/3 | 6.17 | 6.06 |
| Netty | 72.32 | 84.45 | 93.91 | 93.58–94.93 | 0/3 | 91.93 | 91.79 |
| Kestrel | 54.04 | 64.65 | 88.18 | 88.08–88.35 | 0/3 | 61.05 | 48.69 |

## Separate .NET 11 JIT allocation checks

Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.

| Protocol | Operations | Worker 0 B | Worker 1 B | Follow-up B | GC 0/1/2 | Control 0 B | Control 1 B |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| http | 1024 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| redis | 524288 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
| ws | 65536 | 0 | 0 | 0 | 0/0/0 | 4120 | 4120 |
