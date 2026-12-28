# When did Linux timestamp the reply?

Source `8e8c4ec6d3a644acb0d45b71056ae78ea5ef9537`. The [blind control](blind/summary.md) covered the shared 16-slot baseline. 5/8 pairs met every variation budget. 0/16 runs verified at least 99% of arrivals by cutoff.
**Calibration failed. These runs cannot establish a win.**

Medians of three runs at 315K/s. Each sender refills 16 positions. A window of 20 carries four positions into the next group. Shared pairs four workers and four senders on four logical CPUs. Split gives each process two logical CPUs. Rate counts verified replies by four seconds. CPU, late counts and latencies include the drain. RSS is active server memory after drain.

## Ordinary client

Loaded adds at least 1 µs of CPU work per update to the sender. Busy is the busiest sender’s CPU fraction. Progress divides the least active session count by the most active. Met requires over 300K verified/s, below 4.5 µs of server CPU per update and scheduled p99 below 500 µs.

| Mode | Server | Slots | K/s | Server µs | Kernel µs | Client µs | Busy % | RSS MiB | Progress | Dispatch p99 µs | Dispatch → verified p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 246.915 | 7.16 | 6.28 | 8.83 | 54.9 | 6.14 | 0.977 | 1045500 | 266 | 1045600 | 1045200–1175300 | 100.00 | 0 |
| shared | Rill | 20 | 254.793 | 6.97 | 6.10 | 8.60 | 55.1 | 6.17 | 0.971 | 927700 | 296 | 927900 | 913800–987800 | 100.00 | 0 |
| shared | Tokio | 16 | 243.271 | 7.67 | 6.10 | 8.67 | 52.8 | 9.69 | 0.981 | 1167700 | 261 | 1167900 | 1074700–1265200 | 100.00 | 0 |
| shared | Tokio | 20 | 243.790 | 7.58 | 5.99 | 8.64 | 52.9 | 9.68 | 0.981 | 1142400 | 308 | 1142600 | 1086700–1151300 | 100.00 | 0 |
| shared | C++ epoll | 16 | 255.174 | 6.75 | 6.17 | 8.60 | 55.8 | 7.25 | 0.943 | 908700 | 249 | 908900 | 906700–917100 | 100.00 | 0 |
| shared | C++ epoll | 20 | 258.327 | 6.77 | 6.17 | 8.65 | 55.9 | 7.25 | 0.981 | 872700 | 293 | 872900 | 785800–882600 | 100.00 | 0 |
| shared-loaded | Rill | 16 | 234.746 | 7.13 | 6.17 | 9.81 | 57.8 | 6.21 | 0.987 | 1356300 | 256 | 1356400 | 1197000–1458300 | 100.00 | 0 |
| shared-loaded | Rill | 20 | 232.982 | 7.15 | 6.23 | 9.89 | 57.9 | 6.17 | 0.968 | 1381400 | 322 | 1381700 | 1157700–1498600 | 100.00 | 0 |
| shared-loaded | Tokio | 16 | 228.397 | 7.66 | 6.19 | 9.74 | 55.7 | 9.71 | 0.974 | 1498300 | 263 | 1498500 | 1414400–1627100 | 100.00 | 0 |
| shared-loaded | Tokio | 20 | 228.862 | 7.64 | 6.02 | 9.76 | 55.9 | 9.69 | 0.984 | 1494900 | 326 | 1495100 | 1361300–1592400 | 100.00 | 0 |
| shared-loaded | C++ epoll | 16 | 240.880 | 6.80 | 6.21 | 9.75 | 58.7 | 7.27 | 0.981 | 1237500 | 248 | 1237700 | 1096200–1241500 | 100.00 | 0 |
| shared-loaded | C++ epoll | 20 | 242.299 | 6.78 | 6.21 | 9.71 | 58.7 | 7.23 | 0.981 | 1199100 | 309 | 1199300 | 1189600–1279900 | 100.00 | 0 |
| split | Rill | 16 | 222.582 | 7.65 | 6.49 | 8.91 | 99.3 | 6.01 | 0.994 | 1637000 | 137 | 1637100 | 1517000–1747400 | 100.00 | 0 |
| split | Rill | 20 | 222.207 | 7.63 | 6.54 | 8.95 | 99.1 | 6.05 | 0.994 | 1648200 | 185 | 1648300 | 1483100–1656800 | 100.00 | 0 |
| split | Tokio | 16 | 217.000 | 8.21 | 6.28 | 8.86 | 96.9 | 9.59 | 0.994 | 1748100 | 133 | 1748200 | 1594600–1786700 | 100.00 | 0 |
| split | Tokio | 20 | 229.364 | 7.98 | 6.11 | 8.66 | 99.1 | 9.60 | 0.990 | 1473000 | 177 | 1473100 | 1384500–1750500 | 100.00 | 0 |
| split | C++ epoll | 16 | 218.095 | 7.60 | 6.87 | 9.11 | 99.4 | 7.20 | 0.994 | 1757200 | 140 | 1757200 | 1586000–1791000 | 100.00 | 0 |
| split | C++ epoll | 20 | 219.721 | 7.53 | 6.83 | 9.05 | 99.3 | 7.19 | 0.994 | 1711500 | 187 | 1711600 | 1576200–1789900 | 100.00 | 0 |
| split-loaded | Rill | 16 | 195.030 | 7.76 | 6.64 | 10.08 | 99.2 | 6.04 | 0.994 | 2370200 | 139 | 2370300 | 2319000–2395900 | 100.00 | 0 |
| split-loaded | Rill | 20 | 197.879 | 7.74 | 6.58 | 10.06 | 99.3 | 6.03 | 0.987 | 2368000 | 205 | 2368100 | 2342900–2443300 | 100.00 | 0 |
| split-loaded | Tokio | 16 | 194.666 | 8.22 | 6.30 | 9.91 | 97.2 | 9.61 | 0.990 | 2415700 | 134 | 2415700 | 2385100–2512200 | 100.00 | 0 |
| split-loaded | Tokio | 20 | 204.356 | 8.13 | 6.21 | 9.70 | 99.4 | 9.62 | 0.994 | 2125100 | 195 | 2125200 | 2105400–2223900 | 100.00 | 0 |
| split-loaded | C++ epoll | 16 | 196.372 | 7.55 | 6.87 | 10.13 | 99.4 | 7.22 | 0.987 | 2411100 | 140 | 2411200 | 2366300–2531600 | 100.00 | 0 |
| split-loaded | C++ epoll | 20 | 193.883 | 7.63 | 6.90 | 10.27 | 99.5 | 7.19 | 0.987 | 2479700 | 209 | 2479800 | 2421200–2567800 | 100.00 | 0 |

