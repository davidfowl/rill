# Overlapping WebSocket replies on separate CPUs

[Source](https://github.com/davidfowl/rill/commit/178e12b8ef8758a33ced38c0eb619f138e5354bc) · [Host and binaries](manifest.txt) · [All trials](pressure.csv) · [Senders](lanes.csv) · [Waits](replies.csv) · [Poll and allocation controls](poll.csv)

Two senders, two workers and four distinct logical CPUs under SCHED_OTHER. Each trial verified all replies through drain, progression on 4,092 active connections and four idle expirations. Direct pairs the first sender with the first worker CPU in the manifest. Crossed swaps the two worker CPUs. Loaded spends at least 1 µs extra sender CPU per new update. Control lowers the offer to 180K/s.

## Optimized runs

Medians of three fresh processes. Window 16 checks all replies before the next send. Window 24 leaves eight positions in flight. Each refill after the first has 16 positions. All verification stays FIFO. Rates count replies verified within four seconds. CPU per update includes drain. All times are µs. The last column counts individual trials above 300K/s with server CPU under 4.5 µs and scheduled p99 under 500 µs.

| Mode | Server | Window | k/s | Server CPU | Kernel | Client CPU | Extra | Busiest sender | Dispatch p99 | Reply p99 | Scheduled p99 | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | Rill | 16 | 289.706 | 4.68 | 3.88 | 5.99 | 0.000 | 88.4% | 318600 | 179 | 318700 | 0/3 |
| direct | Rill | 24 | 308.199 | 4.83 | 3.94 | 5.84 | 0.000 | 91.7% | 150800 | 272 | 150900 | 0/3 |
| direct | Tokio | 16 | 274.592 | 5.66 | 4.21 | 6.34 | 0.000 | 87.9% | 544900 | 175 | 545000 | 0/3 |
| direct | Tokio | 24 | 314.928 | 5.33 | 4.13 | 5.66 | 0.000 | 89.1% | 100100 | 254 | 100200 | 0/3 |
| direct | C++ epoll | 16 | 250.631 | 4.97 | 4.50 | 7.32 | 0.000 | 89.9% | 1108400 | 182 | 1108500 | 0/3 |
| direct | C++ epoll | 24 | 307.171 | 4.87 | 4.41 | 5.99 | 0.000 | 93.8% | 107400 | 263 | 107500 | 0/3 |
| direct-loaded | Rill | 16 | 212.964 | 5.58 | 4.81 | 8.16 | 1.066 | 87.5% | 1863500 | 188 | 1863500 | 0/3 |
| direct-loaded | Rill | 24 | 242.487 | 4.98 | 4.22 | 7.99 | 1.054 | 97.4% | 1169000 | 306 | 1169100 | 0/3 |
| direct-loaded | Tokio | 16 | 217.052 | 6.10 | 4.52 | 7.90 | 1.052 | 89.9% | 1627600 | 164 | 1627700 | 0/3 |
| direct-loaded | Tokio | 24 | 259.438 | 5.46 | 4.05 | 7.44 | 1.054 | 97.1% | 808400 | 268 | 808500 | 0/3 |
| direct-loaded | C++ epoll | 16 | 214.877 | 5.64 | 5.20 | 8.45 | 1.066 | 88.5% | 1927200 | 183 | 1927200 | 0/3 |
| direct-loaded | C++ epoll | 24 | 248.365 | 4.97 | 4.49 | 7.71 | 1.059 | 97.2% | 1028100 | 295 | 1028100 | 0/3 |
| crossed | Rill | 16 | 246.990 | 5.28 | 4.38 | 7.49 | 0.000 | 88.0% | 1127000 | 188 | 1127100 | 0/3 |
| crossed | Rill | 24 | 292.718 | 4.91 | 4.22 | 6.28 | 0.000 | 93.8% | 365200 | 289 | 365300 | 0/3 |
| crossed | Tokio | 16 | 272.502 | 5.84 | 4.33 | 6.00 | 0.000 | 83.8% | 695700 | 180 | 695700 | 0/3 |
| crossed | Tokio | 24 | 298.524 | 5.33 | 3.98 | 6.02 | 0.000 | 90.7% | 233800 | 287 | 233900 | 0/3 |
| crossed | C++ epoll | 16 | 223.210 | 5.37 | 4.83 | 8.09 | 0.000 | 90.9% | 1651800 | 190 | 1651800 | 0/3 |
| crossed | C++ epoll | 24 | 271.203 | 5.04 | 4.56 | 6.98 | 0.000 | 95.5% | 598300 | 283 | 598400 | 0/3 |
| control | Rill | 16 | 179.716 | 5.81 | 5.00 | 8.35 | 0.000 | 76.8% | 21351 | 186 | 21440 | — |
| control | Rill | 24 | 179.988 | 5.01 | 4.22 | 7.93 | 0.000 | 71.6% | 5090 | 339 | 5281 | — |
| control-loaded | Rill | 16 | 179.992 | 5.53 | 4.75 | 9.37 | 1.065 | 83.8% | 50875 | 196 | 50966 | — |
| control-loaded | Rill | 24 | 179.984 | 5.11 | 4.36 | 9.13 | 1.068 | 82.7% | 21063 | 354 | 21255 | — |

## Overlap versus full drain

Strict wins for the 24-position window in the same round. Rate can differ by a few replies near the ceiling. The final columns give median client voluntary switches per thousand replies and minimum divided by maximum active session progress for each window.

| Mode | Server | Higher rate | Less server CPU | Less client CPU | Lower dispatch p99 | Lower reply p99 | Lower scheduled p99 | Switches 16 | Switches 24 | Progress 16 | Progress 24 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | Rill | 3 | 2 | 1 | 3 | 0 | 3 | 68.4 | 33.8 | 93.1% | 94.9% |
| direct | Tokio | 3 | 3 | 3 | 3 | 0 | 3 | 65.6 | 44.4 | 96.8% | 95.6% |
| direct | C++ epoll | 3 | 2 | 3 | 3 | 0 | 3 | 62.4 | 23.2 | 95.6% | 94.9% |
| direct-loaded | Rill | 3 | 3 | 1 | 3 | 0 | 3 | 96.8 | 4.8 | 98.7% | 94.9% |
| direct-loaded | Tokio | 3 | 2 | 2 | 3 | 0 | 3 | 79.3 | 6.1 | 98.1% | 94.3% |
| direct-loaded | C++ epoll | 3 | 3 | 2 | 3 | 0 | 3 | 88.2 | 8.4 | 95.6% | 94.6% |
| crossed | Rill | 3 | 2 | 3 | 3 | 0 | 3 | 70.8 | 24.0 | 91.9% | 91.9% |
| crossed | Tokio | 3 | 3 | 2 | 3 | 0 | 3 | 88.7 | 36.8 | 98.1% | 97.7% |
| crossed | C++ epoll | 3 | 2 | 2 | 3 | 0 | 3 | 51.5 | 18.6 | 99.4% | 89.0% |
| control | Rill | 3 | 3 | 2 | 3 | 0 | 3 | 115.1 | 51.2 | 97.8% | 97.8% |
| control-loaded | Rill | 0 | 2 | 1 | 3 | 0 | 3 | 96.6 | 37.7 | 95.6% | 96.6% |

## Separate diagnostics on Rill

Totals across two probe trials. The sender sampled per-thread context switches around each reply. The server counted private level-triggered epoll events, work and managed allocations. Each trial also measured a deliberate allocation outside the timed interval. Both probes change timing.

| Mode | Window | Updates | Switched reads | First | Later | Waits/1K | Events/wait | Repeats | Would block | Allocated B | GC 0/1/2 | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | 16 | 2520000 | 3.92% | 490 | 98238 | 802.1 | 1.25 | 0 | 0 | 0 | 0/0/0 | 8240 |
| direct | 24 | 2520000 | 1.83% | 54 | 46010 | 643.9 | 1.55 | 0 | 0 | 0 | 0/0/0 | 8240 |
| crossed | 16 | 2520000 | 7.71% | 691 | 193664 | 599.2 | 1.67 | 0 | 0 | 0 | 0/0/0 | 8240 |
| crossed | 24 | 2520000 | 1.53% | 85 | 38460 | 627.8 | 1.59 | 0 | 0 | 0 | 0/0/0 | 8240 |
| control | 16 | 1440000 | 6.78% | 399 | 97242 | 708.0 | 1.41 | 0 | 0 | 0 | 0/0/0 | 8240 |
| control | 24 | 1440000 | 0.54% | 25 | 7772 | 674.9 | 1.48 | 0 | 0 | 0 | 0/0/0 | 8240 |
