# One server CPU and three client CPUs

[Measured revision](https://github.com/davidfowl/rill/commit/e3a3c4b00c37da776a3d8199411aee953f7aa59a) · [Placement and binaries](manifest.txt) · [Trial order and process CPU](pressure.csv) · [Sender counters](lanes.csv) · [Task counters](tasks.csv)

Each row gives medians over three independent processes. The server and client have disjoint logical CPU sets. Check the topology before interpreting shared physical resources. Each trial verified progress on 4,092 active WebSockets and expiry on four silent sockets.

## Saturation with 48 total credits

Two senders have 24 slots each. Three have 16 each. Each verified response frees one slot. CPU is in microseconds per update. Progress divides the smallest session count by the largest.

| Transport | Client | k/s | Server CPU | Client CPU | Server cores | Client cores | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 senders | 143.03 | 6.99 | 10.02 | 1.00 | 1.50 | 481 | 98.7% |
| Rill | 3 senders | 127.04 | 7.87 | 11.03 | 1.00 | 1.40 | 499 | 98.4% |
| Tokio | 2 senders | 142.78 | 7.00 | 10.18 | 1.00 | 1.45 | 414 | 99.3% |
| Tokio | 3 senders | 131.88 | 7.60 | 10.79 | 1.00 | 1.42 | 466 | 98.5% |
| C++ epoll | 2 senders | 158.56 | 6.31 | 9.99 | 1.00 | 1.57 | 418 | 98.7% |
| C++ epoll | 3 senders | 129.32 | 7.73 | 11.08 | 1.00 | 1.41 | 503 | 98.4% |

## CPU under saturation

CPU is microseconds per update. Calculate the kernel portion per trial before taking medians. Switches count voluntary context switches per thousand replies. CPU and switch counts can move together without one causing the other.

| Transport | Client | Server user | Server kernel | Client user | Client kernel | Server switches/1K | Client switches/1K |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 senders | 0.52 | 6.40 | 0.86 | 9.20 | 0.1 | 204.0 |
| Rill | 3 senders | 0.58 | 7.30 | 0.91 | 10.11 | 0.0 | 414.6 |
| Tokio | 2 senders | 0.98 | 6.05 | 0.82 | 9.36 | 0.0 | 225.5 |
| Tokio | 3 senders | 0.95 | 6.65 | 0.86 | 9.94 | 0.0 | 335.6 |
| C++ epoll | 2 senders | 0.37 | 5.90 | 0.79 | 9.20 | 0.2 | 164.5 |
| C++ epoll | 3 senders | 0.44 | 7.29 | 0.93 | 10.15 | 0.0 | 411.8 |

## Arrival schedule with three senders

Offered traffic is fixed for four seconds. Count verified replies by cutoff. Charge the complete drain to latency and CPU. Each request keeps its deadline when the group waits for its last arrival. Extra work costs at least 1 µs of client thread CPU per update. The last column counts trials meeting just the 500 µs scheduled p99 target at this rate. These are diagnostic rates below 300K/s.

| Transport | Offer/s | Verified k/s | Server µs | Client µs | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late at dispatch | Late at verification | p99 passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 60K | 59.997 | 7.17 | 12.76 | 259 | 143 | 401 | 0.13% | 0.20% | 3/3 |
| Rill | 90K | 89.995 | 7.39 | 13.52 | 195 | 153 | 344 | 0.43% | 0.57% | 3/3 |
| Rill | 90K + work | 89.993 | 7.69 | 14.98 | 205 | 149 | 348 | 0.24% | 0.40% | 3/3 |
| Rill | 120K | 111.713 | 8.92 | 10.48 | 284300 | 422 | 284600 | 99.97% | 99.99% | 0/3 |
| Rill | 120K + work | 104.727 | 9.58 | 10.49 | 594000 | 468 | 594300 | 100.00% | 100.00% | 0/3 |
| Rill | 150K | 113.539 | 8.77 | 10.71 | 1258800 | 481 | 1259000 | 99.99% | 100.00% | 0/3 |
| Tokio | 60K | 59.997 | 7.88 | 13.87 | 261 | 150 | 411 | 0.16% | 0.20% | 3/3 |
| Tokio | 90K | 89.995 | 7.50 | 13.05 | 184 | 144 | 325 | 0.15% | 0.23% | 3/3 |
| Tokio | 90K + work | 89.994 | 7.42 | 13.25 | 203 | 141 | 341 | 0.16% | 0.24% | 3/3 |
| Tokio | 120K | 115.174 | 8.67 | 10.33 | 163300 | 397 | 163500 | 99.99% | 100.00% | 0/3 |
| Tokio | 120K + work | 113.010 | 8.83 | 11.53 | 240600 | 391 | 240900 | 99.99% | 100.00% | 0/3 |
| Tokio | 150K | 116.649 | 8.57 | 10.18 | 1135200 | 398 | 1135400 | 99.98% | 100.00% | 0/3 |
| C++ epoll | 60K | 59.997 | 6.88 | 10.34 | 259 | 137 | 390 | 0.20% | 0.35% | 3/3 |
| C++ epoll | 90K | 89.996 | 7.06 | 12.64 | 185 | 147 | 329 | 0.17% | 0.33% | 3/3 |
| C++ epoll | 90K + work | 89.995 | 6.89 | 13.36 | 206 | 148 | 355 | 0.42% | 0.61% | 3/3 |
| C++ epoll | 120K | 118.542 | 8.35 | 9.93 | 72324 | 391 | 72614 | 87.95% | 89.05% | 0/3 |
| C++ epoll | 120K + work | 117.156 | 7.88 | 11.31 | 104300 | 380 | 104600 | 70.16% | 70.63% | 0/3 |
| C++ epoll | 150K | 115.302 | 8.68 | 10.55 | 1199400 | 393 | 1199700 | 99.99% | 100.00% | 0/3 |

## Where capacity is spent

Server kernel CPU is process CPU less user CPU. Capacity is measured over elapsed time including drain. Busiest sender is the largest per-thread CPU fraction. Delay is the busiest server thread’s runnable wait from Linux schedstat, divided by elapsed time. A disabled statistic can report zero. Steal is guest-wide. The last column counts voluntary server switches per 1,000 verified updates.

| Transport | Offer/s | Server cores | Server kernel µs | Client cores | Busiest sender | Extra µs | Server delay | Guest steal | Switches/1K |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 60K | 0.43 | 6.46 | 0.77 | 25.5% | 0.000 | 0.08% | 0.00% | 95.6 |
| Rill | 90K | 0.66 | 6.64 | 1.22 | 41.1% | 0.000 | 0.24% | 0.00% | 114.3 |
| Rill | 90K + work | 0.69 | 6.92 | 1.35 | 45.3% | 1.022 | 0.31% | 0.00% | 125.9 |
| Rill | 120K | 1.00 | 8.17 | 1.19 | 39.9% | 0.000 | 0.01% | 0.00% | 0.0 |
| Rill | 120K + work | 1.00 | 8.73 | 1.15 | 38.6% | 1.022 | 0.02% | 0.00% | 0.0 |
| Rill | 150K | 1.00 | 8.05 | 1.22 | 41.0% | 0.000 | 0.01% | 0.00% | 0.0 |
| Tokio | 60K | 0.47 | 6.33 | 0.83 | 28.1% | 0.000 | 0.08% | 0.00% | 84.3 |
| Tokio | 90K | 0.67 | 6.25 | 1.17 | 39.6% | 0.000 | 0.13% | 0.00% | 77.3 |
| Tokio | 90K + work | 0.67 | 6.06 | 1.19 | 40.2% | 1.023 | 0.14% | 0.00% | 67.2 |
| Tokio | 120K | 1.00 | 7.52 | 1.19 | 39.9% | 0.000 | 0.01% | 0.00% | 0.0 |
| Tokio | 120K + work | 1.00 | 7.73 | 1.30 | 43.6% | 1.022 | 0.02% | 0.00% | 0.0 |
| Tokio | 150K | 1.00 | 7.45 | 1.20 | 40.1% | 0.000 | 0.00% | 0.00% | 0.0 |
| C++ epoll | 60K | 0.41 | 6.42 | 0.62 | 20.9% | 0.000 | 0.17% | 0.00% | 70.2 |
| C++ epoll | 90K | 0.63 | 6.58 | 1.14 | 38.0% | 0.000 | 0.19% | 0.00% | 113.5 |
| C++ epoll | 90K + work | 0.62 | 6.39 | 1.20 | 40.5% | 1.024 | 0.32% | 0.00% | 99.4 |
| C++ epoll | 120K | 0.98 | 7.92 | 1.15 | 38.9% | 0.000 | 0.03% | 0.00% | 11.0 |
| C++ epoll | 120K + work | 0.94 | 7.42 | 1.31 | 44.4% | 1.021 | 0.05% | 0.00% | 55.6 |
| C++ epoll | 150K | 1.00 | 8.27 | 1.21 | 41.2% | 0.000 | 0.01% | 0.00% | 0.0 |
