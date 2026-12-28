# Linux scheduler policy on each endpoint

Measured source `ec581c26d1ef251c9def906fdd092a473017d945`. Four pinned pairs use Linux loopback. Each [policy check](placement.csv) covers every network worker and sender. B means SCHED_BATCH and N means Linux’s normal SCHED_OTHER. The server is listed first. In the [B/B blind control](blind/summary.md) 0/8 pairs passed all variation limits and 16/16 trials verified at least 99% by cutoff.
**Calibration failed. Treat the results as diagnostic.**

## 315K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 314.984 | 4.44 | 3.68 | 7.30 | 3.69 | 6926 | 226 | 7066 | 7.5043 | 0 |
| Rill | B/N | 314.984 | 4.40 | 3.65 | 7.46 | 3.77 | 4650 | 220 | 4801 | 9.8205 | 0 |
| Rill | N/N | 314.983 | 5.33 | 4.37 | 7.02 | 3.89 | 11637 | 207 | 11738 | 16.3122 | 0 |
| Rill | N/B | 314.984 | 5.45 | 4.61 | 7.02 | 3.93 | 43667 | 213 | 43770 | 29.0880 | 0 |
| Tokio | B/B | 314.984 | 4.98 | 3.53 | 7.09 | 3.80 | 13890 | 215 | 14040 | 12.1862 | 0 |
| Tokio | B/N | 314.980 | 5.39 | 3.86 | 7.06 | 3.92 | 33457 | 262 | 33604 | 69.6948 | 0 |
| Tokio | N/N | 314.985 | 5.34 | 3.73 | 6.68 | 3.79 | 8971 | 197 | 9086 | 15.8202 | 0 |
| Tokio | N/B | 314.675 | 5.52 | 3.95 | 6.81 | 3.90 | 13476 | 218 | 13593 | 32.4751 | 0 |
| C++ epoll | B/B | 314.984 | 4.13 | 3.71 | 7.44 | 3.65 | 833 | 202 | 974 | 1.9694 | 0 |
| C++ epoll | B/N | 314.984 | 4.40 | 3.87 | 7.71 | 3.82 | 4079 | 231 | 4245 | 12.5855 | 0 |
| C++ epoll | N/N | 314.909 | 5.69 | 4.89 | 7.01 | 3.99 | 65360 | 240 | 65467 | 93.3502 | 0 |
| C++ epoll | N/B | 291.889 | 6.15 | 5.33 | 7.48 | 4.29 | 316100 | 251 | 316200 | 98.9740 | 0 |

## 315K updates/s with extra sender work

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Each sender spent at least 1 µs of additional thread CPU per update. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 314.984 | 4.15 | 3.47 | 7.82 | 3.77 | 10515 | 198 | 10639 | 12.3749 | 0 |
| Rill | B/N | 314.981 | 3.98 | 3.38 | 7.83 | 3.72 | 11028 | 203 | 11166 | 15.7507 | 0 |
| Rill | N/N | 309.649 | 5.33 | 4.48 | 7.57 | 4.06 | 68247 | 220 | 68343 | 99.9923 | 0 |
| Rill | N/B | 307.907 | 5.37 | 4.44 | 7.61 | 4.09 | 104300 | 230 | 104400 | 97.3883 | 0 |
| Tokio | B/B | 314.980 | 4.64 | 3.40 | 7.43 | 3.79 | 34435 | 253 | 34578 | 43.6106 | 0 |
| Tokio | B/N | 314.969 | 4.79 | 3.52 | 7.57 | 3.90 | 35286 | 239 | 35419 | 39.9679 | 0 |
| Tokio | N/N | 293.339 | 5.88 | 4.29 | 7.78 | 4.30 | 297300 | 227 | 297500 | 99.9949 | 0 |
| Tokio | N/B | 314.824 | 5.37 | 3.81 | 7.28 | 3.98 | 76209 | 200 | 76318 | 97.3376 | 0 |
| C++ epoll | B/B | 314.936 | 4.06 | 3.58 | 8.13 | 3.84 | 8705 | 233 | 8835 | 20.0377 | 0 |
| C++ epoll | B/N | 314.984 | 3.86 | 3.39 | 7.79 | 3.67 | 7333 | 223 | 7494 | 10.5571 | 0 |
| C++ epoll | N/N | 314.876 | 5.25 | 4.54 | 7.45 | 4.00 | 91919 | 222 | 92011 | 93.1567 | 0 |
| C++ epoll | N/B | 290.949 | 5.71 | 4.99 | 7.91 | 4.29 | 324500 | 253 | 324600 | 99.9876 | 0 |

