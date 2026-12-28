# Linux scheduler policy on each endpoint

Measured source `ec581c26d1ef251c9def906fdd092a473017d945`. Four pinned pairs use Linux loopback. Each [policy check](placement.csv) covers every network worker and sender. B means SCHED_BATCH and N means Linux’s normal SCHED_OTHER. The server is listed first. In the [B/B blind control](blind/summary.md) 4/8 pairs passed all variation limits and 16/16 trials verified at least 99% by cutoff.
**Calibration failed. Treat the results as diagnostic.**

## 315K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 314.988 | 3.23 | 2.81 | 4.48 | 2.43 | 73 | 120 | 180 | 0.0471 | 3 |
| Rill | B/N | 314.988 | 3.22 | 2.81 | 4.47 | 2.42 | 71 | 120 | 178 | 0.0374 | 3 |
| Rill | N/N | 314.988 | 4.29 | 3.79 | 5.17 | 2.98 | 5116 | 168 | 5226 | 4.4279 | 1 |
| Rill | N/B | 314.989 | 4.18 | 3.67 | 5.03 | 2.89 | 163 | 166 | 228 | 0.1523 | 2 |
| Tokio | B/B | 314.988 | 3.60 | 2.83 | 4.53 | 2.56 | 74 | 126 | 187 | 0.0552 | 3 |
| Tokio | B/N | 314.988 | 3.59 | 2.77 | 4.50 | 2.55 | 17822 | 191 | 17972 | 4.0972 | 1 |
| Tokio | N/N | 314.988 | 4.10 | 3.22 | 4.93 | 2.84 | 172 | 140 | 260 | 0.9217 | 2 |
| Tokio | N/B | 314.988 | 4.06 | 3.20 | 4.85 | 2.81 | 159 | 147 | 227 | 0.1456 | 2 |
| C++ epoll | B/B | 314.988 | 3.15 | 2.81 | 4.43 | 2.39 | 72 | 118 | 177 | 0.0511 | 3 |
| C++ epoll | B/N | 314.988 | 3.18 | 2.84 | 4.48 | 2.42 | 71 | 119 | 177 | 0.0806 | 3 |
| C++ epoll | N/N | 314.988 | 4.19 | 3.76 | 5.11 | 2.93 | 162 | 164 | 229 | 0.0380 | 3 |
| C++ epoll | N/B | 314.988 | 4.17 | 3.73 | 5.07 | 2.91 | 164 | 166 | 237 | 0.0521 | 2 |

## 315K updates/s with extra sender work

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Each sender spent at least 1 µs of additional thread CPU per update. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 314.988 | 3.20 | 2.79 | 5.44 | 2.72 | 93 | 119 | 196 | 0.0437 | 3 |
| Rill | B/N | 314.988 | 3.24 | 2.83 | 5.56 | 2.77 | 93 | 121 | 199 | 0.0360 | 3 |
| Rill | N/N | 314.984 | 4.31 | 3.79 | 6.21 | 3.31 | 261 | 166 | 352 | 0.3122 | 3 |
| Rill | N/B | 314.984 | 4.24 | 3.69 | 6.06 | 3.24 | 190 | 164 | 263 | 0.1410 | 3 |
| Tokio | B/B | 314.988 | 3.60 | 2.79 | 5.59 | 2.90 | 94 | 127 | 205 | 0.0431 | 2 |
| Tokio | B/N | 314.988 | 3.57 | 2.76 | 5.53 | 2.87 | 93 | 127 | 205 | 0.0593 | 3 |
| Tokio | N/N | 314.988 | 3.94 | 3.06 | 5.75 | 3.05 | 168 | 133 | 242 | 0.1566 | 3 |
| Tokio | N/B | 314.988 | 3.98 | 3.17 | 5.81 | 3.08 | 172 | 138 | 242 | 0.0435 | 3 |
| C++ epoll | B/B | 314.988 | 3.18 | 2.83 | 5.57 | 2.76 | 94 | 121 | 199 | 0.0674 | 3 |
| C++ epoll | B/N | 314.988 | 3.21 | 2.87 | 5.61 | 2.78 | 96 | 121 | 201 | 0.0377 | 3 |
| C++ epoll | N/N | 314.985 | 4.23 | 3.81 | 6.24 | 3.30 | 261 | 167 | 349 | 0.3789 | 2 |
| C++ epoll | N/B | 314.984 | 4.23 | 3.79 | 6.24 | 3.30 | 220 | 166 | 304 | 0.3693 | 2 |

