# Private epoll and short TCP reads

Source `45e5f1d2f899796c6af27802fcd7debd154e3cb7`. The [blind level control](blind/summary.md) met all variation limits in 0/8 pairs. 12/16 runs verified at least 99% by cutoff.
**Calibration failed. Use this run for diagnosis only.**

Medians of three trials with four pinned worker and client pairs on Linux loopback. Each process warms for two seconds. Verified rates count replies checked by the four-second cutoff. CPU and scheduled latency include the drain. The loaded client spends at least one extra microsecond of thread CPU per update. Busy is the busiest sender’s CPU fraction. Late counts replies at least 500 µs after the intended arrival. Met requires over 300K/s, under 4.5 µs of server CPU per update and scheduled p99 below 500 µs.

## 150K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 149.990 | 5.20 | 4.55 | 7.54 | 28.3 | 157 | 216 | 358 | 351–364 | 0.4493 | — |
| Rill edge | Ordinary | 149.989 | 5.37 | 4.62 | 7.46 | 28.0 | 141 | 217 | 342 | 339–352 | 0.2883 | — |
| Rill short linked | Ordinary | 149.993 | 5.15 | 4.45 | 7.59 | 28.4 | 144 | 212 | 344 | 330–369 | 0.4347 | — |
| Rill short prefix | Ordinary | 149.989 | 5.33 | 4.63 | 7.78 | 29.3 | 287 | 384 | 644 | 329–741 | 1.4262 | — |
| Tokio | Ordinary | 149.989 | 5.93 | 4.50 | 7.45 | 28.3 | 144 | 225 | 354 | 339–381 | 0.4113 | — |
| C++ epoll | Ordinary | 149.989 | 5.15 | 4.65 | 7.39 | 27.5 | 142 | 212 | 338 | 336–344 | 0.3375 | — |
| Rill level | Loaded | 149.989 | 5.17 | 4.55 | 8.71 | 32.7 | 185 | 220 | 408 | 361–419 | 0.6305 | — |
| Rill edge | Loaded | 149.989 | 5.40 | 4.65 | 8.68 | 32.3 | 182 | 221 | 393 | 345–891 | 0.5667 | — |
| Rill short linked | Loaded | 149.989 | 5.02 | 4.42 | 8.53 | 32.0 | 159 | 211 | 354 | 352–779 | 0.3573 | — |
| Rill short prefix | Loaded | 149.989 | 5.03 | 4.37 | 8.58 | 32.2 | 166 | 210 | 359 | 342–392 | 0.4083 | — |
| Tokio | Loaded | 149.989 | 5.78 | 4.43 | 8.44 | 31.6 | 170 | 226 | 386 | 384–406 | 0.5133 | — |
| C++ epoll | Loaded | 149.989 | 5.10 | 4.58 | 8.38 | 31.6 | 178 | 213 | 383 | 356–399 | 0.5882 | — |