## 150K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. The offer is below the rate target.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 149.989 | 4.75 | 3.85 | 8.41 | 1.97 | 636 | 569 | 1195 | 4.2467 | — |
| Rill | B/N | 149.981 | 5.02 | 4.10 | 9.09 | 2.12 | 771 | 662 | 1334 | 6.4477 | — |
| Rill | N/N | 149.989 | 6.13 | 4.80 | 9.28 | 2.31 | 7378 | 440 | 7837 | 7.6480 | — |
| Rill | N/B | 149.989 | 6.15 | 4.87 | 8.96 | 2.27 | 580 | 427 | 956 | 3.8803 | — |
| Tokio | B/B | 149.989 | 6.17 | 4.63 | 9.77 | 2.39 | 21176 | 744 | 21475 | 9.7978 | — |
| Tokio | B/N | 149.989 | 5.70 | 4.05 | 8.79 | 2.17 | 872 | 615 | 1359 | 5.9017 | — |
| Tokio | N/N | 149.989 | 6.90 | 4.97 | 9.48 | 2.46 | 886 | 317 | 1253 | 3.6433 | — |
| Tokio | N/B | 149.989 | 6.67 | 4.72 | 9.14 | 2.37 | 1710 | 484 | 2123 | 7.3523 | — |
| C++ epoll | B/B | 149.993 | 4.37 | 3.77 | 8.23 | 1.89 | 642 | 442 | 1086 | 3.3852 | — |
| C++ epoll | B/N | 149.990 | 4.65 | 4.08 | 8.66 | 1.99 | 1121 | 647 | 1633 | 5.6198 | — |
| C++ epoll | N/N | 149.989 | 5.72 | 4.90 | 8.71 | 2.16 | 2457 | 390 | 2762 | 5.6703 | — |
| C++ epoll | N/B | 149.989 | 6.25 | 5.37 | 9.63 | 2.38 | 1429 | 420 | 1849 | 5.2873 | — |

## Changing one endpoint at a time

Each count is the number of pairs in which the second policy had the lower value. Nine pairs per row match the stack, rate, client workload and round. Ties count toward neither policy. Switch columns use voluntary switches per verified update.

| Stack | First | Second | Server CPU | Client CPU | Server switches | Client switches | Scheduled p99 | Late fraction |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | N/B | 0 | 4 | 0 | 9 | 2 | 3 |
| Rill | B/N | N/N | 0 | 6 | 0 | 4 | 3 | 1 |
| Rill | B/B | B/N | 4 | 4 | 5 | 3 | 4 | 4 |
| Rill | N/B | N/N | 6 | 4 | 5 | 0 | 5 | 6 |
| Tokio | B/B | N/B | 1 | 6 | 0 | 6 | 4 | 4 |
| Tokio | B/N | N/N | 1 | 5 | 0 | 1 | 3 | 5 |
| Tokio | B/B | B/N | 3 | 4 | 6 | 6 | 4 | 6 |
| Tokio | N/B | N/N | 4 | 5 | 2 | 1 | 5 | 5 |
| C++ epoll | B/B | N/B | 0 | 3 | 0 | 9 | 1 | 2 |
| C++ epoll | B/N | N/N | 0 | 7 | 0 | 9 | 2 | 2 |
| C++ epoll | B/B | B/N | 4 | 1 | 4 | 6 | 1 | 2 |
| C++ epoll | N/B | N/N | 8 | 8 | 4 | 1 | 6 | 5 |

## Switches at 315K/s with ordinary senders

