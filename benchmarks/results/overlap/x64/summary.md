# Overlapping WebSocket replies on separate CPUs

[Source](https://github.com/davidfowl/rill/commit/178e12b8ef8758a33ced38c0eb619f138e5354bc) · [Host and binaries](manifest.txt) · [All trials](pressure.csv) · [Senders](lanes.csv) · [Waits](replies.csv) · [Poll and allocation controls](poll.csv)

Two senders, two workers and four distinct logical CPUs under SCHED_OTHER. Each trial verified all replies through drain, progression on 4,092 active connections and four idle expirations. Direct pairs the first sender with the first worker CPU in the manifest. Crossed swaps the two worker CPUs. Loaded spends at least 1 µs extra sender CPU per new update. Control lowers the offer to 180K/s.

## Optimized runs

Medians of three fresh processes. Window 16 checks all replies before the next send. Window 24 leaves eight positions in flight. Each refill after the first has 16 positions. All verification stays FIFO. Rates count replies verified within four seconds. CPU per update includes drain. All times are µs. The last column counts individual trials above 300K/s with server CPU under 4.5 µs and scheduled p99 under 500 µs.

| Mode | Server | Window | k/s | Server CPU | Kernel | Client CPU | Extra | Busiest sender | Dispatch p99 | Reply p99 | Scheduled p99 | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | Rill | 16 | 146.727 | 11.60 | 10.39 | 12.68 | 0.000 | 98.4% | 4433700 | 201 | 4433800 | 0/3 |
| direct | Rill | 24 | 156.741 | 11.38 | 10.10 | 12.60 | 0.000 | 99.2% | 4106300 | 356 | 4106600 | 0/3 |
| direct | Tokio | 16 | 145.566 | 12.21 | 10.21 | 13.30 | 0.000 | 92.3% | 4762700 | 204 | 4762800 | 0/3 |
| direct | Tokio | 24 | 155.264 | 11.81 | 9.87 | 12.53 | 0.000 | 99.4% | 3961900 | 324 | 3962100 | 0/3 |
| direct | C++ epoll | 16 | 165.286 | 11.05 | 10.28 | 12.23 | 0.000 | 98.9% | 3772900 | 187 | 3773000 | 0/3 |
| direct | C++ epoll | 24 | 158.877 | 11.01 | 10.19 | 12.29 | 0.000 | 98.9% | 3797200 | 306 | 3797400 | 0/3 |
| direct-loaded | Rill | 16 | 125.408 | 11.37 | 10.13 | 13.57 | 1.036 | 95.8% | 5149200 | 468 | 5149300 | 0/3 |
| direct-loaded | Rill | 24 | 149.076 | 11.19 | 9.94 | 13.23 | 1.033 | 99.1% | 4369600 | 309 | 4369800 | 0/3 |
| direct-loaded | Tokio | 16 | 134.417 | 12.40 | 10.45 | 13.99 | 1.034 | 92.5% | 5513500 | 192 | 5513500 | 0/3 |
| direct-loaded | Tokio | 24 | 140.391 | 11.90 | 9.90 | 13.60 | 1.046 | 98.8% | 4813700 | 359 | 4813900 | 0/3 |
| direct-loaded | C++ epoll | 16 | 154.197 | 10.74 | 9.96 | 12.70 | 1.029 | 98.0% | 4112800 | 176 | 4112900 | 0/3 |
| direct-loaded | C++ epoll | 24 | 159.923 | 10.44 | 9.73 | 12.33 | 1.037 | 99.3% | 3832300 | 297 | 3832500 | 0/3 |
| crossed | Rill | 16 | 142.493 | 12.22 | 10.87 | 13.05 | 0.000 | 94.5% | 4714100 | 193 | 4714200 | 0/3 |
| crossed | Rill | 24 | 155.408 | 11.62 | 10.40 | 12.58 | 0.000 | 99.2% | 4050300 | 360 | 4050600 | 0/3 |
| crossed | Tokio | 16 | 134.314 | 13.15 | 11.27 | 13.25 | 0.000 | 88.5% | 5260500 | 191 | 5260600 | 0/3 |
| crossed | Tokio | 24 | 168.599 | 11.59 | 9.90 | 11.73 | 0.000 | 98.9% | 3490500 | 349 | 3490700 | 0/3 |
| crossed | C++ epoll | 16 | 155.388 | 11.26 | 10.48 | 12.36 | 0.000 | 96.7% | 4039100 | 186 | 4039200 | 0/3 |
| crossed | C++ epoll | 24 | 163.249 | 11.02 | 10.32 | 12.10 | 0.000 | 98.4% | 3690400 | 310 | 3690600 | 0/3 |
| control | Rill | 16 | 157.550 | 11.36 | 10.10 | 12.40 | 0.000 | 98.8% | 544500 | 188 | 544600 | — |
| control | Rill | 24 | 166.286 | 11.00 | 9.90 | 11.91 | 0.000 | 98.9% | 331600 | 284 | 331800 | — |
| control-loaded | Rill | 16 | 149.006 | 11.13 | 9.99 | 13.10 | 1.044 | 98.0% | 806600 | 180 | 806700 | — |
| control-loaded | Rill | 24 | 150.021 | 11.17 | 9.99 | 13.16 | 1.035 | 98.5% | 785800 | 353 | 786000 | — |

## Overlap versus full drain

Strict wins for the 24-position window in the same round. Rate can differ by a few replies near the ceiling. The final columns give median client voluntary switches per thousand replies and minimum divided by maximum active session progress for each window.

| Mode | Server | Higher rate | Less server CPU | Less client CPU | Lower dispatch p99 | Lower reply p99 | Lower scheduled p99 | Switches 16 | Switches 24 | Progress 16 | Progress 24 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | Rill | 3 | 2 | 3 | 2 | 1 | 2 | 5.4 | 1.1 | 97.4% | 96.8% |
| direct | Tokio | 3 | 3 | 3 | 3 | 1 | 3 | 39.5 | 0.8 | 98.7% | 95.6% |
| direct | C++ epoll | 1 | 1 | 0 | 0 | 0 | 0 | 2.7 | 0.6 | 97.4% | 98.1% |
| direct-loaded | Rill | 2 | 2 | 2 | 2 | 2 | 2 | 7.3 | 0.8 | 96.8% | 99.0% |
| direct-loaded | Tokio | 2 | 3 | 3 | 3 | 1 | 3 | 68.3 | 1.0 | 96.2% | 98.4% |
| direct-loaded | C++ epoll | 2 | 3 | 2 | 2 | 0 | 2 | 3.4 | 0.8 | 98.1% | 98.1% |
| crossed | Rill | 2 | 3 | 3 | 2 | 0 | 2 | 49.7 | 2.1 | 97.4% | 95.2% |
| crossed | Tokio | 3 | 3 | 3 | 3 | 1 | 3 | 104.4 | 2.3 | 98.7% | 96.8% |
| crossed | C++ epoll | 3 | 3 | 3 | 3 | 0 | 3 | 20.8 | 1.5 | 97.4% | 98.1% |
| control | Rill | 3 | 3 | 2 | 3 | 0 | 3 | 6.3 | 0.6 | 95.6% | 98.9% |
| control-loaded | Rill | 2 | 2 | 2 | 2 | 0 | 2 | 6.8 | 1.0 | 97.8% | 98.3% |

## Separate diagnostics on Rill

Totals across two probe trials. The sender sampled per-thread context switches around each reply. The server counted private level-triggered epoll events, work and managed allocations. Each trial also measured a deliberate allocation outside the timed interval. Both probes change timing.

| Mode | Window | Updates | Switched reads | First | Later | Waits/1K | Events/wait | Repeats | Would block | Allocated B | GC 0/1/2 | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| direct | 16 | 2520000 | 0.19% | 335 | 4577 | 675.3 | 1.48 | 0 | 0 | 0 | 0/0/0 | 8240 |
| direct | 24 | 2520000 | 0.21% | 26 | 5347 | 657.0 | 1.52 | 1 | 0 | 0 | 0/0/0 | 8240 |
| crossed | 16 | 2520000 | 2.41% | 484 | 60183 | 533.3 | 1.88 | 0 | 0 | 0 | 0/0/0 | 8240 |
| crossed | 24 | 2520000 | 0.17% | 11 | 4207 | 575.0 | 1.74 | 0 | 0 | 0 | 0/0/0 | 8240 |
| control | 16 | 1440000 | 0.37% | 866 | 4419 | 710.5 | 1.41 | 0 | 0 | 0 | 0/0/0 | 8240 |
| control | 24 | 1440000 | 0.07% | 8 | 1003 | 712.8 | 1.40 | 0 | 0 | 0 | 0/0/0 | 8240 |