## 315K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 306.955 | 5.59 | 4.95 | 7.00 | 54.6 | 105900 | 236 | 106100 | 90813–329900 | 62.0775 | 0 |
| Rill edge | Ordinary | 314.984 | 5.86 | 5.08 | 6.78 | 53.2 | 19982 | 206 | 20136 | 18746–410900 | 86.1433 | 0 |
| Rill short linked | Ordinary | 314.984 | 5.44 | 4.79 | 6.97 | 55.0 | 24162 | 196 | 24313 | 13029–216800 | 24.4234 | 0 |
| Rill short prefix | Ordinary | 314.983 | 5.41 | 4.77 | 7.00 | 54.9 | 15057 | 198 | 15214 | 15085–20788 | 28.4224 | 0 |
| Tokio | Ordinary | 298.146 | 6.21 | 5.06 | 7.14 | 53.1 | 234400 | 224 | 234600 | 74744–294900 | 99.9906 | 0 |
| C++ epoll | Ordinary | 314.668 | 5.39 | 4.91 | 6.92 | 54.8 | 47017 | 203 | 47167 | 11508–181600 | 56.6197 | 0 |
| Rill level | Loaded | 286.955 | 5.66 | 5.02 | 8.21 | 58.9 | 375100 | 212 | 375300 | 222000–618800 | 99.9975 | 0 |
| Rill edge | Loaded | 279.371 | 5.99 | 5.15 | 8.33 | 58.0 | 517600 | 217 | 517700 | 441800–681600 | 99.9987 | 0 |
| Rill short linked | Loaded | 292.199 | 5.57 | 4.89 | 8.07 | 58.9 | 303500 | 206 | 303700 | 247800–506800 | 99.9975 | 0 |
| Rill short prefix | Loaded | 294.668 | 5.52 | 4.85 | 8.03 | 59.1 | 276400 | 203 | 276600 | 263800–373500 | 99.9962 | 0 |
| Tokio | Loaded | 280.920 | 6.13 | 4.94 | 8.09 | 56.7 | 480800 | 218 | 481000 | 316500–641900 | 99.9975 | 0 |
| C++ epoll | Loaded | 289.286 | 5.56 | 5.07 | 8.19 | 59.3 | 344300 | 214 | 344400 | 143300–408200 | 99.9962 | 0 |

Across all four client conditions the short-read prefix used less server CPU per update than level in 9/12 matched runs, less than edge with full drains in 11/12 and less than short reads with the linked queue in 6/12. Compare within a round and condition.

At 315K/s, 37054534 of 37266422 late replies were already late at dispatch across all six profiles and both client loads. At the observed CPU cost the ordinary Rill epoll pair would need 3.96 logical CPUs at the offered rate. This extrapolation assumes unchanged costs.

## Ordinary HTTP, Redis GET and idle WebSockets

HTTP serves 1 MiB bodies to eight clients. Redis has 24 clients issuing groups of 16 verified GETs. Idle RSS includes the whole server process with 4,096 upgraded connections and five-minute idle deadlines.

| Server | HTTP Gbit/s | Server µs/body | Client µs/body | HTTP p99 µs | Redis M/s | Server ns/GET | Client ns/GET | Redis batch p99 µs | Idle RSS MiB | Idle PSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | 68.05 | 239.48 | 252.80 | 1948 | 4.779 | 401.7 | 433.2 | 302 | 6.18 | 4.19 |
| Rill edge | 68.10 | 241.43 | 251.05 | 1952 | 4.685 | 418.9 | 431.6 | 231 | 6.25 | 4.23 |
| Rill short linked | 67.63 | 240.12 | 251.74 | 1961 | 4.802 | 397.7 | 432.7 | 319 | 6.18 | 4.19 |
| Rill short prefix | 67.64 | 240.76 | 251.80 | 1958 | 4.812 | 395.3 | 432.8 | 308 | 6.20 | 4.20 |
| Tokio | 67.29 | 244.07 | 252.35 | 1953 | 4.831 | 394.3 | 432.3 | 319 | 9.68 | 7.71 |
| C++ epoll | 67.62 | 242.48 | 250.92 | 1945 | 4.892 | 385.2 | 431.0 | 340 | 7.26 | 4.11 |

## Backlog at 315K/s

Counts sum three runs per row. At cutoff, unsent work is still waiting for dispatch. Outstanding work has been dispatched and awaits verification. Misses include the drain. A sender can be late while waiting for a previous reply to release a credit. CPU demand estimates the cores needed at 315K/s from median combined server and client CPU per update. Each run has four shared logical CPUs.