## CPU needed at the offered rate

At the measured costs, multiply µs/update by 0.315 to get logical CPUs needed for 315K/s. Shared has four logical CPUs in total. Split has two per process. Over counts trials that exceed the applicable budget. The second figure in each cell includes added sender work. Fitting the arithmetic budget alone cannot establish headroom.

| Placement | Server | Slots | Server CPUs | Client CPUs | Total CPUs | Over /3 | ≥99% verified by cutoff /3 |
|---|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 2.25 / 2.25 | 2.78 / 3.09 | 5.03 / 5.34 | 3 / 3 | 0 / 0 |
| shared | Rill | 20 | 2.19 / 2.25 | 2.71 / 3.11 | 4.90 / 5.37 | 3 / 3 | 0 / 0 |
| shared | Tokio | 16 | 2.42 / 2.41 | 2.73 / 3.07 | 5.15 / 5.48 | 3 / 3 | 0 / 0 |
| shared | Tokio | 20 | 2.39 / 2.41 | 2.72 / 3.07 | 5.11 / 5.48 | 3 / 3 | 0 / 0 |
| shared | C++ epoll | 16 | 2.13 / 2.14 | 2.71 / 3.07 | 4.84 / 5.21 | 3 / 3 | 0 / 0 |
| shared | C++ epoll | 20 | 2.13 / 2.13 | 2.72 / 3.06 | 4.86 / 5.19 | 3 / 3 | 0 / 0 |
| split | Rill | 16 | 2.41 / 2.44 | 2.81 / 3.17 | 5.22 / 5.62 | 3 / 3 | 0 / 0 |
| split | Rill | 20 | 2.40 / 2.44 | 2.82 / 3.17 | 5.22 / 5.61 | 3 / 3 | 0 / 0 |
| split | Tokio | 16 | 2.58 / 2.59 | 2.79 / 3.12 | 5.37 / 5.71 | 3 / 3 | 0 / 0 |
| split | Tokio | 20 | 2.51 / 2.56 | 2.73 / 3.05 | 5.24 / 5.61 | 3 / 3 | 0 / 0 |
| split | C++ epoll | 16 | 2.39 / 2.38 | 2.87 / 3.19 | 5.26 / 5.57 | 3 / 3 | 0 / 0 |
| split | C++ epoll | 20 | 2.37 / 2.40 | 2.85 / 3.24 | 5.22 / 5.64 | 3 / 3 | 0 / 0 |

