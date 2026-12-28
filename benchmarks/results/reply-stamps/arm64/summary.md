# When did Linux timestamp the reply?

Source `8e8c4ec6d3a644acb0d45b71056ae78ea5ef9537`. The [blind control](blind/summary.md) covered the shared 16-slot baseline. 0/8 pairs met every variation budget. 2/16 runs verified at least 99% of arrivals by cutoff.
**Calibration failed. These runs cannot establish a win.**

Medians of three runs at 315K/s. Each sender refills 16 positions. A window of 20 carries four positions into the next group. Shared pairs four workers and four senders on four logical CPUs. Split gives each process two logical CPUs. Rate counts verified replies by four seconds. CPU, late counts and latencies include the drain. RSS is active server memory after drain.

## Ordinary client

Loaded adds at least 1 µs of CPU work per update to the sender. Busy is the busiest sender’s CPU fraction. Progress divides the least active session count by the most active. Met requires over 300K verified/s, below 4.5 µs of server CPU per update and scheduled p99 below 500 µs.

| Mode | Server | Slots | K/s | Server µs | Kernel µs | Client µs | Busy % | RSS MiB | Progress | Dispatch p99 µs | Dispatch → verified p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 287.183 | 5.77 | 5.13 | 8.13 | 58.3 | 5.66 | 0.952 | 403500 | 239 | 403700 | 326700–614700 | 100.00 | 0 |
| shared | Rill | 20 | 280.603 | 5.79 | 5.11 | 8.36 | 59.5 | 5.66 | 0.962 | 451700 | 292 | 451900 | 439600–710000 | 100.00 | 0 |
| shared | Tokio | 16 | 285.868 | 5.91 | 4.96 | 8.08 | 57.5 | 9.14 | 0.968 | 420600 | 239 | 420700 | 362300–815400 | 100.00 | 0 |
| shared | Tokio | 20 | 254.428 | 6.24 | 5.17 | 9.43 | 60.1 | 9.14 | 0.974 | 954000 | 319 | 954300 | 414900–1031500 | 100.00 | 0 |
| shared | C++ epoll | 16 | 289.711 | 5.61 | 5.27 | 8.11 | 59.2 | 6.78 | 0.971 | 345600 | 236 | 345700 | 301400–556300 | 100.00 | 0 |
| shared | C++ epoll | 20 | 283.981 | 5.52 | 5.21 | 8.39 | 60.2 | 6.78 | 0.971 | 399700 | 291 | 399900 | 389600–525400 | 100.00 | 0 |
| shared-loaded | Rill | 16 | 269.149 | 5.83 | 5.19 | 8.91 | 60.5 | 5.66 | 0.968 | 641300 | 244 | 641500 | 437000–882800 | 100.00 | 0 |
| shared-loaded | Rill | 20 | 254.169 | 5.84 | 5.17 | 9.96 | 62.5 | 5.66 | 0.959 | 1006400 | 323 | 1006600 | 942000–1014900 | 100.00 | 0 |
| shared-loaded | Tokio | 16 | 247.614 | 6.16 | 5.12 | 9.84 | 60.9 | 9.14 | 0.971 | 1071200 | 255 | 1071400 | 866900–1116000 | 100.00 | 0 |
| shared-loaded | Tokio | 20 | 250.749 | 6.10 | 5.08 | 9.76 | 61.5 | 9.12 | 0.965 | 1006400 | 320 | 1006600 | 760200–1201000 | 100.00 | 0 |
| shared-loaded | C++ epoll | 16 | 264.757 | 5.58 | 5.25 | 9.52 | 62.8 | 6.78 | 0.977 | 777900 | 239 | 778000 | 443500–797600 | 100.00 | 0 |
| shared-loaded | C++ epoll | 20 | 263.940 | 5.66 | 5.35 | 9.37 | 63.0 | 6.78 | 0.956 | 711600 | 306 | 711800 | 551000–888400 | 100.00 | 0 |
| split | Rill | 16 | 225.687 | 7.04 | 6.34 | 8.64 | 98.3 | 5.49 | 0.984 | 1528600 | 140 | 1528700 | 923000–1576400 | 100.00 | 0 |
| split | Rill | 20 | 241.655 | 6.90 | 6.21 | 8.21 | 99.4 | 5.49 | 0.968 | 1210600 | 194 | 1210700 | 766900–1499300 | 100.00 | 0 |
| split | Tokio | 16 | 228.772 | 7.44 | 6.31 | 8.33 | 97.0 | 9.07 | 0.971 | 1468600 | 135 | 1468700 | 1411900–1556900 | 100.00 | 0 |
| split | Tokio | 20 | 270.581 | 6.60 | 5.67 | 7.36 | 98.9 | 9.07 | 0.968 | 685700 | 173 | 685800 | 281300–745300 | 100.00 | 0 |
| split | C++ epoll | 16 | 238.199 | 6.78 | 6.40 | 8.30 | 98.6 | 6.73 | 0.968 | 1278400 | 136 | 1278500 | 1044700–1655600 | 100.00 | 0 |
| split | C++ epoll | 20 | 244.569 | 6.83 | 6.40 | 8.27 | 99.1 | 6.73 | 0.974 | 1246900 | 195 | 1247000 | 1032300–1677100 | 100.00 | 0 |
| split-loaded | Rill | 16 | 188.512 | 7.28 | 6.52 | 10.17 | 97.7 | 5.48 | 0.987 | 2473700 | 148 | 2473800 | 2161700–2791400 | 100.00 | 0 |
| split-loaded | Rill | 20 | 238.447 | 6.78 | 6.13 | 8.23 | 98.8 | 5.48 | 0.974 | 1232300 | 180 | 1232400 | 1054400–1286200 | 100.00 | 0 |
| split-loaded | Tokio | 16 | 200.580 | 7.30 | 6.18 | 9.69 | 98.1 | 9.07 | 0.981 | 2179500 | 140 | 2179500 | 2125600–2326600 | 100.00 | 0 |
| split-loaded | Tokio | 20 | 217.879 | 7.12 | 6.06 | 9.10 | 99.2 | 9.06 | 0.974 | 1768700 | 204 | 1768800 | 1327100–1930200 | 100.00 | 0 |
| split-loaded | C++ epoll | 16 | 213.983 | 6.64 | 6.25 | 9.02 | 97.9 | 6.74 | 0.962 | 1811900 | 134 | 1812000 | 1747600–2442700 | 100.00 | 0 |
| split-loaded | C++ epoll | 20 | 213.731 | 6.72 | 6.33 | 9.02 | 99.0 | 6.73 | 0.984 | 1733100 | 210 | 1733200 | 1696300–2546400 | 100.00 | 0 |

