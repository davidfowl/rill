# Private epoll and short TCP reads

Source `45e5f1d2f899796c6af27802fcd7debd154e3cb7`. The [blind level control](blind/summary.md) met all variation limits in 0/8 pairs. 16/16 runs verified at least 99% by cutoff.
**Calibration failed. Use this run for diagnosis only.**

Medians of three trials with four pinned worker and client pairs on Linux loopback. Each process warms for two seconds. Verified rates count replies checked by the four-second cutoff. CPU and scheduled latency include the drain. The loaded client spends at least one extra microsecond of thread CPU per update. Busy is the busiest sender’s CPU fraction. Late counts replies at least 500 µs after the intended arrival. Met requires over 300K/s, under 4.5 µs of server CPU per update and scheduled p99 below 500 µs.

## 150K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 149.990 | 3.92 | 3.02 | 7.19 | 27.0 | 397 | 363 | 761 | 561–2908 | 2.1438 | — |
| Rill edge | Ordinary | 149.989 | 4.00 | 3.28 | 6.99 | 26.0 | 317 | 321 | 582 | 548–962 | 1.4233 | — |
| Rill short linked | Ordinary | 149.993 | 3.82 | 3.10 | 7.15 | 26.8 | 440 | 347 | 862 | 523–2075 | 2.4225 | — |
| Rill short prefix | Ordinary | 149.992 | 3.93 | 3.17 | 7.45 | 28.0 | 617 | 373 | 971 | 868–1301 | 2.6848 | — |
| Tokio | Ordinary | 149.989 | 5.07 | 3.47 | 7.81 | 29.1 | 523 | 407 | 910 | 789–1254 | 2.3945 | — |
| C++ epoll | Ordinary | 149.993 | 3.88 | 3.37 | 7.36 | 27.7 | 372 | 338 | 679 | 490–1345 | 1.8083 | — |
| Rill level | Loaded | 149.989 | 4.15 | 3.35 | 8.93 | 33.4 | 717 | 405 | 1083 | 898–1614 | 2.8980 | — |
| Rill edge | Loaded | 149.993 | 4.35 | 3.47 | 8.72 | 33.5 | 309 | 275 | 538 | 536–736 | 1.2202 | — |
| Rill short linked | Loaded | 149.989 | 4.05 | 3.37 | 8.77 | 33.0 | 312 | 276 | 542 | 484–775 | 1.2265 | — |
| Rill short prefix | Loaded | 149.989 | 3.80 | 3.03 | 8.31 | 31.4 | 398 | 298 | 660 | 547–818 | 2.0222 | — |
| Tokio | Loaded | 149.989 | 4.73 | 3.22 | 8.76 | 32.7 | 298 | 293 | 559 | 493–1861 | 1.3330 | — |
| C++ epoll | Loaded | 149.990 | 4.03 | 3.47 | 8.78 | 33.1 | 543 | 356 | 895 | 697–921 | 2.7177 | — |

## 315K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 314.988 | 3.80 | 3.16 | 6.46 | 51.1 | 4731 | 207 | 4878 | 1713–21374 | 5.1181 | 0 |
| Rill edge | Ordinary | 314.984 | 4.32 | 3.52 | 7.14 | 56.1 | 616 | 197 | 755 | 451–1343 | 1.8162 | 1 |
| Rill short linked | Ordinary | 314.972 | 4.15 | 3.50 | 6.89 | 54.2 | 2505 | 223 | 2657 | 407–11765 | 5.6590 | 1 |
| Rill short prefix | Ordinary | 314.984 | 4.30 | 3.63 | 7.44 | 58.6 | 5328 | 229 | 5463 | 2737–16258 | 12.1614 | 0 |
| Tokio | Ordinary | 314.980 | 4.71 | 3.45 | 6.80 | 54.0 | 6611 | 235 | 6770 | 5726–260000 | 17.4333 | 0 |
| C++ epoll | Ordinary | 314.984 | 3.86 | 3.41 | 6.84 | 54.2 | 1643 | 202 | 1839 | 778–10124 | 5.1141 | 0 |
| Rill level | Loaded | 314.984 | 3.99 | 3.34 | 7.49 | 60.8 | 9152 | 225 | 9274 | 2380–85272 | 14.0779 | 0 |
| Rill edge | Loaded | 314.936 | 4.38 | 3.69 | 7.73 | 60.8 | 11393 | 212 | 11535 | 704–48994 | 22.4293 | 0 |
| Rill short linked | Loaded | 314.984 | 4.03 | 3.31 | 7.60 | 60.1 | 11468 | 229 | 11638 | 6695–11872 | 24.6825 | 0 |
| Rill short prefix | Loaded | 314.982 | 3.87 | 3.25 | 7.63 | 60.2 | 8132 | 211 | 8287 | 2870–12630 | 10.3936 | 0 |
| Tokio | Loaded | 314.980 | 4.78 | 3.40 | 7.58 | 59.7 | 9483 | 210 | 9631 | 8896–32356 | 22.3729 | 0 |
| C++ epoll | Loaded | 314.984 | 3.94 | 3.51 | 7.91 | 62.1 | 2201 | 204 | 2354 | 1402–20646 | 4.5579 | 0 |

