# When did Linux timestamp the reply?

Source `8e8c4ec6d3a644acb0d45b71056ae78ea5ef9537`. The [blind control](blind/summary.md) covered the shared 16-slot baseline. 0/8 pairs met every variation budget. 15/16 runs verified at least 99% of arrivals by cutoff.
**Calibration failed. These runs cannot establish a win.**

Medians of three runs at 315K/s. Each sender refills 16 positions. A window of 20 carries four positions into the next group. Shared pairs four workers and four senders on four logical CPUs. Split gives each process two logical CPUs. Rate counts verified replies by four seconds. CPU, late counts and latencies include the drain. RSS is active server memory after drain.

## Ordinary client

Loaded adds at least 1 µs of CPU work per update to the sender. Busy is the busiest sender’s CPU fraction. Progress divides the least active session count by the most active. Met requires over 300K verified/s, below 4.5 µs of server CPU per update and scheduled p99 below 500 µs.

| Mode | Server | Slots | K/s | Server µs | Kernel µs | Client µs | Busy % | RSS MiB | Progress | Dispatch p99 µs | Dispatch → verified p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 314.984 | 3.83 | 3.25 | 6.57 | 51.7 | 4.75 | 0.938 | 776 | 213 | 948 | 734–119600 | 2.57 | 0 |
| shared | Rill | 20 | 314.981 | 3.72 | 3.09 | 6.25 | 49.2 | 4.73 | 0.956 | 491 | 297 | 688 | 485–24754 | 1.62 | 1 |
| shared | Tokio | 16 | 314.984 | 4.90 | 3.56 | 6.74 | 53.2 | 8.36 | 0.962 | 7134 | 251 | 7288 | 2049–14592 | 9.44 | 0 |
| shared | Tokio | 20 | 314.949 | 5.10 | 3.57 | 7.13 | 55.1 | 8.40 | 0.943 | 3101 | 314 | 3280 | 1488–122800 | 8.45 | 0 |
| shared | C++ epoll | 16 | 314.986 | 3.68 | 3.25 | 6.40 | 50.6 | 5.19 | 0.971 | 804 | 207 | 942 | 543–10132 | 2.73 | 0 |
| shared | C++ epoll | 20 | 314.982 | 3.90 | 3.45 | 6.70 | 52.7 | 5.19 | 0.955 | 2259 | 291 | 2448 | 560–24751 | 4.59 | 0 |
| shared-loaded | Rill | 16 | 314.984 | 4.12 | 3.40 | 7.96 | 62.7 | 4.75 | 0.962 | 13006 | 201 | 13140 | 9465–34273 | 17.87 | 0 |
| shared-loaded | Rill | 20 | 314.978 | 3.92 | 3.26 | 7.63 | 60.2 | 4.75 | 0.952 | 16824 | 305 | 17011 | 1602–68832 | 19.53 | 0 |
| shared-loaded | Tokio | 16 | 314.980 | 4.85 | 3.37 | 7.45 | 58.9 | 8.39 | 0.956 | 34040 | 249 | 34274 | 31145–41747 | 42.35 | 0 |
| shared-loaded | Tokio | 20 | 314.968 | 4.97 | 3.48 | 7.54 | 59.3 | 8.41 | 0.956 | 66770 | 319 | 66936 | 31050–96942 | 63.76 | 0 |
| shared-loaded | C++ epoll | 16 | 314.984 | 4.00 | 3.42 | 7.89 | 62.0 | 5.19 | 0.968 | 14285 | 215 | 14418 | 5699–43836 | 18.62 | 0 |
| shared-loaded | C++ epoll | 20 | 314.929 | 4.07 | 3.58 | 8.02 | 63.1 | 5.19 | 0.974 | 2607 | 283 | 2763 | 1536–23778 | 6.91 | 0 |
| split | Rill | 16 | 204.032 | 5.64 | 4.60 | 9.14 | 93.6 | 4.59 | 0.956 | 2105500 | 194 | 2105600 | 1537300–2199800 | 100.00 | 0 |
| split | Rill | 20 | 237.799 | 5.05 | 4.20 | 8.13 | 98.0 | 4.59 | 0.965 | 1197200 | 209 | 1197200 | 1090800–1863500 | 100.00 | 0 |
| split | Tokio | 16 | 265.320 | 6.02 | 4.08 | 6.80 | 91.0 | 8.32 | 0.977 | 710300 | 154 | 710300 | 647500–960600 | 100.00 | 0 |
| split | Tokio | 20 | 279.227 | 5.85 | 4.04 | 6.58 | 96.1 | 8.32 | 0.968 | 500000 | 210 | 500100 | 152000–556500 | 100.00 | 0 |
| split | C++ epoll | 16 | 218.998 | 5.23 | 4.69 | 8.45 | 93.1 | 5.15 | 0.974 | 1661800 | 188 | 1661900 | 1514200–1828600 | 100.00 | 0 |
| split | C++ epoll | 20 | 251.722 | 4.77 | 4.18 | 7.89 | 96.0 | 5.15 | 0.987 | 1033600 | 246 | 1033800 | 420700–1500100 | 100.00 | 0 |
| split-loaded | Rill | 16 | 200.464 | 5.51 | 4.59 | 8.73 | 89.4 | 4.57 | 0.994 | 2162900 | 191 | 2163000 | 1735300–2739700 | 100.00 | 0 |
| split-loaded | Rill | 20 | 235.114 | 5.21 | 4.33 | 8.13 | 97.2 | 4.58 | 0.925 | 1331600 | 265 | 1331700 | 1182900–2177800 | 100.00 | 0 |
| split-loaded | Tokio | 16 | 223.501 | 6.13 | 4.36 | 7.81 | 87.2 | 8.34 | 0.987 | 1579300 | 162 | 1579300 | 1500100–1608000 | 100.00 | 0 |
| split-loaded | Tokio | 20 | 243.806 | 5.87 | 3.90 | 7.83 | 94.6 | 8.23 | 0.931 | 1256200 | 255 | 1256300 | 1176000–1375200 | 100.00 | 0 |
| split-loaded | C++ epoll | 16 | 201.695 | 5.13 | 4.64 | 8.81 | 92.3 | 5.15 | 0.971 | 2121300 | 193 | 2121400 | 1600300–2870500 | 100.00 | 0 |
| split-loaded | C++ epoll | 20 | 228.648 | 4.89 | 4.35 | 8.43 | 97.0 | 5.15 | 0.968 | 1438500 | 265 | 1438600 | 1171800–2361000 | 100.00 | 0 |

