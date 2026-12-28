# Private epoll and short TCP reads

Source `45e5f1d2f899796c6af27802fcd7debd154e3cb7`. The [blind level control](blind/summary.md) met all variation limits in 0/8 pairs. 4/16 runs verified at least 99% by cutoff.
**Calibration failed. Use this run for diagnosis only.**

Medians of three trials with four pinned worker and client pairs on Linux loopback. Each process warms for two seconds. Verified rates count replies checked by the four-second cutoff. CPU and scheduled latency include the drain. The loaded client spends at least one extra microsecond of thread CPU per update. Busy is the busiest sender’s CPU fraction. Late counts replies at least 500 µs after the intended arrival. Met requires over 300K/s, under 4.5 µs of server CPU per update and scheduled p99 below 500 µs.

## 150K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 149.989 | 6.33 | 5.58 | 8.76 | 33.0 | 136 | 224 | 348 | 343–367 | 0.2590 | — |
| Rill edge | Ordinary | 149.989 | 6.57 | 5.63 | 7.84 | 29.5 | 143 | 228 | 367 | 331–371 | 0.3458 | — |
| Rill short linked | Ordinary | 149.989 | 6.28 | 5.42 | 8.90 | 33.3 | 137 | 224 | 344 | 342–359 | 0.2413 | — |
| Rill short prefix | Ordinary | 149.989 | 6.22 | 5.45 | 7.74 | 28.9 | 134 | 215 | 337 | 331–349 | 0.2277 | — |
| Tokio | Ordinary | 149.989 | 6.67 | 5.43 | 9.55 | 35.8 | 145 | 247 | 369 | 347–382 | 0.2620 | — |
| C++ epoll | Ordinary | 149.989 | 6.02 | 5.63 | 8.95 | 33.4 | 134 | 222 | 342 | 332–361 | 0.2588 | — |
| Rill level | Loaded | 149.989 | 6.12 | 5.35 | 8.42 | 31.7 | 152 | 206 | 352 | 345–415 | 0.2955 | — |
| Rill edge | Loaded | 149.989 | 6.37 | 5.48 | 10.27 | 38.6 | 154 | 232 | 371 | 344–398 | 0.4012 | — |
| Rill short linked | Loaded | 149.989 | 6.08 | 5.32 | 8.36 | 31.3 | 147 | 210 | 351 | 336–390 | 0.2940 | — |
| Rill short prefix | Loaded | 149.989 | 6.10 | 5.35 | 8.39 | 31.4 | 152 | 208 | 353 | 344–412 | 0.2982 | — |
| Tokio | Loaded | 149.989 | 6.72 | 5.38 | 9.10 | 34.2 | 154 | 226 | 367 | 342–419 | 0.5535 | — |
| C++ epoll | Loaded | 149.989 | 5.82 | 5.48 | 10.13 | 38.1 | 152 | 223 | 360 | 359–400 | 0.2972 | — |