Voluntary and involuntary context switches per 1,000 verified updates are per-process medians. Unsent and outstanding count all three cutoffs. Misses sum over all replies. A sender can miss dispatch while waiting for earlier replies or waiting to run.

| Stack | Policy | Server voluntary | Server involuntary | Client voluntary | Client involuntary | Unsent | Outstanding | Late at dispatch | Newly late after dispatch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 62.8 | 0.1 | 88.9 | 0.3 | 84 | 123 | 346107 | 46038 |
| Rill | B/N | 62.8 | 0.4 | 92.2 | 0.4 | 72 | 104 | 317910 | 32446 |
| Rill | N/N | 426.3 | 7.9 | 80.5 | 369.8 | 117 | 92 | 817104 | 49313 |
| Rill | N/B | 442.3 | 0.1 | 66.7 | 382.9 | 65800 | 87 | 1927277 | 43052 |
| Tokio | B/B | 62.9 | 0.1 | 88.3 | 0.4 | 148 | 123 | 1039820 | 38234 |
| Tokio | B/N | 62.8 | 0.7 | 69.4 | 0.3 | 942 | 151 | 1951647 | 48235 |
| Tokio | N/N | 261.1 | 13.1 | 92.0 | 200.4 | 1635 | 98 | 1116215 | 46741 |
| Tokio | N/B | 253.5 | 0.1 | 72.8 | 192.0 | 4256 | 90 | 1139345 | 56176 |
| C++ epoll | B/B | 62.8 | 0.1 | 102.5 | 0.3 | 86 | 109 | 204006 | 37703 |
| C++ epoll | B/N | 62.7 | 0.1 | 82.7 | 0.3 | 71 | 103 | 427322 | 42700 |
| C++ epoll | N/N | 643.5 | 11.4 | 60.6 | 603.2 | 63099 | 111 | 2671607 | 38476 |
| C++ epoll | N/B | 516.7 | 0.1 | 51.5 | 465.4 | 256172 | 93 | 2615167 | 16949 |

## Ordinary writes and pipelined GETs

Medians of three trials. Eight HTTP clients verify 1 MiB objects. Each of 24 Redis clients checks 16 replies per batch. Balance is the slowest client’s operation count as a percentage of the fastest in the same run.

| Stack | Policy | HTTP Gbit/s | Server µs/body | Client µs/body | p99 µs | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Batch p99 µs | Balance % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 103.86 | 192.12 | 127.00 | 1403 | 71.4 | 6.434 | 298.0 | 319.9 | 120 | 96.9 |
| Rill | B/N | 90.88 | 152.25 | 150.11 | 1352 | 63.9 | 6.356 | 291.8 | 336.0 | 111 | 95.6 |
| Rill | N/N | 97.40 | 137.11 | 148.04 | 1363 | 70.7 | 6.350 | 289.9 | 339.6 | 111 | 96.7 |
| Rill | N/B | 101.82 | 200.76 | 123.45 | 1423 | 55.5 | 6.676 | 287.4 | 310.2 | 108 | 96.7 |
| Tokio | B/B | 99.78 | 212.94 | 117.58 | 1421 | 68.0 | 6.560 | 294.5 | 314.9 | 110 | 97.8 |
| Tokio | B/N | 84.83 | 169.55 | 157.81 | 1498 | 65.1 | 6.235 | 294.7 | 341.3 | 134 | 94.4 |
| Tokio | N/N | 101.33 | 135.11 | 143.98 | 1410 | 67.2 | 6.273 | 296.9 | 340.7 | 115 | 96.5 |
| Tokio | N/B | 94.08 | 202.57 | 150.03 | 1384 | 68.4 | 6.512 | 294.3 | 314.9 | 111 | 96.0 |
| C++ epoll | B/B | 101.04 | 205.65 | 139.77 | 1314 | 70.2 | 7.149 | 259.6 | 299.8 | 105 | 97.4 |
| C++ epoll | B/N | 89.62 | 157.92 | 156.48 | 1439 | 62.3 | 6.786 | 261.1 | 327.7 | 107 | 96.2 |
| C++ epoll | N/N | 97.87 | 139.87 | 159.93 | 1519 | 62.4 | 6.759 | 262.9 | 328.3 | 106 | 96.8 |
| C++ epoll | N/B | 108.06 | 180.45 | 127.52 | 1412 | 52.3 | 6.961 | 263.9 | 310.9 | 101 | 95.5 |