## CPU needed at the offered rate

At the measured costs, multiply µs/update by 0.315 to get logical CPUs needed for 315K/s. Shared has four logical CPUs in total. Split has two per process. Over counts trials that exceed the applicable budget. The second figure in each cell includes added sender work. Fitting the arithmetic budget alone cannot establish headroom.

| Placement | Server | Slots | Server CPUs | Client CPUs | Total CPUs | Over /3 | ≥99% verified by cutoff /3 |
|---|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 1.21 / 1.30 | 2.07 / 2.51 | 3.28 / 3.81 | 0 / 0 | 3 / 3 |
| shared | Rill | 20 | 1.17 / 1.24 | 1.97 / 2.40 | 3.14 / 3.66 | 0 / 0 | 3 / 3 |
| shared | Tokio | 16 | 1.54 / 1.53 | 2.12 / 2.35 | 3.67 / 3.87 | 0 / 0 | 3 / 3 |
| shared | Tokio | 20 | 1.60 / 1.56 | 2.24 / 2.38 | 3.85 / 3.96 | 0 / 1 | 2 / 2 |
| shared | C++ epoll | 16 | 1.16 / 1.26 | 2.02 / 2.49 | 3.18 / 3.75 | 0 / 0 | 3 / 3 |
| shared | C++ epoll | 20 | 1.23 / 1.28 | 2.11 / 2.53 | 3.34 / 3.81 | 0 / 0 | 3 / 3 |
| split | Rill | 16 | 1.78 / 1.74 | 2.88 / 2.75 | 4.67 / 4.49 | 3 / 3 | 0 / 0 |
| split | Rill | 20 | 1.59 / 1.64 | 2.56 / 2.56 | 4.15 / 4.26 | 3 / 3 | 0 / 0 |
| split | Tokio | 16 | 1.90 / 1.93 | 2.14 / 2.46 | 4.04 / 4.41 | 3 / 3 | 0 / 0 |
| split | Tokio | 20 | 1.84 / 1.85 | 2.07 / 2.47 | 3.94 / 4.31 | 2 / 3 | 1 / 0 |
| split | C++ epoll | 16 | 1.65 / 1.62 | 2.66 / 2.78 | 4.31 / 4.42 | 3 / 3 | 0 / 0 |
| split | C++ epoll | 20 | 1.50 / 1.54 | 2.49 / 2.65 | 3.94 / 4.19 | 3 / 3 | 0 / 0 |

