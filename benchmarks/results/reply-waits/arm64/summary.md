# WebSocket reply order

[Measured revision](https://github.com/davidfowl/rill/commit/fa13ed5336b541a203841f52e34584d44563594b) · [Build and placement](manifest.txt) · [Trials](pressure.csv) · [Read probes](replies.csv) · [Paced senders](lanes.csv) · [Task snapshots](tasks.csv)

Each process upgraded 4,096 sockets. Every reply passed the state check. Four idle sessions expired. All 4,092 active sessions made progress. Each ordinary row gives medians over three processes. Compare within a placement.

## One server CPU, 48 total positions

Single refills after each reply. FIFO and tail refill after the whole group. Tail checks the final position first and then checks the rest in order. Both clients skip silent positions. CPU is µs per update. Switches count all voluntary client context switches per thousand replies. Reply p99 starts at encoding. Progress divides minimum by maximum session count.

| Server | Senders | Read | k/s | Server CPU | Kernel | Client CPU | Switches/1K | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 | Single | 219.74 | 4.56 | 4.16 | 4.00 | 257.5 | 243 | 99.1% |
| Rill | 2 | FIFO | 207.34 | 4.82 | 4.49 | 4.00 | 501.2 | 172 | 99.0% |
| Rill | 2 | Tail | 246.05 | 4.06 | 3.69 | 3.37 | 41.7 | 183 | 99.6% |
| Rill | 3 | Single | 206.06 | 4.85 | 4.49 | 4.25 | 367.2 | 258 | 98.5% |
| Rill | 3 | FIFO | 205.74 | 4.86 | 4.48 | 4.07 | 500.8 | 202 | 98.0% |
| Rill | 3 | Tail | 240.87 | 4.15 | 3.77 | 3.48 | 62.9 | 198 | 98.3% |
| Tokio | 2 | Single | 230.13 | 4.35 | 3.83 | 3.79 | 126.3 | 230 | 99.1% |
| Tokio | 2 | FIFO | 204.41 | 4.89 | 4.35 | 3.99 | 497.4 | 183 | 99.5% |
| Tokio | 2 | Tail | 213.90 | 4.68 | 4.11 | 3.80 | 339.4 | 223 | 99.0% |
| Tokio | 3 | Single | 221.91 | 4.51 | 3.95 | 3.91 | 171.2 | 241 | 98.6% |
| Tokio | 3 | FIFO | 200.50 | 4.99 | 4.41 | 4.07 | 501.3 | 208 | 99.5% |
| Tokio | 3 | Tail | 223.64 | 4.47 | 3.93 | 3.64 | 183.8 | 224 | 98.6% |
| C++ epoll | 2 | Single | 235.60 | 4.24 | 4.04 | 3.90 | 194.7 | 226 | 99.1% |
| C++ epoll | 2 | FIFO | 215.17 | 4.65 | 4.44 | 3.97 | 500.5 | 164 | 99.5% |
| C++ epoll | 2 | Tail | 254.83 | 3.92 | 3.69 | 3.39 | 41.7 | 176 | 99.2% |
| C++ epoll | 3 | Single | 218.88 | 4.57 | 4.39 | 4.14 | 303.2 | 243 | 98.6% |
| C++ epoll | 3 | FIFO | 212.20 | 4.70 | 4.50 | 4.05 | 500.9 | 194 | 99.0% |
| C++ epoll | 3 | Tail | 248.33 | 4.03 | 3.82 | 3.51 | 62.9 | 191 | 99.2% |

## Diagnostic read boundaries

Two independent Rill trials per row with getrusage around each reply. Counts pool both trials. A switched read spans at least one voluntary switch. Multiple sleeps can occur inside a single read. The ratio counts all checked replies divided by voluntary switches in verification. Timing results above exclude these probes.

| Senders | Read | Replies | Switched reads | Switched % | First in group | Later in group | Groups with switch | Replies/switch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 2 | Single | 1793284 | 397965 | 22.19% | 397919 | 46 | 22.19% | 4.51 |
| 2 | FIFO | 1657068 | 817870 | 49.36% | 68904 | 748966 | 100.00% | 2.03 |
| 2 | Tail | 1954714 | 81526 | 4.17% | 81526 | 0 | 100.00% | 23.98 |
| 3 | Single | 1698819 | 508939 | 29.96% | 508893 | 46 | 29.96% | 3.34 |
| 3 | FIFO | 1645208 | 819777 | 49.83% | 102887 | 716890 | 100.00% | 2.01 |
| 3 | Tail | 1901821 | 119588 | 6.29% | 118980 | 608 | 100.00% | 15.90 |

## Scheduled arrivals at 315K/s

Split uses two sender CPUs and two other server CPUs. Shared pairs four workers with four senders on four CPUs. Loaded adds at least 1 µs of client thread CPU per update. Rate counts replies verified within four seconds. CPU and scheduled latency include the drain. A pass requires over 300K/s, under 4.5 µs server CPU and under 500 µs scheduled p99 together.

| Layout | Server | Read | k/s | Server µs | Kernel µs | Client µs | Extra µs | Busiest sender | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| split | Rill | FIFO | 314.993 | 4.51 | 4.08 | 4.03 | 0.000 | 63.2% | 2049 | 50 | 2105 | 0/3 |
| split | Rill | Tail | 314.992 | 4.21 | 3.80 | 3.86 | 0.000 | 61.0% | 5467 | 82 | 5540 | 0/3 |
| split | Tokio | FIFO | 314.992 | 4.58 | 4.03 | 4.00 | 0.000 | 62.9% | 1731 | 49 | 1774 | 0/3 |
| split | Tokio | Tail | 314.992 | 4.31 | 3.78 | 3.87 | 0.000 | 61.0% | 3875 | 84 | 3954 | 0/3 |
| split | C++ epoll | FIFO | 314.992 | 4.29 | 4.04 | 4.00 | 0.000 | 62.9% | 1380 | 50 | 1422 | 0/3 |
| split | C++ epoll | Tail | 314.992 | 4.05 | 3.79 | 3.86 | 0.000 | 60.6% | 2411 | 79 | 2487 | 0/3 |
| split-loaded | Rill | FIFO | 314.992 | 4.50 | 4.07 | 5.00 | 1.017 | 78.5% | 10567 | 50 | 10601 | 0/3 |
| split-loaded | Rill | Tail | 298.752 | 4.22 | 3.80 | 4.84 | 1.017 | 72.2% | 215600 | 82 | 215600 | 0/3 |
| split-loaded | Tokio | FIFO | 314.992 | 4.56 | 3.98 | 5.00 | 1.015 | 78.4% | 13007 | 50 | 13046 | 0/3 |
| split-loaded | Tokio | Tail | 293.378 | 4.32 | 3.74 | 4.81 | 1.017 | 70.6% | 289600 | 84 | 289600 | 0/3 |
| split-loaded | C++ epoll | FIFO | 314.992 | 4.29 | 4.01 | 5.02 | 1.019 | 79.1% | 6518 | 50 | 6553 | 0/3 |
| split-loaded | C++ epoll | Tail | 305.449 | 4.06 | 3.83 | 4.85 | 1.014 | 73.8% | 123100 | 80 | 123200 | 0/3 |
| shared | Rill | FIFO | 314.992 | 2.83 | 2.46 | 3.21 | 0.000 | 25.3% | 53 | 90 | 142 | 3/3 |
| shared | Rill | Tail | 314.992 | 2.84 | 2.45 | 3.19 | 0.000 | 25.1% | 53 | 90 | 143 | 3/3 |
| shared | Tokio | FIFO | 314.992 | 2.96 | 2.41 | 3.25 | 0.000 | 25.7% | 53 | 92 | 145 | 3/3 |
| shared | Tokio | Tail | 314.992 | 2.95 | 2.41 | 3.25 | 0.000 | 25.6% | 53 | 93 | 146 | 3/3 |
| shared | C++ epoll | FIFO | 314.992 | 2.65 | 2.43 | 3.20 | 0.000 | 25.2% | 53 | 87 | 139 | 3/3 |
| shared | C++ epoll | Tail | 314.992 | 2.65 | 2.40 | 3.19 | 0.000 | 25.1% | 53 | 87 | 140 | 3/3 |
| shared-loaded | Rill | FIFO | 314.988 | 2.83 | 2.47 | 4.25 | 1.019 | 33.4% | 70 | 90 | 159 | 3/3 |
| shared-loaded | Rill | Tail | 314.988 | 2.84 | 2.44 | 4.22 | 1.017 | 33.2% | 70 | 90 | 160 | 3/3 |
| shared-loaded | Tokio | FIFO | 314.988 | 2.95 | 2.45 | 4.28 | 1.017 | 33.9% | 71 | 92 | 162 | 3/3 |
| shared-loaded | Tokio | Tail | 314.988 | 2.95 | 2.38 | 4.27 | 1.017 | 33.7% | 70 | 93 | 162 | 3/3 |
| shared-loaded | C++ epoll | FIFO | 314.988 | 2.65 | 2.43 | 4.24 | 1.016 | 33.5% | 70 | 87 | 156 | 3/3 |
| shared-loaded | C++ epoll | Tail | 314.988 | 2.65 | 2.42 | 4.23 | 1.017 | 33.3% | 70 | 87 | 157 | 3/3 |

## Tail versus FIFO in the same round

Each column counts strict improvements with the same host, server, round, placement and full refill. The single-refill controls are excluded. At a fixed offer the two throughputs can differ by only a few replies.

| Layout | Pairs | Higher rate | Lower server CPU | Lower kernel CPU | Lower client CPU | Fewer client switches | Lower p99 |
|---|---:|---:|---:|---:|---:|---:|---:|
| two | 9 | 8 | 9 | 9 | 8 | 9 | 0 |
| three | 9 | 9 | 9 | 9 | 9 | 9 | 4 |
| split | 9 | 1 | 9 | 9 | 9 | 9 | 1 |
| split-loaded | 9 | 0 | 9 | 9 | 9 | 9 | 0 |
| shared | 9 | 1 | 4 | 6 | 8 | 5 | 1 |
| shared-loaded | 9 | 3 | 1 | 5 | 8 | 4 | 0 |
