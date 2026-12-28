# One server CPU and three client CPUs

[Measured revision](https://github.com/davidfowl/rill/commit/e3a3c4b00c37da776a3d8199411aee953f7aa59a) · [Placement and binaries](manifest.txt) · [Trial order and process CPU](pressure.csv) · [Sender counters](lanes.csv) · [Task counters](tasks.csv)

Each row gives medians over three independent processes. The server and client have disjoint logical CPU sets. Check the topology before interpreting shared physical resources. Each trial verified progress on 4,092 active WebSockets and expiry on four silent sockets.

## Saturation with 48 total credits

Two senders have 24 slots each. Three have 16 each. Each verified response frees one slot. CPU is in microseconds per update. Progress divides the smallest session count by the largest.

| Transport | Client | k/s | Server CPU | Client CPU | Server cores | Client cores | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 senders | 236.51 | 4.22 | 5.38 | 1.00 | 1.27 | 230 | 97.9% |
| Rill | 3 senders | 227.71 | 4.39 | 6.81 | 1.00 | 1.55 | 242 | 98.2% |
| Tokio | 2 senders | 228.90 | 4.37 | 5.43 | 1.00 | 1.24 | 243 | 97.3% |
| Tokio | 3 senders | 222.49 | 4.49 | 6.61 | 1.00 | 1.47 | 253 | 97.7% |
| C++ epoll | 2 senders | 248.71 | 4.01 | 5.18 | 1.00 | 1.29 | 220 | 98.4% |
| C++ epoll | 3 senders | 234.12 | 4.27 | 6.84 | 1.00 | 1.60 | 235 | 97.9% |

## CPU under saturation

CPU is microseconds per update. Calculate the kernel portion per trial before taking medians. Switches count voluntary context switches per thousand replies. CPU and switch counts can move together without one causing the other.

| Transport | Client | Server user | Server kernel | Client user | Client kernel | Server switches/1K | Client switches/1K |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 senders | 0.40 | 3.82 | 0.60 | 4.79 | 0.0 | 398.5 |
| Rill | 3 senders | 0.41 | 4.00 | 0.70 | 6.11 | 0.0 | 452.0 |
| Tokio | 2 senders | 0.60 | 3.76 | 0.61 | 4.82 | 0.0 | 373.4 |
| Tokio | 3 senders | 0.60 | 3.90 | 0.68 | 5.89 | 0.0 | 432.7 |
| C++ epoll | 2 senders | 0.26 | 3.77 | 0.57 | 4.62 | 0.0 | 418.1 |
| C++ epoll | 3 senders | 0.28 | 4.01 | 0.68 | 6.11 | 0.0 | 449.9 |

## Arrival schedule with three senders

Offered traffic is fixed for four seconds. Count verified replies by cutoff. Charge the complete drain to latency and CPU. Each request keeps its deadline when the group waits for its last arrival. Extra work costs at least 1 µs of client thread CPU per update. The last column counts trials meeting just the 500 µs scheduled p99 target at this rate. These are diagnostic rates below 300K/s.

| Transport | Offer/s | Verified k/s | Server µs | Client µs | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late at dispatch | Late at verification | p99 passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 60K | 59.997 | 4.92 | 7.70 | 265 | 91 | 355 | 0.11% | 0.16% | 3/3 |
| Rill | 90K | 89.996 | 4.81 | 7.49 | 182 | 90 | 271 | 0.26% | 0.32% | 3/3 |
| Rill | 90K + work | 89.996 | 4.31 | 7.45 | 198 | 80 | 275 | 0.16% | 0.19% | 3/3 |
| Rill | 120K | 119.995 | 4.21 | 5.26 | 142 | 73 | 210 | 0.09% | 0.15% | 3/3 |
| Rill | 120K + work | 119.995 | 4.38 | 6.67 | 162 | 82 | 241 | 0.14% | 0.26% | 3/3 |
| Rill | 150K | 149.994 | 4.37 | 5.65 | 126 | 89 | 210 | 0.56% | 0.64% | 2/3 |
| Tokio | 60K | 59.997 | 5.50 | 7.36 | 265 | 89 | 351 | 0.09% | 0.10% | 3/3 |
| Tokio | 90K | 89.996 | 5.53 | 7.40 | 182 | 92 | 271 | 0.13% | 0.16% | 3/3 |
| Tokio | 90K + work | 89.996 | 5.19 | 7.96 | 198 | 84 | 280 | 0.22% | 0.26% | 3/3 |
| Tokio | 120K | 119.995 | 4.69 | 5.56 | 144 | 80 | 219 | 0.11% | 0.24% | 3/3 |
| Tokio | 120K + work | 119.995 | 4.81 | 6.85 | 162 | 83 | 239 | 0.10% | 0.32% | 3/3 |
| Tokio | 150K | 149.994 | 4.93 | 5.91 | 123 | 90 | 202 | 0.27% | 0.31% | 3/3 |
| C++ epoll | 60K | 59.997 | 4.83 | 7.80 | 265 | 92 | 356 | 0.23% | 0.32% | 3/3 |
| C++ epoll | 90K | 89.996 | 4.64 | 7.42 | 182 | 89 | 269 | 0.20% | 0.25% | 3/3 |
| C++ epoll | 90K + work | 89.996 | 4.64 | 8.43 | 199 | 90 | 288 | 0.20% | 0.27% | 3/3 |
| C++ epoll | 120K | 119.995 | 4.02 | 5.12 | 141 | 70 | 208 | 0.07% | 0.15% | 3/3 |
| C++ epoll | 120K + work | 119.995 | 4.19 | 6.51 | 162 | 81 | 238 | 0.28% | 0.40% | 3/3 |
| C++ epoll | 150K | 149.994 | 4.25 | 5.55 | 122 | 82 | 201 | 0.07% | 0.08% | 3/3 |

## Where capacity is spent

Server kernel CPU is process CPU less user CPU. Capacity is measured over elapsed time including drain. Busiest sender is the largest per-thread CPU fraction. Delay is the busiest server thread’s runnable wait from Linux schedstat, divided by elapsed time. A disabled statistic can report zero. Steal is guest-wide. The last column counts voluntary server switches per 1,000 verified updates.

| Transport | Offer/s | Server cores | Server kernel µs | Client cores | Busiest sender | Extra µs | Server delay | Guest steal | Switches/1K |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 60K | 0.29 | 4.25 | 0.46 | 15.3% | 0.000 | 0.06% | 0.00% | 186.2 |
| Rill | 90K | 0.43 | 4.28 | 0.67 | 22.4% | 0.000 | 0.17% | 0.00% | 177.9 |
| Rill | 90K + work | 0.39 | 3.72 | 0.67 | 22.6% | 1.015 | 0.15% | 0.00% | 96.9 |
| Rill | 120K | 0.50 | 3.71 | 0.63 | 21.5% | 0.000 | 0.19% | 0.00% | 104.2 |
| Rill | 120K + work | 0.52 | 3.83 | 0.80 | 26.6% | 1.015 | 0.25% | 0.00% | 162.9 |
| Rill | 150K | 0.65 | 3.87 | 0.85 | 28.1% | 0.000 | 0.08% | 0.00% | 159.9 |
| Tokio | 60K | 0.33 | 4.21 | 0.44 | 14.5% | 0.000 | 0.06% | 0.00% | 78.2 |
| Tokio | 90K | 0.50 | 4.11 | 0.67 | 21.9% | 0.000 | 0.09% | 0.00% | 77.2 |
| Tokio | 90K + work | 0.47 | 4.06 | 0.72 | 23.6% | 1.015 | 0.14% | 0.00% | 71.0 |
| Tokio | 120K | 0.56 | 3.65 | 0.67 | 22.8% | 0.000 | 0.18% | 0.00% | 81.9 |
| Tokio | 120K + work | 0.58 | 3.77 | 0.82 | 27.7% | 1.017 | 0.20% | 0.00% | 87.6 |
| Tokio | 150K | 0.74 | 3.83 | 0.89 | 29.7% | 0.000 | 0.14% | 0.00% | 98.6 |
| C++ epoll | 60K | 0.29 | 4.38 | 0.47 | 15.5% | 0.000 | 0.20% | 0.00% | 204.6 |
| C++ epoll | 90K | 0.42 | 4.25 | 0.67 | 22.2% | 0.000 | 0.15% | 0.00% | 191.1 |
| C++ epoll | 90K + work | 0.42 | 4.22 | 0.76 | 25.4% | 1.015 | 0.13% | 0.00% | 178.2 |
| C++ epoll | 120K | 0.48 | 3.63 | 0.61 | 20.8% | 0.000 | 0.18% | 0.00% | 124.8 |
| C++ epoll | 120K + work | 0.50 | 3.85 | 0.78 | 25.7% | 1.014 | 0.21% | 0.00% | 176.9 |
| C++ epoll | 150K | 0.64 | 3.92 | 0.83 | 28.4% | 0.000 | 0.11% | 0.00% | 205.9 |