## Server resident memory

Medians in MiB across three runs. WebSocket samples bracket the 315K/s workload with ordinary senders, from after warm-up through drain. HTTP and Redis show end-of-run RSS. These process snapshots exclude kernel socket buffers and do not measure allocations.

| Stack | Policy | WebSocket start | WebSocket end | HTTP end | Redis end |
|---|---:|---:|---:|---:|---:|
| Rill | B/B | 4.73 | 4.73 | 4.94 | 4.00 |
| Rill | B/N | 4.62 | 4.62 | 5.00 | 4.00 |
| Rill | N/N | 4.74 | 4.74 | 4.92 | 4.01 |
| Rill | N/B | 4.75 | 4.75 | 4.99 | 4.00 |
| Tokio | B/B | 8.38 | 8.38 | 2.88 | 2.06 |
| Tokio | B/N | 8.40 | 8.40 | 2.85 | 2.02 |
| Tokio | N/N | 8.40 | 8.40 | 2.89 | 2.02 |
| Tokio | N/B | 8.40 | 8.40 | 2.89 | 2.02 |
| C++ epoll | B/B | 5.19 | 5.19 | 3.11 | 2.21 |
| C++ epoll | B/N | 5.19 | 5.19 | 3.11 | 2.20 |
| C++ epoll | N/N | 5.18 | 5.18 | 3.11 | 2.21 |
| C++ epoll | N/B | 5.19 | 5.19 | 3.11 | 2.21 |

## Diagnostic windows on one Rill worker and sender

A separate build timestamps complete FIFO groups on sender 0. Pace includes refill and waiting until the last target is due. Send runs from first dispatch until all writes return. Verify includes reads and state checks. Each measured group starts after the previous verification. The first group is excluded. Late first counts groups whose first dispatch was at least 500 µs late. These windows are outside the ranking.

When perf ran, only complete groups in the common clock interval enter this table. Running means scheduled on CPU, runnable includes waiting for CPU after wakeup, and sleeping ends at a recorded wakeup. A missing wakeup leaves an unknown interval. A dash means no scheduler trace. State times are averages in µs per group in the named sender phase.

| Policy | Groups | Late first | Sender phase | Duration µs | Sender running | Sender runnable | Sender sleeping | Sender unknown | Worker running | Worker runnable | Worker sleeping | Worker unknown |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| B/B | 19740 | 2546 | pace | 35.66 | — | — | — | — | — | — | — | — |
| B/B | 19740 | 2546 | send | 89.44 | — | — | — | — | — | — | — | — |
| B/B | 19740 | 2546 | verify | 77.43 | — | — | — | — | — | — | — | — |
| N/B | 20812 | 12567 | pace | 9.13 | — | — | — | — | — | — | — | — |
| N/B | 20812 | 12567 | send | 125.58 | — | — | — | — | — | — | — | — |
| N/B | 20812 | 12567 | verify | 57.41 | — | — | — | — | — | — | — | — |
| N/N | 19635 | 7531 | pace | 8.83 | — | — | — | — | — | — | — | — |
| N/N | 19635 | 7531 | send | 142.68 | — | — | — | — | — | — | — | — |
| N/N | 19635 | 7531 | verify | 52.27 | — | — | — | — | — | — | — | — |
| B/N | 19892 | 479 | pace | 60.63 | — | — | — | — | — | — | — | — |
| B/N | 19892 | 479 | send | 74.08 | — | — | — | — | — | — | — | — |
| B/N | 19892 | 479 | verify | 66.37 | — | — | — | — | — | — | — | — |

See the [trace status](manifest.txt), [phase totals](handoff.csv) and [separate pressure trials](probe.csv).
