# WebSocket reply order

[Measured revision](https://github.com/davidfowl/rill/commit/fa13ed5336b541a203841f52e34584d44563594b) · [Build and placement](manifest.txt) · [Trials](pressure.csv) · [Read probes](replies.csv) · [Paced senders](lanes.csv) · [Task snapshots](tasks.csv)

Each process upgraded 4,096 sockets. Every reply passed the state check. Four idle sessions expired. All 4,092 active sessions made progress. Each ordinary row gives medians over three processes. Compare within a placement.

## One server CPU, 48 total positions

Single refills after each reply. FIFO and tail refill after the whole group. Tail checks the final position first and then checks the rest in order. Both clients skip silent positions. CPU is µs per update. Switches count all voluntary client context switches per thousand replies. Reply p99 starts at encoding. Progress divides minimum by maximum session count.

| Server | Senders | Read | k/s | Server CPU | Kernel | Client CPU | Switches/1K | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2 | Single | 162.89 | 6.07 | 5.37 | 6.56 | 287.4 | 676 | 95.7% |
| Rill | 2 | FIFO | 145.54 | 6.68 | 6.03 | 6.73 | 414.5 | 453 | 98.0% |
| Rill | 2 | Tail | 227.33 | 4.24 | 3.61 | 5.43 | 41.7 | 375 | 97.5% |
| Rill | 3 | Single | 145.12 | 6.83 | 6.10 | 6.98 | 473.3 | 600 | 97.9% |
| Rill | 3 | FIFO | 132.74 | 7.44 | 6.74 | 7.13 | 574.0 | 560 | 98.4% |
| Rill | 3 | Tail | 212.15 | 4.69 | 4.00 | 5.81 | 63.0 | 363 | 98.6% |
| Tokio | 2 | Single | 129.30 | 7.65 | 5.94 | 7.35 | 308.4 | 748 | 97.6% |
| Tokio | 2 | FIFO | 114.60 | 8.46 | 7.06 | 7.43 | 490.3 | 849 | 98.2% |
| Tokio | 2 | Tail | 160.53 | 6.14 | 5.01 | 6.13 | 216.2 | 508 | 97.5% |
| Tokio | 3 | Single | 141.72 | 7.02 | 5.87 | 7.14 | 415.0 | 597 | 96.5% |
| Tokio | 3 | FIFO | 123.73 | 7.98 | 6.71 | 7.15 | 576.4 | 588 | 97.6% |
| Tokio | 3 | Tail | 178.85 | 5.58 | 4.52 | 6.08 | 187.0 | 445 | 97.2% |
| C++ epoll | 2 | Single | 182.62 | 5.42 | 4.96 | 6.29 | 281.6 | 625 | 98.2% |
| C++ epoll | 2 | FIFO | 129.72 | 7.52 | 6.96 | 7.21 | 492.5 | 502 | 98.4% |
| C++ epoll | 2 | Tail | 216.76 | 4.30 | 3.77 | 5.63 | 41.7 | 367 | 96.8% |
| C++ epoll | 3 | Single | 137.21 | 7.23 | 6.71 | 7.41 | 465.6 | 662 | 97.1% |
| C++ epoll | 3 | FIFO | 136.57 | 7.29 | 6.90 | 7.10 | 577.1 | 499 | 97.8% |
| C++ epoll | 3 | Tail | 244.91 | 4.07 | 3.66 | 5.53 | 63.0 | 349 | 96.8% |

## Diagnostic read boundaries

Two independent Rill trials per row with getrusage around each reply. Counts pool both trials. A switched read spans at least one voluntary switch. Multiple sleeps can occur inside a single read. The ratio counts all checked replies divided by voluntary switches in verification. Timing results above exclude these probes.

| Senders | Read | Replies | Switched reads | Switched % | First in group | Later in group | Groups with switch | Replies/switch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 2 | Single | 1107057 | 324387 | 29.30% | 324356 | 31 | 29.30% | 3.41 |
| 2 | FIFO | 1055088 | 456281 | 43.25% | 23500 | 432781 | 94.02% | 2.31 |
| 2 | Tail | 1536611 | 64046 | 4.17% | 64046 | 0 | 99.93% | 23.99 |
| 3 | Single | 1042567 | 500915 | 48.05% | 500853 | 62 | 48.04% | 2.08 |
| 3 | FIFO | 978229 | 549524 | 56.18% | 58432 | 491092 | 99.52% | 1.78 |
| 3 | Tail | 1692099 | 106457 | 6.29% | 105838 | 619 | 99.99% | 15.89 |

## Scheduled arrivals at 315K/s

Split uses two sender CPUs and two other server CPUs. Shared pairs four workers with four senders on four CPUs. Loaded adds at least 1 µs of client thread CPU per update. Rate counts replies verified within four seconds. CPU and scheduled latency include the drain. A pass requires over 300K/s, under 4.5 µs server CPU and under 500 µs scheduled p99 together.

| Layout | Server | Read | k/s | Server µs | Kernel µs | Client µs | Extra µs | Busiest sender | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| split | Rill | FIFO | 249.705 | 5.21 | 4.35 | 7.11 | 0.000 | 89.4% | 1035400 | 187 | 1035500 | 0/3 |
| split | Rill | Tail | 256.965 | 5.08 | 4.39 | 6.49 | 0.000 | 82.2% | 931100 | 218 | 931200 | 0/3 |
| split | Tokio | FIFO | 266.763 | 5.75 | 4.14 | 6.46 | 0.000 | 83.4% | 650900 | 160 | 651000 | 0/3 |
| split | Tokio | Tail | 247.714 | 5.87 | 4.42 | 6.40 | 0.000 | 78.7% | 1044200 | 219 | 1044200 | 0/3 |
| split | C++ epoll | FIFO | 241.252 | 5.11 | 4.59 | 7.12 | 0.000 | 88.3% | 1090500 | 193 | 1090600 | 0/3 |
| split | C++ epoll | Tail | 251.742 | 4.94 | 4.43 | 6.67 | 0.000 | 80.9% | 992200 | 231 | 992300 | 0/3 |
| split-loaded | Rill | FIFO | 220.093 | 5.60 | 4.86 | 7.88 | 1.066 | 87.3% | 1681100 | 181 | 1681200 | 0/3 |
| split-loaded | Rill | Tail | 207.034 | 5.53 | 4.74 | 7.63 | 1.054 | 81.6% | 1879000 | 222 | 1879100 | 0/3 |
| split-loaded | Tokio | FIFO | 218.514 | 6.13 | 4.60 | 7.62 | 1.065 | 84.1% | 1687200 | 174 | 1687200 | 0/3 |
| split-loaded | Tokio | Tail | 218.463 | 5.46 | 4.09 | 7.33 | 1.059 | 82.3% | 1622900 | 210 | 1623000 | 0/3 |
| split-loaded | C++ epoll | FIFO | 216.289 | 5.16 | 4.56 | 8.35 | 1.051 | 91.2% | 1855300 | 165 | 1855400 | 0/3 |
| split-loaded | C++ epoll | Tail | 214.506 | 5.05 | 4.47 | 7.80 | 1.054 | 84.3% | 1914500 | 225 | 1914600 | 0/3 |
| shared | Rill | FIFO | 314.984 | 3.69 | 3.13 | 6.17 | 0.000 | 48.6% | 884 | 200 | 1053 | 1/3 |
| shared | Rill | Tail | 314.988 | 3.59 | 3.02 | 6.02 | 0.000 | 47.6% | 329 | 200 | 486 | 2/3 |
| shared | Tokio | FIFO | 314.985 | 4.18 | 3.06 | 6.03 | 0.000 | 47.8% | 804 | 224 | 983 | 0/3 |
| shared | Tokio | Tail | 314.984 | 4.43 | 3.25 | 6.34 | 0.000 | 49.9% | 2359 | 223 | 2521 | 0/3 |
| shared | C++ epoll | FIFO | 314.984 | 3.72 | 3.28 | 6.40 | 0.000 | 50.4% | 1676 | 220 | 1914 | 0/3 |
| shared | C++ epoll | Tail | 314.986 | 4.07 | 3.65 | 6.91 | 0.000 | 54.8% | 1611 | 206 | 1786 | 0/3 |
| shared-loaded | Rill | FIFO | 314.984 | 3.91 | 3.36 | 7.15 | 1.065 | 56.5% | 14020 | 229 | 14159 | 0/3 |
| shared-loaded | Rill | Tail | 314.984 | 3.71 | 3.11 | 7.04 | 1.062 | 55.3% | 3839 | 209 | 4004 | 0/3 |
| shared-loaded | Tokio | FIFO | 314.984 | 4.28 | 3.14 | 7.04 | 1.058 | 55.7% | 12856 | 230 | 12995 | 0/3 |
| shared-loaded | Tokio | Tail | 314.984 | 4.26 | 3.17 | 7.03 | 1.063 | 55.5% | 5349 | 226 | 5501 | 0/3 |
| shared-loaded | C++ epoll | FIFO | 314.984 | 3.75 | 3.35 | 7.44 | 1.064 | 58.8% | 7924 | 219 | 8074 | 0/3 |
| shared-loaded | C++ epoll | Tail | 314.988 | 3.77 | 3.26 | 7.61 | 1.054 | 60.0% | 16178 | 208 | 16301 | 0/3 |

## Tail versus FIFO in the same round

Each column counts strict improvements with the same host, server, round, placement and full refill. The single-refill controls are excluded. At a fixed offer the two throughputs can differ by only a few replies.

| Layout | Pairs | Higher rate | Lower server CPU | Lower kernel CPU | Lower client CPU | Fewer client switches | Lower p99 |
|---|---:|---:|---:|---:|---:|---:|---:|
| two | 9 | 9 | 9 | 9 | 9 | 9 | 9 |
| three | 9 | 9 | 9 | 9 | 9 | 9 | 9 |
| split | 9 | 7 | 6 | 5 | 7 | 7 | 4 |
| split-loaded | 9 | 3 | 5 | 5 | 7 | 8 | 3 |
| shared | 9 | 6 | 3 | 4 | 3 | 6 | 4 |
| shared-loaded | 9 | 4 | 7 | 6 | 6 | 2 | 5 |