Across all four client conditions the short-read prefix used less server CPU per update than level in 3/12 matched runs, less than edge with full drains in 8/12 and less than short reads with the linked queue in 4/12. Compare within a round and condition.

At 315K/s, 6301328 of 6697464 late replies were already late at dispatch across all six profiles and both client loads. At the observed CPU cost the ordinary Rill epoll pair would need 3.23 logical CPUs at the offered rate. This extrapolation assumes unchanged costs.

## Ordinary HTTP, Redis GET and idle WebSockets

HTTP serves 1 MiB bodies to eight clients. Redis has 24 clients issuing groups of 16 verified GETs. Idle RSS includes the whole server process with 4,096 upgraded connections and five-minute idle deadlines.

| Server | HTTP Gbit/s | Server µs/body | Client µs/body | HTTP p99 µs | Redis M/s | Server ns/GET | Client ns/GET | Redis batch p99 µs | Idle RSS MiB | Idle PSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | 123.23 | 145.65 | 123.55 | 1284 | 8.005 | 239.2 | 259.6 | 111 | 4.78 | 3.98 |
| Rill edge | 102.32 | 205.34 | 120.06 | 1499 | 7.475 | 263.0 | 271.6 | 125 | 4.81 | 4.00 |
| Rill short linked | 109.52 | 182.66 | 119.09 | 1367 | 6.986 | 275.9 | 295.4 | 115 | 4.69 | 3.89 |
| Rill short prefix | 106.01 | 186.71 | 118.95 | 1441 | 7.077 | 270.3 | 293.4 | 105 | 4.79 | 3.98 |
| Tokio | 104.76 | 202.55 | 113.05 | 1282 | 7.291 | 264.3 | 283.2 | 109 | 8.42 | 7.65 |
| C++ epoll | 102.38 | 211.75 | 114.50 | 1495 | 7.661 | 240.5 | 281.4 | 109 | 5.19 | 4.12 |

## Backlog at 315K/s

Counts sum three runs per row. At cutoff, unsent work is still waiting for dispatch. Outstanding work has been dispatched and awaits verification. Misses include the drain. A sender can be late while waiting for a previous reply to release a credit. CPU demand estimates the cores needed at 315K/s from median combined server and client CPU per update. Each run has four shared logical CPUs.

| Server | Client | CPU demand | Unsent | Outstanding | Late at dispatch | Newly late after dispatch | All late |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 3.23 | 68 | 101 | 152067 | 27635 | 179702 |
| Rill edge | Ordinary | 3.63 | 74 | 119 | 43147 | 18319 | 61466 |
| Rill short linked | Ordinary | 3.48 | 3807 | 141 | 391938 | 36361 | 428299 |
| Rill short prefix | Ordinary | 3.71 | 82 | 110 | 328839 | 48241 | 377080 |
| Tokio | Ordinary | 3.62 | 78144 | 150 | 1550206 | 29018 | 1579224 |
| C++ epoll | Ordinary | 3.37 | 80 | 113 | 124295 | 27607 | 151902 |
| Rill level | Loaded | 3.62 | 90 | 101 | 665688 | 27791 | 693479 |
| Rill edge | Loaded | 3.81 | 2554 | 130 | 589686 | 37051 | 626737 |
| Rill short linked | Loaded | 3.67 | 85 | 90 | 776803 | 39272 | 816075 |
| Rill short prefix | Loaded | 3.62 | 352 | 137 | 454360 | 28773 | 483133 |
| Tokio | Loaded | 3.89 | 1108 | 137 | 818299 | 52066 | 870365 |
| C++ epoll | Loaded | 3.73 | 134 | 89 | 406000 | 24002 | 430002 |

## Separate counter windows

The client checks state and drains every reply before the final sample. Worker counters span the 1,260,000 verified updates per trial. A poll counts a visit to the private epoll driver. Would-block includes read and write attempts. Rates per thousand are medians of three trials. Allocation and GC columns sum all three server process intervals. Each positive allocation control had to detect at least 4,096 bytes.

| Server | Polls/1K | Events/1K | Repeats/1K | Would-block/1K | Allocated B | Gen 0/1/2 | Pause ticks | Min control B |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | 62.793 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill edge | 62.882 | 1000.000 | 0.000 | 1000.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill short linked | 62.776 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill short prefix | 62.756 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |
