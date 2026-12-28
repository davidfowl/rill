# WebSocket reply order

[Measured revision](https://github.com/davidfowl/rill/commit/fa13ed5336b541a203841f52e34584d44563594b) · [Build and placement](manifest.txt) · [Trials](pressure.csv) · [Read probes](replies.csv) · [Paced senders](lanes.csv) · [Task snapshots](tasks.csv)

Each process upgraded 4,096 sockets. Every reply passed the state check. Four idle sessions expired. All 4,092 active sessions made progress. Each ordinary row gives medians over three processes. Compare within a placement.

## One server CPU, 48 total positions

Single refills after each reply. FIFO and tail refill after the whole group. Tail checks the final position first and then checks the rest in order. Both clients skip silent positions. CPU is µs per update. Switches count all voluntary client context switches per thousand replies. Reply p99 starts at encoding. Progress divides minimum by maximum session count.

| Server | Senders | Read | k/s | Server CPU | Kernel | Client CPU | Switches/1K | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 | Single | 213.14 | 4.68 | 4.33 | 6.02 | 202.5 | 279 | 99.0% |
| Rill | 2 | FIFO | 195.18 | 5.03 | 4.62 | 6.35 | 363.7 | 178 | 99.0% |
| Rill | 2 | Tail | 227.86 | 4.27 | 3.93 | 4.67 | 41.7 | 233 | 99.1% |
| Rill | 3 | Single | 172.91 | 5.78 | 5.06 | 5.76 | 439.8 | 319 | 98.8% |
| Rill | 3 | FIFO | 176.30 | 5.67 | 5.06 | 5.49 | 531.3 | 246 | 99.4% |
| Rill | 3 | Tail | 234.33 | 4.26 | 3.88 | 4.09 | 62.8 | 214 | 94.1% |
| Tokio | 2 | Single | 202.14 | 4.95 | 4.39 | 5.97 | 220.8 | 301 | 99.0% |
| Tokio | 2 | FIFO | 181.99 | 5.48 | 4.71 | 6.50 | 386.0 | 200 | 98.9% |
| Tokio | 2 | Tail | 203.41 | 4.65 | 4.04 | 5.11 | 143.7 | 249 | 99.0% |
| Tokio | 3 | Single | 176.55 | 5.68 | 4.70 | 5.46 | 306.3 | 376 | 97.8% |
| Tokio | 3 | FIFO | 160.86 | 6.22 | 5.11 | 5.92 | 592.1 | 274 | 98.7% |
| Tokio | 3 | Tail | 172.50 | 5.80 | 4.87 | 5.51 | 327.8 | 314 | 98.2% |
| C++ epoll | 2 | Single | 218.95 | 4.57 | 4.35 | 5.78 | 199.7 | 272 | 99.5% |
| C++ epoll | 2 | FIFO | 197.96 | 4.98 | 4.71 | 6.31 | 377.9 | 174 | 99.4% |
| C++ epoll | 2 | Tail | 252.47 | 3.94 | 3.72 | 4.36 | 41.7 | 194 | 99.2% |
| C++ epoll | 3 | Single | 175.49 | 5.70 | 5.26 | 5.79 | 430.9 | 353 | 98.8% |
| C++ epoll | 3 | FIFO | 165.66 | 6.04 | 5.64 | 6.34 | 633.1 | 263 | 98.8% |
| C++ epoll | 3 | Tail | 241.14 | 4.15 | 3.92 | 4.23 | 62.8 | 210 | 95.5% |

## Diagnostic read boundaries

Two independent Rill trials per row with getrusage around each reply. Counts pool both trials. A switched read spans at least one voluntary switch. Multiple sleeps can occur inside a single read. The ratio counts all checked replies divided by voluntary switches in verification. Timing results above exclude these probes.

| Senders | Read | Replies | Switched reads | Switched % | First in group | Later in group | Groups with switch | Replies/switch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 2 | Single | 1661388 | 308896 | 18.59% | 308844 | 52 | 18.59% | 5.38 |
| 2 | FIFO | 1631078 | 466658 | 28.61% | 44351 | 422307 | 99.83% | 3.50 |
| 2 | Tail | 1902134 | 79333 | 4.17% | 79333 | 0 | 100.00% | 23.98 |
| 3 | Single | 1363917 | 602988 | 44.21% | 602933 | 55 | 44.21% | 2.26 |
| 3 | FIFO | 1433686 | 647803 | 45.18% | 89609 | 558194 | 99.99% | 2.21 |
| 3 | Tail | 1940857 | 121818 | 6.28% | 121418 | 400 | 100.00% | 15.93 |

## Scheduled arrivals at 315K/s

Split uses two sender CPUs and two other server CPUs. Shared pairs four workers with four senders on four CPUs. Loaded adds at least 1 µs of client thread CPU per update. Rate counts replies verified within four seconds. CPU and scheduled latency include the drain. A pass requires over 300K/s, under 4.5 µs server CPU and under 500 µs scheduled p99 together.

| Layout | Server | Read | k/s | Server µs | Kernel µs | Client µs | Extra µs | Busiest sender | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| split | Rill | FIFO | 297.416 | 5.65 | 5.18 | 5.48 | 0.000 | 81.5% | 234400 | 77 | 234400 | 0/3 |
| split | Rill | Tail | 272.446 | 5.34 | 4.90 | 5.36 | 0.000 | 72.9% | 614100 | 110 | 614200 | 0/3 |
| split | Tokio | FIFO | 278.812 | 6.06 | 5.27 | 5.77 | 0.000 | 81.5% | 498600 | 79 | 498600 | 0/3 |
| split | Tokio | Tail | 255.678 | 5.72 | 4.98 | 5.64 | 0.000 | 71.4% | 986100 | 124 | 986100 | 0/3 |
| split | C++ epoll | FIFO | 307.747 | 5.48 | 5.20 | 5.58 | 0.000 | 86.1% | 92232 | 77 | 92277 | 0/3 |
| split | C++ epoll | Tail | 277.736 | 5.17 | 4.90 | 5.27 | 0.000 | 73.4% | 525200 | 108 | 525300 | 0/3 |
| split-loaded | Rill | FIFO | 245.700 | 6.02 | 5.48 | 6.97 | 1.020 | 85.0% | 1134600 | 81 | 1134700 | 0/3 |
| split-loaded | Rill | Tail | 236.321 | 5.35 | 4.90 | 6.43 | 1.019 | 75.9% | 1292100 | 112 | 1292100 | 0/3 |
| split-loaded | Tokio | FIFO | 248.724 | 6.00 | 5.25 | 6.75 | 1.019 | 84.1% | 1090900 | 77 | 1090900 | 0/3 |
| split-loaded | Tokio | Tail | 229.272 | 5.62 | 4.92 | 6.56 | 1.019 | 75.4% | 1470800 | 120 | 1470900 | 0/3 |
| split-loaded | C++ epoll | FIFO | 265.361 | 5.44 | 5.15 | 6.50 | 1.019 | 86.4% | 746500 | 75 | 746500 | 0/3 |
| split-loaded | C++ epoll | Tail | 243.278 | 5.17 | 4.93 | 6.33 | 1.019 | 76.8% | 1169100 | 107 | 1169200 | 0/3 |
| shared | Rill | FIFO | 314.988 | 2.92 | 2.56 | 3.49 | 0.000 | 28.0% | 64 | 102 | 159 | 3/3 |
| shared | Rill | Tail | 314.988 | 3.25 | 2.82 | 3.79 | 0.000 | 30.2% | 75 | 123 | 196 | 3/3 |
| shared | Tokio | FIFO | 314.990 | 3.34 | 2.70 | 3.69 | 0.000 | 29.1% | 209 | 126 | 324 | 3/3 |
| shared | Tokio | Tail | 314.989 | 3.22 | 2.59 | 3.58 | 0.000 | 28.6% | 69 | 119 | 179 | 3/3 |
| shared | C++ epoll | FIFO | 314.990 | 3.11 | 2.85 | 3.88 | 0.000 | 30.8% | 70 | 116 | 175 | 3/3 |
| shared | C++ epoll | Tail | 314.988 | 2.88 | 2.66 | 3.56 | 0.000 | 28.8% | 64 | 100 | 157 | 3/3 |
| shared-loaded | Rill | FIFO | 314.988 | 3.01 | 2.63 | 4.72 | 1.018 | 37.6% | 86 | 117 | 193 | 3/3 |
| shared-loaded | Rill | Tail | 314.988 | 2.98 | 2.60 | 4.70 | 1.018 | 37.2% | 82 | 104 | 179 | 3/3 |
| shared-loaded | Tokio | FIFO | 314.988 | 3.20 | 2.60 | 4.73 | 1.017 | 37.8% | 84 | 109 | 188 | 3/3 |
| shared-loaded | Tokio | Tail | 314.988 | 3.20 | 2.57 | 4.75 | 1.017 | 37.3% | 82 | 108 | 182 | 3/3 |
| shared-loaded | C++ epoll | FIFO | 314.988 | 3.00 | 2.77 | 4.91 | 1.023 | 38.9% | 91 | 114 | 201 | 3/3 |
| shared-loaded | C++ epoll | Tail | 314.988 | 2.86 | 2.62 | 4.75 | 1.019 | 37.6% | 87 | 115 | 194 | 3/3 |

## Tail versus FIFO in the same round

Each column counts strict improvements with the same host, server, round, placement and full refill. The single-refill controls are excluded. At a fixed offer the two throughputs can differ by only a few replies.

| Layout | Pairs | Higher rate | Lower server CPU | Lower kernel CPU | Lower client CPU | Fewer client switches | Lower p99 |
|---|---:|---:|---:|---:|---:|---:|---:|
| two | 9 | 9 | 9 | 9 | 9 | 9 | 0 |
| three | 9 | 9 | 9 | 8 | 9 | 9 | 6 |
| split | 9 | 1 | 9 | 9 | 8 | 9 | 1 |
| split-loaded | 9 | 0 | 9 | 9 | 8 | 9 | 0 |
| shared | 9 | 3 | 4 | 4 | 4 | 6 | 4 |
| shared-loaded | 9 | 4 | 6 | 6 | 6 | 3 | 5 |