## Instrumented client and parser

RX is a Linux software receive timestamp, which can precede socket readability. Earlier means the entire clock bracket precedes or equals read entry. The two intervals touching RX use the upper endpoint for duration before histogram bucketing. P99s are independent and cannot be added. CPU changes are median differences from the corresponding ordinary trials in the same rounds.

| Placement | Server | Slots | K/s | Server Δ µs | Client Δ µs | Earlier % | Dispatch → parser p99 µs | Parser → RX p99 µs | RX → verified p99 µs | Scheduled p99 µs | Mean bracket ns |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 239.569 | 0.06 | 0.51 | 93.74 | 146 | 4 | 113 | 1219800 | 49.7 |
| shared | Rill | 20 | 243.450 | 0.10 | 0.62 | 93.76 | 152 | 4 | 177 | 1162500 | 49.3 |
| shared | Tokio | 16 | 232.741 | 0.08 | 0.57 | 93.75 | 151 | 4 | 119 | 1390200 | 49.3 |
| shared | Tokio | 20 | 233.462 | 0.19 | 0.65 | 93.75 | 159 | 4 | 177 | 1367500 | 49.0 |
| shared | C++ epoll | 16 | 241.424 | 0.22 | 0.81 | 93.75 | 149 | 4 | 112 | 1189200 | 49.9 |
| shared | C++ epoll | 20 | 241.563 | 0.21 | 0.86 | 93.76 | 155 | 4 | 182 | 1215100 | 49.6 |
| split | Rill | 16 | 209.208 | 0.04 | 0.44 | 99.83 | 21 | 4 | 120 | 1978800 | 43.2 |
| split | Rill | 20 | 208.744 | 0.13 | 0.54 | 99.85 | 26 | 4 | 181 | 1959800 | 43.6 |
| split | Tokio | 16 | 215.074 | 0.01 | 0.36 | 99.77 | 27 | 4 | 112 | 1822600 | 48.1 |
| split | Tokio | 20 | 216.480 | 0.18 | 0.52 | 99.92 | 27 | 4 | 167 | 1801300 | 48.3 |
| split | C++ epoll | 16 | 209.742 | 0.00 | 0.41 | 99.86 | 20 | 4 | 123 | 2053200 | 42.9 |
| split | C++ epoll | 20 | 210.838 | 0.01 | 0.40 | 99.94 | 20 | 4 | 182 | 1965500 | 42.9 |

First point at or beyond 500 µs. Counts sum across three trials, 3,780,000 arrivals per row. An ambiguous clock bracket crosses the deadline after an on-time parser observation.

| Placement | Server | Slots | Dispatch | Parser | RX | Verified | RX boundary unclear | All late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 3779743 | 133 | 0 | 25 | 0 | 3779901 |
| shared | Rill | 20 | 3779836 | 56 | 0 | 56 | 0 | 3779948 |
| shared | Tokio | 16 | 3779834 | 112 | 1 | 36 | 0 | 3779983 |
| shared | Tokio | 20 | 3779799 | 161 | 0 | 24 | 0 | 3779984 |
| shared | C++ epoll | 16 | 3779815 | 120 | 1 | 16 | 0 | 3779952 |
| shared | C++ epoll | 20 | 3779676 | 212 | 0 | 32 | 0 | 3779920 |
| split | Rill | 16 | 3779791 | 37 | 2 | 33 | 0 | 3779863 |
| split | Rill | 20 | 3779904 | 26 | 1 | 37 | 0 | 3779968 |
| split | Tokio | 16 | 3779714 | 6 | 0 | 67 | 0 | 3779787 |
| split | Tokio | 20 | 3779868 | 25 | 2 | 25 | 0 | 3779920 |
| split | C++ epoll | 16 | 3779866 | 8 | 1 | 23 | 0 | 3779898 |
| split | C++ epoll | 20 | 3779867 | 17 | 2 | 44 | 0 | 3779930 |