## 150K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. The offer is below the rate target.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 149.993 | 3.32 | 2.92 | 4.72 | 1.21 | 105 | 124 | 229 | 0.0742 | — |
| Rill | B/N | 149.994 | 3.33 | 2.90 | 4.68 | 1.20 | 105 | 125 | 229 | 0.0585 | — |
| Rill | N/N | 149.993 | 4.42 | 3.83 | 5.38 | 1.47 | 167 | 171 | 277 | 0.0587 | — |
| Rill | N/B | 149.993 | 4.42 | 3.85 | 5.34 | 1.46 | 165 | 168 | 275 | 0.0852 | — |
| Tokio | B/B | 149.993 | 3.70 | 2.82 | 4.87 | 1.29 | 121 | 166 | 287 | 0.0673 | — |
| Tokio | B/N | 149.994 | 3.62 | 2.83 | 4.68 | 1.25 | 105 | 129 | 234 | 0.0762 | — |
| Tokio | N/N | 149.994 | 4.32 | 3.43 | 5.11 | 1.41 | 163 | 153 | 268 | 0.0977 | — |
| Tokio | N/B | 149.990 | 4.37 | 3.58 | 5.17 | 1.43 | 168 | 162 | 275 | 0.0753 | — |
| C++ epoll | B/B | 149.993 | 3.27 | 2.90 | 4.74 | 1.20 | 105 | 124 | 229 | 0.0720 | — |
| C++ epoll | B/N | 149.994 | 3.25 | 2.90 | 4.70 | 1.19 | 105 | 122 | 227 | 0.0538 | — |
| C++ epoll | N/N | 149.993 | 4.25 | 3.82 | 5.33 | 1.44 | 165 | 169 | 276 | 0.0983 | — |
| C++ epoll | N/B | 149.993 | 4.27 | 3.87 | 5.38 | 1.45 | 166 | 170 | 276 | 0.0810 | — |

## Changing one endpoint at a time

Each count is the number of pairs in which the second policy had the lower value. Nine pairs per row match the stack, rate, client workload and round. Ties count toward neither policy. Switch columns use voluntary switches per verified update.

| Stack | First | Second | Server CPU | Client CPU | Server switches | Client switches | Scheduled p99 | Late fraction |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | N/B | 0 | 0 | 0 | 9 | 0 | 2 |
| Rill | B/N | N/N | 0 | 0 | 0 | 9 | 0 | 1 |
| Rill | B/B | B/N | 2 | 4 | 6 | 1 | 2 | 9 |
| Rill | N/B | N/N | 2 | 1 | 3 | 7 | 3 | 5 |
| Tokio | B/B | N/B | 0 | 0 | 0 | 8 | 3 | 4 |
| Tokio | B/N | N/N | 0 | 0 | 0 | 7 | 2 | 3 |
| Tokio | B/B | B/N | 4 | 4 | 6 | 6 | 3 | 3 |
| Tokio | N/B | N/N | 5 | 5 | 7 | 2 | 4 | 4 |
| C++ epoll | B/B | N/B | 0 | 0 | 0 | 9 | 1 | 3 |
| C++ epoll | B/N | N/N | 0 | 0 | 0 | 9 | 0 | 2 |
| C++ epoll | B/B | B/N | 2 | 5 | 3 | 5 | 5 | 7 |
| C++ epoll | N/B | N/N | 4 | 5 | 9 | 1 | 6 | 6 |

## Switches at 315K/s with ordinary senders

Voluntary and involuntary context switches per 1,000 verified updates are per-process medians. Unsent and outstanding count all three cutoffs. Misses sum over all replies. A sender can miss dispatch while waiting for earlier replies or waiting to run.