| Server | Client | CPU demand | Unsent | Outstanding | Late at dispatch | Newly late after dispatch | All late |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill level | Ordinary | 3.96 | 158642 | 101 | 2695661 | 45814 | 2741475 |
| Rill edge | Ordinary | 3.97 | 117203 | 111 | 3028974 | 32559 | 3061533 |
| Rill short linked | Ordinary | 3.91 | 66337 | 140 | 1731451 | 45299 | 1776750 |
| Rill short prefix | Ordinary | 3.91 | 76 | 135 | 954353 | 58636 | 1012989 |
| Tokio | Ordinary | 4.21 | 182765 | 173 | 3746570 | 1823 | 3748393 |
| C++ epoll | Ordinary | 3.88 | 58083 | 164 | 2218910 | 26991 | 2245901 |
| Rill level | Loaded | 4.37 | 344477 | 177 | 3779799 | 89 | 3779888 |
| Rill edge | Loaded | 4.51 | 459610 | 129 | 3779797 | 154 | 3779951 |
| Rill short linked | Loaded | 4.30 | 301638 | 109 | 3779780 | 118 | 3779898 |
| Rill short prefix | Loaded | 4.27 | 273688 | 140 | 3779752 | 116 | 3779868 |
| Tokio | Loaded | 4.48 | 412994 | 122 | 3779754 | 150 | 3779904 |
| C++ epoll | Loaded | 4.33 | 255591 | 77 | 3779733 | 139 | 3779872 |

## Separate counter windows

The client checks state and drains every reply before the final sample. Worker counters span the 1,260,000 verified updates per trial. A poll counts a visit to the private epoll driver. Would-block includes read and write attempts. Rates per thousand are medians of three trials. Allocation and GC columns sum all three server process intervals. Each positive allocation control had to detect at least 4,096 bytes.

| Server | Polls/1K | Events/1K | Repeats/1K | Would-block/1K | Allocated B | Gen 0/1/2 | Pause ticks | Min control B |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | 62.813 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill edge | 62.967 | 1000.000 | 0.000 | 1000.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill short linked | 62.818 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |
| Rill short prefix | 62.834 | 1000.000 | 0.000 | 0.000 | 0 | 0/0/0 | 0 | 4120 |

## Linux CPU samples

A separate six-second trial per profile requested 997 samples/s for four seconds on both processes. Percentages use all on-CPU samples for the named process, including unknowns. A syscall on a kernel stack can include TCP processing or wakeups. Unknown means the execution domain could not be identified. A known user mapping can lack a symbol name. Off-CPU waits are outside the sample. See the [sample counts](cpu.csv) and [top instruction symbols](leaves.csv).

| Server | Side | Samples | Kernel send % | Kernel receive % | Kernel epoll % | Other kernel % | User % | Unknown % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill level | server | 6347 | 69.75 | 8.56 | 8.76 | 2.11 | 10.82 | 0.00 |
| Rill level | client | 9231 | 69.36 | 7.20 | 0.00 | 7.23 | 16.21 | 0.00 |
| Rill edge | server | 6568 | 65.03 | 11.54 | 7.31 | 2.91 | 13.22 | 0.00 |
| Rill edge | client | 9046 | 69.24 | 7.41 | 0.00 | 7.54 | 15.82 | 0.00 |
| Rill short linked | server | 6368 | 70.41 | 8.48 | 7.57 | 2.50 | 11.04 | 0.00 |
| Rill short linked | client | 9238 | 69.92 | 7.52 | 0.00 | 6.88 | 15.67 | 0.00 |
| Rill short prefix | server | 6380 | 70.03 | 8.06 | 7.93 | 2.41 | 11.57 | 0.00 |
| Rill short prefix | client | 9217 | 68.51 | 7.95 | 0.00 | 7.19 | 16.34 | 0.00 |
| Tokio | server | 6648 | 62.36 | 7.99 | 6.80 | 1.93 | 20.92 | 0.00 |
| Tokio | client | 8713 | 69.67 | 7.60 | 0.00 | 7.63 | 15.10 | 0.00 |
| C++ epoll | server | 6325 | 71.75 | 8.81 | 8.90 | 2.31 | 8.24 | 0.00 |
| C++ epoll | client | 9274 | 70.95 | 7.08 | 0.00 | 6.85 | 15.12 | 0.00 |