## CPU needed at the offered rate

At the measured costs, multiply µs/update by 0.315 to get logical CPUs needed for 315K/s. Shared has four logical CPUs in total. Split has two per process. Over counts trials that exceed the applicable budget. The second figure in each cell includes added sender work. Fitting the arithmetic budget alone cannot establish headroom.

| Placement | Server | Slots | Server CPUs | Client CPUs | Total CPUs | Over /3 | ≥99% verified by cutoff /3 |
|---|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 1.82 / 1.84 | 2.56 / 2.81 | 4.38 / 4.60 | 3 / 3 | 0 / 0 |
| shared | Rill | 20 | 1.82 / 1.84 | 2.63 / 3.14 | 4.43 / 4.97 | 3 / 3 | 0 / 0 |
| shared | Tokio | 16 | 1.86 / 1.94 | 2.54 / 3.10 | 4.41 / 5.04 | 3 / 3 | 0 / 0 |
| shared | Tokio | 20 | 1.97 / 1.92 | 2.97 / 3.07 | 4.94 / 4.99 | 3 / 3 | 0 / 0 |
| shared | C++ epoll | 16 | 1.77 / 1.76 | 2.55 / 3.00 | 4.32 / 4.76 | 3 / 3 | 0 / 0 |
| shared | C++ epoll | 20 | 1.74 / 1.78 | 2.64 / 2.95 | 4.38 / 4.69 | 3 / 3 | 0 / 0 |
| split | Rill | 16 | 2.22 / 2.29 | 2.72 / 3.20 | 4.96 / 5.50 | 3 / 3 | 0 / 0 |
| split | Rill | 20 | 2.17 / 2.13 | 2.59 / 2.59 | 4.76 / 4.73 | 3 / 3 | 0 / 0 |
| split | Tokio | 16 | 2.34 / 2.30 | 2.62 / 3.05 | 4.91 / 5.35 | 3 / 3 | 0 / 0 |
| split | Tokio | 20 | 2.08 / 2.24 | 2.32 / 2.87 | 4.40 / 5.09 | 3 / 3 | 0 / 0 |
| split | C++ epoll | 16 | 2.13 / 2.09 | 2.61 / 2.84 | 4.73 / 4.93 | 3 / 3 | 0 / 0 |
| split | C++ epoll | 20 | 2.15 / 2.12 | 2.61 / 2.84 | 4.76 / 4.96 | 3 / 3 | 0 / 0 |