| Stack | Policy | Server voluntary | Server involuntary | Client voluntary | Client involuntary | Unsent | Outstanding | Late at dispatch | Newly late after dispatch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 62.6 | 0.0 | 125.1 | 0.0 | 57 | 87 | 1326 | 701 |
| Rill | B/N | 62.6 | 0.0 | 125.1 | 0.2 | 57 | 87 | 441 | 971 |
| Rill | N/N | 530.0 | 1.7 | 109.7 | 480.5 | 94 | 51 | 113515 | 4040 |
| Rill | N/B | 521.0 | 0.1 | 110.6 | 469.3 | 81 | 60 | 66060 | 751 |
| Tokio | B/B | 62.6 | 0.0 | 125.0 | 0.1 | 56 | 86 | 1211 | 845 |
| Tokio | B/N | 62.6 | 0.1 | 122.6 | 0.2 | 56 | 88 | 111532 | 2011 |
| Tokio | N/N | 264.7 | 0.7 | 124.1 | 203.9 | 65 | 83 | 54516 | 1497 |
| Tokio | N/B | 271.7 | 0.0 | 122.4 | 211.0 | 68 | 78 | 64419 | 797 |
| C++ epoll | B/B | 62.6 | 0.0 | 125.1 | 0.0 | 52 | 91 | 1814 | 513 |
| C++ epoll | B/N | 62.6 | 0.0 | 125.1 | 0.2 | 56 | 85 | 1580 | 1049 |
| C++ epoll | N/N | 543.9 | 1.2 | 105.0 | 502.1 | 96 | 47 | 1391 | 970 |
| C++ epoll | N/B | 547.3 | 0.0 | 103.0 | 506.1 | 80 | 79 | 86936 | 1056 |

## Ordinary writes and pipelined GETs

Medians of three trials. Eight HTTP clients verify 1 MiB objects. Each of 24 Redis clients checks 16 replies per batch. Balance is the slowest client’s operation count as a percentage of the fastest in the same run.

| Stack | Policy | HTTP Gbit/s | Server µs/body | Client µs/body | p99 µs | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Batch p99 µs | Balance % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 130.78 | 160.40 | 96.07 | 773 | 94.4 | 9.051 | 212.7 | 228.5 | 193 | 95.2 |
| Rill | B/N | 139.51 | 150.30 | 89.49 | 835 | 92.2 | 8.521 | 246.4 | 222.5 | 193 | 96.5 |
| Rill | N/N | 141.02 | 149.88 | 87.56 | 769 | 92.8 | 8.448 | 250.8 | 222.1 | 195 | 97.1 |
| Rill | N/B | 131.49 | 159.31 | 95.38 | 768 | 94.6 | 8.964 | 213.9 | 231.7 | 225 | 96.4 |
| Tokio | B/B | 130.71 | 159.94 | 96.05 | 771 | 95.9 | 9.147 | 208.2 | 228.9 | 187 | 93.6 |
| Tokio | B/N | 137.42 | 153.35 | 89.64 | 851 | 91.4 | 8.624 | 237.1 | 226.1 | 202 | 94.5 |
| Tokio | N/N | 139.05 | 151.86 | 88.63 | 778 | 92.4 | 8.623 | 237.1 | 226.5 | 201 | 93.7 |
| Tokio | N/B | 131.44 | 159.83 | 94.91 | 766 | 95.5 | 9.099 | 209.1 | 229.5 | 200 | 95.6 |
| C++ epoll | B/B | 131.08 | 159.82 | 95.77 | 826 | 94.1 | 9.313 | 198.9 | 230.0 | 225 | 94.1 |
| C++ epoll | B/N | 139.59 | 150.57 | 88.78 | 836 | 92.3 | 8.811 | 230.4 | 222.8 | 215 | 97.1 |
| C++ epoll | N/N | 140.69 | 150.08 | 87.81 | 812 | 91.2 | 8.817 | 231.5 | 222.3 | 187 | 96.2 |
| C++ epoll | N/B | 129.03 | 161.65 | 96.60 | 793 | 94.8 | 9.328 | 197.8 | 230.5 | 193 | 94.0 |

## Server resident memory

Medians in MiB across three runs. WebSocket samples bracket the 315K/s workload with ordinary senders, from after warm-up through drain. HTTP and Redis show end-of-run RSS. These process snapshots exclude kernel socket buffers and do not measure allocations.

