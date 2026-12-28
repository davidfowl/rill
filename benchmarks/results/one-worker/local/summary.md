# One server CPU and three client CPUs

[Measured revision](https://github.com/davidfowl/rill/commit/e3a3c4b00c37da776a3d8199411aee953f7aa59a) · [Placement and binaries](manifest.txt) · [Trial order and process CPU](pressure.csv) · [Sender counters](lanes.csv) · [Task counters](tasks.csv)

Each row gives medians over three independent processes. The server and client have disjoint logical CPU sets. Check the topology before interpreting shared physical resources. Each trial verified progress on 4,092 active WebSockets and expiry on four silent sockets.

## Saturation with 48 total credits

Two senders have 24 slots each. Three have 16 each. Each verified response frees one slot. CPU is in microseconds per update. Progress divides the smallest session count by the largest.

| Transport | Client | k/s | Server CPU | Client CPU | Server cores | Client cores | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 senders | 149.43 | 6.57 | 7.19 | 0.97 | 1.07 | 1066 | 96.6% |
| Rill | 3 senders | 121.89 | 8.08 | 8.25 | 0.98 | 1.01 | 902 | 97.6% |
| Tokio | 2 senders | 132.62 | 7.50 | 7.42 | 0.98 | 0.98 | 716 | 97.7% |
| Tokio | 3 senders | 137.60 | 7.16 | 6.92 | 0.99 | 0.96 | 667 | 97.8% |
| C++ epoll | 2 senders | 149.46 | 6.59 | 7.18 | 0.98 | 1.06 | 668 | 96.0% |
| C++ epoll | 3 senders | 147.69 | 6.74 | 7.01 | 0.99 | 1.02 | 631 | 97.3% |

## CPU under saturation

CPU is microseconds per update. Calculate the kernel portion per trial before taking medians. Switches count voluntary context switches per thousand replies. CPU and switch counts can move together without one causing the other.

| Transport | Client | Server user | Server kernel | Client user | Client kernel | Server switches/1K | Client switches/1K |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 senders | 0.71 | 5.84 | 0.91 | 6.29 | 5.2 | 300.0 |
| Rill | 3 senders | 0.78 | 7.30 | 1.17 | 7.08 | 0.4 | 524.4 |
| Tokio | 2 senders | 1.32 | 6.14 | 1.05 | 6.37 | 2.8 | 317.3 |
| Tokio | 3 senders | 1.13 | 6.03 | 0.90 | 6.02 | 0.2 | 423.3 |
| C++ epoll | 2 senders | 0.62 | 5.97 | 0.90 | 6.28 | 5.9 | 313.7 |
| C++ epoll | 3 senders | 0.45 | 6.22 | 0.81 | 6.27 | 0.2 | 465.2 |

## Arrival schedule with three senders

Offered traffic is fixed for four seconds. Count verified replies by cutoff. Charge the complete drain to latency and CPU. Each request keeps its deadline when the group waits for its last arrival. Extra work costs at least 1 µs of client thread CPU per update. The last column counts trials meeting just the 500 µs scheduled p99 target at this rate. These are diagnostic rates below 300K/s.

| Transport | Offer/s | Verified k/s | Server µs | Client µs | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late at dispatch | Late at verification | p99 passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 60K | 59.997 | 5.08 | 9.62 | 3970 | 662 | 4415 | 3.81% | 6.64% | 0/3 |
| Rill | 90K | 89.996 | 4.72 | 8.51 | 10049 | 360 | 10231 | 3.82% | 5.02% | 0/3 |
| Rill | 90K + work | 89.996 | 4.97 | 10.26 | 12504 | 422 | 12902 | 5.67% | 7.99% | 0/3 |
| Rill | 120K | 116.910 | 8.35 | 8.06 | 109300 | 494 | 109500 | 96.39% | 97.55% | 0/3 |
| Rill | 120K + work | 114.615 | 8.29 | 9.10 | 225000 | 628 | 225300 | 93.41% | 93.99% | 0/3 |
| Rill | 150K | 121.889 | 7.97 | 7.82 | 817000 | 561 | 817300 | 99.99% | 100.00% | 0/3 |
| Tokio | 60K | 59.997 | 5.96 | 8.86 | 5216 | 1221 | 5725 | 7.37% | 10.94% | 0/3 |
| Tokio | 90K | 89.996 | 5.75 | 8.45 | 14934 | 576 | 15330 | 11.53% | 13.97% | 0/3 |
| Tokio | 90K + work | 89.996 | 4.86 | 8.90 | 6422 | 361 | 6850 | 3.81% | 5.14% | 0/3 |
| Tokio | 120K | 104.486 | 9.29 | 8.92 | 572000 | 987 | 572300 | 100.00% | 100.00% | 0/3 |
| Tokio | 120K + work | 119.103 | 7.54 | 8.29 | 44832 | 576 | 45109 | 76.19% | 77.54% | 0/3 |
| Tokio | 150K | 119.893 | 8.50 | 7.81 | 1148300 | 737 | 1148600 | 100.00% | 100.00% | 0/3 |
| C++ epoll | 60K | 59.996 | 5.00 | 9.87 | 3338 | 484 | 3969 | 3.08% | 5.42% | 0/3 |
| C++ epoll | 90K | 89.995 | 4.83 | 9.17 | 14665 | 447 | 15084 | 7.21% | 9.03% | 0/3 |
| C++ epoll | 90K + work | 89.996 | 4.64 | 10.20 | 7550 | 390 | 8017 | 3.68% | 5.43% | 0/3 |
| C++ epoll | 120K | 119.554 | 7.67 | 8.19 | 65511 | 542 | 65773 | 70.80% | 75.78% | 0/3 |
| C++ epoll | 120K + work | 119.966 | 7.50 | 9.27 | 28471 | 478 | 28754 | 63.41% | 70.79% | 0/3 |
| C++ epoll | 150K | 124.257 | 8.02 | 7.88 | 808700 | 434 | 808900 | 99.99% | 100.00% | 0/3 |

## Where capacity is spent

Server kernel CPU is process CPU less user CPU. Capacity is measured over elapsed time including drain. Busiest sender is the largest per-thread CPU fraction. Delay is the busiest server thread’s runnable wait from Linux schedstat, divided by elapsed time. A disabled statistic can report zero. Steal is guest-wide. The last column counts voluntary server switches per 1,000 verified updates.

| Transport | Offer/s | Server cores | Server kernel µs | Client cores | Busiest sender | Extra µs | Server delay | Guest steal | Switches/1K |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 60K | 0.30 | 4.17 | 0.58 | 18.9% | 0.000 | 0.55% | 2.24% | 128.3 |
| Rill | 90K | 0.42 | 3.94 | 0.77 | 25.5% | 0.000 | 0.90% | 2.10% | 122.2 |
| Rill | 90K + work | 0.45 | 4.08 | 0.92 | 30.2% | 1.110 | 0.86% | 2.74% | 123.9 |
| Rill | 120K | 0.98 | 7.60 | 0.94 | 31.4% | 0.000 | 1.51% | 1.37% | 3.4 |
| Rill | 120K + work | 0.96 | 7.48 | 1.05 | 35.4% | 1.074 | 1.59% | 2.00% | 14.0 |
| Rill | 150K | 0.99 | 7.23 | 0.97 | 32.0% | 0.000 | 0.74% | 1.62% | 1.0 |
| Tokio | 60K | 0.36 | 4.58 | 0.53 | 17.8% | 0.000 | 0.48% | 3.03% | 66.6 |
| Tokio | 90K | 0.52 | 4.39 | 0.76 | 25.2% | 0.000 | 1.06% | 2.61% | 62.2 |
| Tokio | 90K + work | 0.44 | 3.72 | 0.80 | 26.8% | 1.091 | 0.75% | 1.52% | 65.4 |
| Tokio | 120K | 0.98 | 7.67 | 0.94 | 31.4% | 0.000 | 1.95% | 3.66% | 1.5 |
| Tokio | 120K + work | 0.90 | 6.19 | 0.98 | 33.4% | 1.081 | 1.99% | 2.03% | 18.6 |
| Tokio | 150K | 0.99 | 7.20 | 0.91 | 30.9% | 0.000 | 1.22% | 2.26% | 0.6 |
| C++ epoll | 60K | 0.30 | 4.38 | 0.59 | 19.6% | 0.000 | 0.55% | 2.27% | 150.1 |
| C++ epoll | 90K | 0.43 | 4.22 | 0.83 | 27.3% | 0.000 | 1.22% | 2.14% | 143.6 |
| C++ epoll | 90K + work | 0.42 | 4.14 | 0.92 | 30.5% | 1.103 | 0.95% | 2.06% | 156.1 |
| C++ epoll | 120K | 0.92 | 7.10 | 0.98 | 32.4% | 0.000 | 1.29% | 1.71% | 33.4 |
| C++ epoll | 120K + work | 0.90 | 7.08 | 1.11 | 37.4% | 1.093 | 0.81% | 1.93% | 41.5 |
| C++ epoll | 150K | 0.99 | 7.47 | 0.98 | 32.6% | 0.000 | 0.63% | 0.80% | 0.4 |
