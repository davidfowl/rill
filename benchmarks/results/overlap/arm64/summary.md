# Overlapping WebSocket replies on separate CPUs

[Source](https://github.com/davidfowl/rill/commit/178e12b8ef8758a33ced38c0eb619f138e5354bc) · [Host and binaries](manifest.txt) · [All trials](pressure.csv) · [Senders](lanes.csv) · [Waits](replies.csv) · [Poll and allocation controls](poll.csv)

Two senders, two workers and four distinct logical CPUs under SCHED_OTHER. Each trial verified all replies through drain, progression on 4,092 active connections and four idle expirations. Direct pairs the first sender with the first worker CPU in the manifest. Crossed swaps the two worker CPUs. Loaded spends at least 1 µs extra sender CPU per new update. Control lowers the offer to 180K/s.

## Optimized runs

Medians of three fresh processes. Window 16 checks all replies before the next send. Window 24 leaves eight positions in flight. Each refill after the first has 16 positions. All verification stays FIFO. Rates count replies verified within four seconds. CPU per update includes drain. All times are µs. The last column counts individual trials above 300K/s with server CPU under 4.5 µs and scheduled p99 under 500 µs.

| Mode | Server | Window | k/s | Server CPU | Kernel | Client CPU | Extra | Busiest sender | Dispatch p99 | Reply p99 | Scheduled p99 | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | Rill | 16 | 229.212 | 7.37 | 6.69 | 8.19 | 0.000 | 94.9% | 1455200 | 135 | 1455200 | 0/3 |
| direct | Rill | 24 | 239.620 | 7.18 | 6.49 | 8.30 | 0.000 | 99.6% | 1233500 | 219 | 1233600 | 0/3 |
| direct | Tokio | 16 | 223.473 | 7.60 | 6.50 | 8.11 | 0.000 | 91.4% | 1586700 | 122 | 1586800 | 0/3 |
| direct | Tokio | 24 | 236.620 | 7.51 | 6.33 | 8.41 | 0.000 | 99.5% | 1311900 | 231 | 1312000 | 0/3 |
| direct | C++ epoll | 16 | 226.227 | 7.21 | 6.75 | 8.74 | 0.000 | 98.3% | 1569000 | 144 | 1569100 | 0/3 |
| direct | C++ epoll | 24 | 259.982 | 6.82 | 6.42 | 7.51 | 0.000 | 99.4% | 821800 | 213 | 821900 | 0/3 |
| direct-loaded | Rill | 16 | 206.870 | 7.31 | 6.56 | 9.16 | 1.027 | 95.3% | 2054900 | 125 | 2054900 | 0/3 |
| direct-loaded | Rill | 24 | 227.751 | 7.17 | 6.44 | 8.74 | 1.028 | 99.7% | 1517000 | 222 | 1517100 | 0/3 |
| direct-loaded | Tokio | 16 | 193.399 | 7.78 | 6.63 | 10.19 | 1.028 | 98.7% | 2494200 | 145 | 2494300 | 0/3 |
| direct-loaded | Tokio | 24 | 232.445 | 7.37 | 6.28 | 8.58 | 1.029 | 99.6% | 1407100 | 214 | 1407200 | 0/3 |
| direct-loaded | C++ epoll | 16 | 201.746 | 7.18 | 6.75 | 9.77 | 1.028 | 98.8% | 2202400 | 140 | 2202500 | 0/3 |
| direct-loaded | C++ epoll | 24 | 226.478 | 6.95 | 6.56 | 8.74 | 1.028 | 99.7% | 1527200 | 227 | 1527300 | 0/3 |
| crossed | Rill | 16 | 228.524 | 7.40 | 6.65 | 8.19 | 0.000 | 94.6% | 1476200 | 135 | 1476300 | 0/3 |
| crossed | Rill | 24 | 232.440 | 7.37 | 6.59 | 8.56 | 0.000 | 99.3% | 1396300 | 229 | 1396400 | 0/3 |
| crossed | Tokio | 16 | 221.919 | 7.67 | 6.52 | 8.77 | 0.000 | 97.8% | 1654500 | 139 | 1654600 | 0/3 |
| crossed | Tokio | 24 | 269.349 | 7.07 | 6.02 | 7.37 | 0.000 | 99.3% | 658400 | 213 | 658500 | 0/3 |
| crossed | C++ epoll | 16 | 224.049 | 7.23 | 6.83 | 8.76 | 0.000 | 98.5% | 1575100 | 141 | 1575200 | 0/3 |
| crossed | C++ epoll | 24 | 231.258 | 7.19 | 6.73 | 8.61 | 0.000 | 99.7% | 1425000 | 229 | 1425100 | 0/3 |
| control | Rill | 16 | 179.992 | 7.36 | 6.65 | 8.63 | 0.000 | 79.0% | 3054 | 137 | 3153 | — |
| control | Rill | 24 | 179.988 | 7.31 | 6.54 | 8.48 | 0.000 | 76.8% | 2483 | 252 | 2667 | — |
| control-loaded | Rill | 16 | 179.992 | 7.28 | 6.56 | 9.59 | 1.025 | 86.5% | 11750 | 133 | 11825 | — |
| control-loaded | Rill | 24 | 179.988 | 7.28 | 6.54 | 9.62 | 1.027 | 87.2% | 9323 | 263 | 9475 | — |

## Overlap versus full drain

Strict wins for the 24-position window in the same round. Rate can differ by a few replies near the ceiling. The final columns give median client voluntary switches per thousand replies and minimum divided by maximum active session progress for each window.

| Mode | Server | Higher rate | Less server CPU | Less client CPU | Lower dispatch p99 | Lower reply p99 | Lower scheduled p99 | Switches 16 | Switches 24 | Progress 16 | Progress 24 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | Rill | 3 | 3 | 2 | 3 | 0 | 3 | 36.5 | 1.6 | 97.4% | 98.1% |
| direct | Tokio | 3 | 2 | 1 | 3 | 0 | 3 | 70.3 | 0.4 | 98.1% | 99.0% |
| direct | C++ epoll | 3 | 3 | 2 | 3 | 0 | 3 | 6.6 | 0.4 | 99.4% | 98.1% |
| direct-loaded | Rill | 3 | 3 | 3 | 3 | 0 | 3 | 38.5 | 0.5 | 96.8% | 98.7% |
| direct-loaded | Tokio | 3 | 3 | 3 | 3 | 0 | 3 | 8.6 | 0.6 | 96.8% | 98.4% |
| direct-loaded | C++ epoll | 2 | 3 | 2 | 2 | 0 | 2 | 5.4 | 0.7 | 97.4% | 98.7% |
| crossed | Rill | 1 | 1 | 1 | 1 | 0 | 1 | 39.0 | 0.6 | 97.4% | 99.4% |
| crossed | Tokio | 3 | 3 | 2 | 3 | 0 | 3 | 12.3 | 0.5 | 98.7% | 98.7% |
| crossed | C++ epoll | 2 | 2 | 2 | 2 | 0 | 2 | 5.7 | 0.4 | 97.7% | 98.7% |
| control | Rill | 0 | 2 | 2 | 3 | 0 | 2 | 79.6 | 58.9 | 98.9% | 98.9% |
| control-loaded | Rill | 0 | 0 | 1 | 2 | 0 | 2 | 73.9 | 54.1 | 98.9% | 97.8% |

## Separate diagnostics on Rill

Totals across two probe trials. The sender sampled per-thread context switches around each reply. The server counted private level-triggered epoll events, work and managed allocations. Each trial also measured a deliberate allocation outside the timed interval. Both probes change timing.

| Mode | Window | Updates | Switched reads | First | Later | Waits/1K | Events/wait | Repeats | Would block | Allocated B | GC 0/1/2 | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | 16 | 2520000 | 0.81% | 86 | 20329 | 570.0 | 1.75 | 0 | 0 | 0 | 0/0/0 | 8240 |
| direct | 24 | 2520000 | 0.03% | 2 | 721 | 642.0 | 1.56 | 0 | 0 | 0 | 0/0/0 | 8240 |
| crossed | 16 | 2520000 | 0.26% | 127 | 6521 | 680.1 | 1.47 | 0 | 0 | 0 | 0/0/0 | 8240 |
| crossed | 24 | 2520000 | 0.04% | 3 | 933 | 596.4 | 1.68 | 0 | 0 | 0 | 0/0/0 | 8240 |
| control | 16 | 1440000 | 0.42% | 56 | 6032 | 699.4 | 1.43 | 0 | 0 | 0 | 0/0/0 | 8240 |
| control | 24 | 1440000 | 0.05% | 2 | 668 | 661.0 | 1.51 | 0 | 0 | 0 | 0/0/0 | 8240 |