## 315K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 279.639 | 6.12 | 5.36 | 8.10 | 56.9 | 505200 | 226 | 505400 | 472800–618400 | 99.9975 | 0 |
| Rill edge | Ordinary | 279.113 | 6.32 | 5.50 | 8.06 | 56.0 | 504100 | 223 | 504200 | 176700–588600 | 99.9962 | 0 |
| Rill short linked | Ordinary | 307.096 | 6.06 | 5.31 | 6.90 | 53.2 | 103500 | 209 | 103600 | 98792–321900 | 99.9982 | 0 |
| Rill short prefix | Ordinary | 306.365 | 6.03 | 5.33 | 6.95 | 53.5 | 109500 | 209 | 109700 | 8433–459200 | 99.9968 | 0 |
| Tokio | Ordinary | 294.472 | 6.33 | 5.29 | 7.03 | 52.2 | 281100 | 219 | 281300 | 49166–676000 | 99.9975 | 0 |
| C++ epoll | Ordinary | 314.696 | 5.83 | 5.46 | 6.74 | 53.1 | 19919 | 202 | 20069 | 8389–41681 | 95.0292 | 0 |
| Rill level | Loaded | 281.908 | 6.14 | 5.44 | 7.91 | 56.2 | 459000 | 207 | 459100 | 307900–485400 | 99.9975 | 0 |
| Rill edge | Loaded | 254.847 | 6.29 | 5.49 | 9.29 | 59.7 | 925300 | 230 | 925400 | 356400–1039200 | 99.9976 | 0 |
| Rill short linked | Loaded | 284.865 | 6.03 | 5.32 | 7.87 | 56.1 | 413400 | 206 | 413600 | 266600–427600 | 99.9975 | 0 |
| Rill short prefix | Loaded | 281.053 | 6.06 | 5.34 | 8.03 | 56.7 | 468500 | 211 | 468700 | 345400–949300 | 99.9987 | 0 |
| Tokio | Loaded | 251.578 | 6.24 | 5.25 | 9.46 | 59.5 | 997000 | 232 | 997200 | 800200–1019900 | 99.9979 | 0 |
| C++ epoll | Loaded | 290.604 | 5.83 | 5.42 | 7.83 | 57.4 | 327000 | 201 | 327200 | 217700–993500 | 99.9975 | 0 |

Across all four client conditions the short-read prefix used less server CPU per update than level in 12/12 matched runs, less than edge with full drains in 12/12 and less than short reads with the linked queue in 6/12. Compare within a round and condition.

At 315K/s, 43242457 of 43285536 late replies were already late at dispatch across all six profiles and both client loads. At the observed CPU cost the ordinary Rill epoll pair would need 4.48 logical CPUs at the offered rate. This extrapolation assumes unchanged costs.

## Ordinary HTTP, Redis GET and idle WebSockets

HTTP serves 1 MiB bodies to eight clients. Redis has 24 clients issuing groups of 16 verified GETs. Idle RSS includes the whole server process with 4,096 upgraded connections and five-minute idle deadlines.

| Server | HTTP Gbit/s | Server µs/body | Client µs/body | HTTP p99 µs | Redis M/s | Server ns/GET | Client ns/GET | Redis batch p99 µs | Idle RSS MiB | Idle PSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | 96.63 | 173.38 | 172.22 | 1630 | 3.014 | 618.6 | 703.8 | 751 | 5.72 | 4.18 |
| Rill edge | 95.26 | 175.66 | 174.23 | 1669 | 3.054 | 630.3 | 673.2 | 639 | 5.72 | 4.18 |
| Rill short linked | 96.39 | 173.16 | 171.64 | 1639 | 3.073 | 610.7 | 684.4 | 715 | 5.72 | 4.18 |
| Rill short prefix | 96.27 | 173.15 | 173.25 | 1644 | 3.094 | 607.3 | 676.9 | 643 | 5.72 | 4.18 |
| Tokio | 95.86 | 174.99 | 172.88 | 1653 | 3.052 | 611.8 | 691.6 | 817 | 9.13 | 7.60 |
| C++ epoll | 97.26 | 170.74 | 171.52 | 1607 | 3.061 | 597.0 | 702.6 | 733 | 6.78 | 4.09 |

## Backlog at 315K/s

Counts sum three runs per row. At cutoff, unsent work is still waiting for dispatch. Outstanding work has been dispatched and awaits verification. Misses include the drain. A sender can be late while waiting for a previous reply to release a credit. CPU demand estimates the cores needed at 315K/s from median combined server and client CPU per update. Each run has four shared logical CPUs.