| Stack | Policy | WebSocket start | WebSocket end | HTTP end | Redis end |
|---|---:|---:|---:|---:|---:|
| Rill | B/B | 5.66 | 5.66 | 5.75 | 4.82 |
| Rill | B/N | 5.65 | 5.65 | 5.74 | 4.82 |
| Rill | N/N | 5.66 | 5.66 | 5.75 | 4.82 |
| Rill | N/B | 5.66 | 5.66 | 5.75 | 4.82 |
| Tokio | B/B | 9.14 | 9.14 | 3.47 | 2.63 |
| Tokio | B/N | 9.13 | 9.13 | 3.47 | 2.64 |
| Tokio | N/N | 9.14 | 9.14 | 3.47 | 2.64 |
| Tokio | N/B | 9.14 | 9.14 | 3.47 | 2.64 |
| C++ epoll | B/B | 6.78 | 6.78 | 4.57 | 3.66 |
| C++ epoll | B/N | 6.77 | 6.77 | 4.57 | 3.67 |
| C++ epoll | N/N | 6.78 | 6.78 | 4.57 | 3.66 |
| C++ epoll | N/B | 6.78 | 6.78 | 4.57 | 3.67 |

## Diagnostic windows on one Rill worker and sender

A separate build timestamps complete FIFO groups on sender 0. Pace includes refill and waiting until the last target is due. Send runs from first dispatch until all writes return. Verify includes reads and state checks. Each measured group starts after the previous verification. The first group is excluded. Late first counts groups whose first dispatch was at least 500 µs late. These windows are outside the ranking.

When perf ran, only complete groups in the common clock interval enter this table. Running means scheduled on CPU, runnable includes waiting for CPU after wakeup, and sleeping ends at a recorded wakeup. A missing wakeup leaves an unknown interval. A dash means no scheduler trace. State times are averages in µs per group in the named sender phase.

| Policy | Groups | Late first | Sender phase | Duration µs | Sender running | Sender runnable | Sender sleeping | Sender unknown | Worker running | Worker runnable | Worker sleeping | Worker unknown |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| B/B | 9856 | 3 | pace | 81.54 | 2.10 | 1.10 | 78.35 | 0.00 | 0.00 | 0.00 | 81.54 | 0.00 |
| B/B | 9856 | 3 | send | 61.18 | 61.14 | 0.04 | 0.00 | 0.00 | 0.02 | 56.65 | 4.52 | 0.00 |
| B/B | 9856 | 3 | verify | 60.35 | 8.30 | 42.69 | 9.36 | 0.00 | 51.99 | 0.99 | 7.37 | 0.00 |
| N/B | 9648 | 0 | pace | 56.24 | 2.10 | 0.89 | 53.24 | 0.00 | 0.00 | 0.00 | 56.24 | 0.00 |
| N/B | 9648 | 0 | send | 116.67 | 71.78 | 44.87 | 0.00 | 0.02 | 44.52 | 34.52 | 37.63 | 0.00 |
| N/B | 9648 | 0 | verify | 34.58 | 7.76 | 21.44 | 5.37 | 0.00 | 26.66 | 1.85 | 6.07 | 0.00 |
| N/N | 9627 | 2 | pace | 49.62 | 2.14 | 0.97 | 46.50 | 0.01 | 0.00 | 0.00 | 49.62 | 0.00 |
| N/N | 9627 | 2 | send | 125.28 | 76.91 | 48.25 | 0.00 | 0.12 | 47.85 | 34.86 | 42.57 | 0.00 |
| N/N | 9627 | 2 | verify | 32.99 | 7.51 | 20.51 | 4.93 | 0.03 | 25.23 | 0.91 | 6.85 | 0.00 |
| B/N | 9859 | 0 | pace | 82.71 | 2.13 | 0.87 | 79.71 | 0.00 | 0.00 | 0.00 | 82.71 | 0.00 |
| B/N | 9859 | 0 | send | 59.73 | 59.73 | 0.00 | 0.00 | 0.00 | 0.00 | 55.29 | 4.43 | 0.00 |
| B/N | 9859 | 0 | verify | 60.58 | 8.50 | 42.82 | 9.27 | 0.00 | 51.88 | 0.95 | 7.75 | 0.00 |

See the [trace status](manifest.txt), [phase totals](handoff.csv) and [separate pressure trials](probe.csv).