## Instrumented client and parser

RX is a Linux software receive timestamp, which can precede socket readability. Earlier means the entire clock bracket precedes or equals read entry. The two intervals touching RX use the upper endpoint for duration before histogram bucketing. P99s are independent and cannot be added. CPU changes are median differences from the corresponding ordinary trials in the same rounds.

| Placement | Server | Slots | K/s | Server Δ µs | Client Δ µs | Earlier % | Dispatch → parser p99 µs | Parser → RX p99 µs | RX → verified p99 µs | Scheduled p99 µs | Mean bracket ns |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 277.864 | 0.11 | 0.55 | 93.75 | 157 | 5 | 95 | 533500 | 65.6 |
| shared | Rill | 20 | 268.723 | 0.00 | 0.56 | 93.75 | 179 | 5 | 184 | 721500 | 65.8 |
| shared | Tokio | 16 | 263.166 | 0.11 | 0.31 | 93.74 | 171 | 5 | 99 | 781400 | 66.4 |
| shared | Tokio | 20 | 262.212 | 0.06 | -0.04 | 93.75 | 181 | 5 | 183 | 843700 | 66.6 |
| shared | C++ epoll | 16 | 268.797 | 0.06 | 0.96 | 93.74 | 168 | 5 | 96 | 667100 | 65.8 |
| shared | C++ epoll | 20 | 272.301 | 0.03 | 0.64 | 93.75 | 169 | 5 | 180 | 629600 | 67.2 |
| split | Rill | 16 | 244.573 | -0.15 | -0.10 | 99.17 | 34 | 5 | 104 | 1142300 | 62.5 |
| split | Rill | 20 | 261.005 | -0.38 | -0.68 | 99.88 | 40 | 5 | 163 | 791800 | 62.5 |
| split | Tokio | 16 | 238.934 | -0.37 | -0.33 | 98.22 | 38 | 5 | 103 | 1303800 | 62.8 |
| split | Tokio | 20 | 251.169 | 0.21 | 0.37 | 99.90 | 43 | 5 | 159 | 939000 | 63.0 |
| split | C++ epoll | 16 | 233.168 | -0.06 | -0.12 | 99.53 | 34 | 5 | 114 | 1408400 | 62.5 |
| split | C++ epoll | 20 | 230.135 | -0.10 | -0.15 | 99.91 | 37 | 5 | 175 | 1354200 | 62.5 |

First point at or beyond 500 µs. Counts sum across three trials, 3,780,000 arrivals per row. An ambiguous clock bracket crosses the deadline after an on-time parser observation.

| Placement | Server | Slots | Dispatch | Parser | RX | Verified | RX boundary unclear | All late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | Rill | 16 | 3779572 | 274 | 4 | 76 | 0 | 3779926 |
| shared | Rill | 20 | 3779711 | 274 | 3 | 12 | 0 | 3780000 |
| shared | Tokio | 16 | 3779570 | 279 | 1 | 44 | 0 | 3779894 |
| shared | Tokio | 20 | 3779794 | 167 | 0 | 23 | 0 | 3779984 |
| shared | C++ epoll | 16 | 3779723 | 171 | 3 | 53 | 0 | 3779950 |
| shared | C++ epoll | 20 | 3779775 | 186 | 2 | 1 | 0 | 3779964 |
| split | Rill | 16 | 3779772 | 25 | 1 | 49 | 0 | 3779847 |
| split | Rill | 20 | 3779869 | 22 | 1 | 60 | 0 | 3779952 |
| split | Tokio | 16 | 3779914 | 3 | 0 | 35 | 0 | 3779952 |
| split | Tokio | 20 | 3779875 | 16 | 2 | 80 | 0 | 3779973 |
| split | C++ epoll | 16 | 3779839 | 58 | 2 | 37 | 0 | 3779936 |
| split | C++ epoll | 20 | 3779909 | 6 | 1 | 51 | 0 | 3779967 |