| Server | Client | CPU demand | Unsent | Outstanding | Late at dispatch | Newly late after dispatch | All late |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 4.48 | 446896 | 128 | 3779392 | 512 | 3779904 |
| Rill edge | Ordinary | 4.49 | 362803 | 132 | 3779344 | 493 | 3779837 |
| Rill short linked | Ordinary | 4.08 | 157027 | 131 | 3779613 | 332 | 3779945 |
| Rill short prefix | Ordinary | 4.09 | 166486 | 156 | 2797444 | 12428 | 2809872 |
| Tokio | Ordinary | 4.22 | 282510 | 170 | 3779536 | 384 | 3779920 |
| C++ epoll | Ordinary | 3.98 | 7992 | 120 | 2648818 | 27657 | 2676475 |
| Rill level | Loaded | 4.43 | 361066 | 118 | 3779692 | 239 | 3779931 |
| Rill edge | Loaded | 4.91 | 607778 | 121 | 3779667 | 271 | 3779938 |
| Rill short linked | Loaded | 4.38 | 322827 | 137 | 3779642 | 246 | 3779888 |
| Rill short prefix | Loaded | 4.45 | 482814 | 121 | 3779830 | 122 | 3779952 |
| Tokio | Loaded | 4.98 | 724936 | 162 | 3779784 | 158 | 3779942 |
| C++ epoll | Loaded | 4.30 | 411477 | 116 | 3779695 | 237 | 3779932 |

## Separate counter windows

The client checks state and drains every reply before the final sample. Worker counters span the 1,260,000 verified updates per trial. A poll counts a visit to the private epoll driver. Would-block includes read and write attempts. Rates per thousand are medians of three trials. Allocation and GC columns sum all three server process intervals. Each positive allocation control had to detect at least 4,096 bytes.

| Server | Polls/1K | Events/1K | Repeats/1K | Would-block/1K | Allocated B | Gen 0/1/2 | Pause ticks | Min control B |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | 62.911 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill edge | 62.877 | 1000.000 | 0.000 | 1000.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill short linked | 62.890 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill short prefix | 62.853 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |

## Linux CPU samples

A separate six-second trial per profile requested 997 samples/s for four seconds on both processes. Percentages use all on-CPU samples for the named process, including unknowns. A syscall on a kernel stack can include TCP processing or wakeups. Unknown means the execution domain could not be identified. A known user mapping can lack a symbol name. Off-CPU waits are outside the sample. See the [sample counts](cpu.csv) and [top instruction symbols](leaves.csv).

| Server | Side | Samples | Kernel send % | Kernel receive % | Kernel epoll % | Other kernel % | User % | Unknown % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | server | 6615 | 58.84 | 11.34 | 10.67 | 7.07 | 12.08 | 0.00 |
| Rill level | client | 8956 | 64.77 | 8.90 | 0.00 | 9.19 | 17.14 | 0.00 |
| Rill edge | server | 6264 | 56.90 | 13.51 | 7.65 | 7.77 | 14.18 | 0.00 |
| Rill edge | client | 9280 | 67.66 | 8.29 | 0.00 | 9.02 | 15.03 | 0.00 |
| Rill short linked | server | 6767 | 60.26 | 12.25 | 6.92 | 6.87 | 13.70 | 0.00 |
| Rill short linked | client | 8818 | 59.91 | 9.78 | 0.00 | 11.41 | 18.90 | 0.00 |
| Rill short prefix | server | 6193 | 60.55 | 12.14 | 8.43 | 7.09 | 11.79 | 0.00 |
| Rill short prefix | client | 9407 | 66.97 | 8.70 | 0.00 | 9.01 | 15.32 | 0.00 |
| Tokio | server | 6958 | 58.08 | 10.51 | 6.77 | 6.54 | 18.11 | 0.00 |
| Tokio | client | 8576 | 57.25 | 11.61 | 0.00 | 11.99 | 19.15 | 0.00 |
| C++ epoll | server | 6096 | 65.11 | 12.27 | 8.40 | 6.99 | 7.23 | 0.00 |
| C++ epoll | client | 9487 | 66.15 | 8.57 | 0.00 | 9.63 | 15.64 | 0.00 |