## Instrumented client and parser

RX is a Linux software receive timestamp, which can precede socket readability. Earlier means the entire clock bracket precedes or equals read entry. The two intervals touching RX use the upper endpoint for duration before histogram bucketing. P99s are independent and cannot be added. CPU changes are median differences from the corresponding ordinary trials in the same rounds.

| Placement | Server | Slots | K/s | Server Δ µs | Client Δ µs | Earlier % | Dispatch → parser p99 µs | Parser → RX p99 µs | RX → verified p99 µs | Scheduled p99 µs | Mean bracket ns |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 314.984 | 0.31 | 0.53 | 93.74 | 137 | 2 | 86 | 3654 | 48.3 |
| shared | Rill | 20 | 314.981 | 0.75 | 0.93 | 93.76 | 165 | 2 | 208 | 21882 | 48.3 |
| shared | Tokio | 16 | 314.984 | -0.02 | -0.11 | 93.74 | 155 | 2 | 97 | 14105 | 47.9 |
| shared | Tokio | 20 | 314.981 | 0.46 | 0.32 | 93.75 | 176 | 2 | 193 | 7514 | 48.2 |
| shared | C++ epoll | 16 | 314.984 | 0.55 | 1.13 | 93.74 | 149 | 2 | 88 | 3669 | 50.4 |
| shared | C++ epoll | 20 | 314.981 | 0.54 | 0.80 | 93.75 | 167 | 2 | 200 | 7614 | 48.4 |
| split | Rill | 16 | 222.647 | -0.12 | -0.49 | 95.92 | 94 | 2 | 166 | 1701100 | 49.1 |
| split | Rill | 20 | 239.026 | -0.19 | -1.03 | 98.39 | 92 | 2 | 201 | 1255500 | 49.7 |
| split | Tokio | 16 | 265.109 | 0.02 | 0.26 | 97.56 | 85 | 2 | 114 | 685100 | 50.0 |
| split | Tokio | 20 | 261.039 | -0.12 | 0.65 | 97.90 | 108 | 2 | 192 | 695800 | 49.1 |
| split | C++ epoll | 16 | 232.572 | -0.31 | -0.60 | 95.92 | 89 | 2 | 165 | 1368500 | 49.1 |
| split | C++ epoll | 20 | 265.685 | 0.22 | 0.17 | 98.70 | 104 | 3 | 227 | 698100 | 48.8 |

First point at or beyond 500 µs. Counts sum across three trials, 3,780,000 arrivals per row. An ambiguous clock bracket crosses the deadline after an on-time parser observation.

| Placement | Server | Slots | Dispatch | Parser | RX | Verified | RX boundary unclear | All late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 1049463 | 23918 | 440 | 14228 | 19 | 1088068 |
| shared | Rill | 20 | 1512290 | 15167 | 333 | 16992 | 8 | 1544790 |
| shared | Tokio | 16 | 434254 | 31534 | 609 | 18486 | 15 | 484898 |
| shared | Tokio | 20 | 1388147 | 38514 | 729 | 34130 | 14 | 1461534 |
| shared | C++ epoll | 16 | 1361794 | 18632 | 448 | 10370 | 10 | 1391254 |
| shared | C++ epoll | 20 | 1050110 | 20850 | 513 | 22592 | 9 | 1094074 |
| split | Rill | 16 | 3779871 | 17 | 0 | 16 | 0 | 3779904 |
| split | Rill | 20 | 3779852 | 3 | 0 | 57 | 0 | 3779912 |
| split | Tokio | 16 | 3779859 | 21 | 2 | 6 | 0 | 3779888 |
| split | Tokio | 20 | 3627070 | 370 | 53 | 1795 | 2 | 3629290 |
| split | C++ epoll | 16 | 3779832 | 16 | 0 | 24 | 0 | 3779872 |
| split | C++ epoll | 20 | 3779839 | 6 | 2 | 41 | 0 | 3779888 |
