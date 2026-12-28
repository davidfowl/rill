# Linux scheduler policy on each endpoint

Measured source `ec581c26d1ef251c9def906fdd092a473017d945`. Four pinned pairs use Linux loopback. Each [policy check](placement.csv) covers every network worker and sender. B means SCHED_BATCH and N means Linux’s normal SCHED_OTHER. The server is listed first. In the [B/B blind control](blind/summary.md) 3/8 pairs passed all variation limits and 0/16 trials verified at least 99% by cutoff.
**Calibration failed. Treat the results as diagnostic.**

## 315K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 180.500 | 10.62 | 9.61 | 11.37 | 6.93 | 2936400 | 346 | 2936700 | 100.0000 | 0 |
| Rill | B/N | 179.764 | 10.65 | 9.66 | 11.42 | 6.95 | 2963800 | 347 | 2964100 | 100.0000 | 0 |
| Rill | N/N | 150.612 | 12.76 | 11.41 | 13.72 | 8.34 | 4372600 | 473 | 4372900 | 100.0000 | 0 |
| Rill | N/B | 157.702 | 12.21 | 11.00 | 13.09 | 7.97 | 3971200 | 460 | 3971400 | 100.0000 | 0 |
| Tokio | B/B | 171.225 | 11.32 | 9.87 | 11.85 | 7.30 | 3339700 | 369 | 3340000 | 100.0000 | 0 |
| Tokio | B/N | 164.096 | 11.60 | 10.08 | 12.29 | 7.52 | 3572500 | 381 | 3572800 | 100.0000 | 0 |
| Tokio | N/N | 143.084 | 12.73 | 10.89 | 13.27 | 8.19 | 4587300 | 483 | 4587600 | 100.0000 | 0 |
| Tokio | N/B | 156.935 | 12.34 | 10.56 | 12.85 | 7.93 | 3964900 | 436 | 3965100 | 100.0000 | 0 |
| C++ epoll | B/B | 183.425 | 10.26 | 9.67 | 11.43 | 6.83 | 2841500 | 341 | 2841800 | 100.0000 | 0 |
| C++ epoll | B/N | 178.266 | 10.47 | 9.82 | 11.73 | 7.01 | 3012400 | 347 | 3012600 | 100.0000 | 0 |
| C++ epoll | N/N | 150.988 | 12.45 | 11.58 | 13.77 | 8.26 | 4251800 | 462 | 4252100 | 100.0000 | 0 |
| C++ epoll | N/B | 143.120 | 12.39 | 11.52 | 13.95 | 8.30 | 4500800 | 473 | 4501000 | 100.0000 | 0 |

## 315K updates/s with extra sender work

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Each sender spent at least 1 µs of additional thread CPU per update. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 169.418 | 10.79 | 9.79 | 12.74 | 7.41 | 3604200 | 370 | 3604500 | 100.0000 | 0 |
| Rill | B/N | 169.183 | 10.79 | 9.76 | 12.70 | 7.40 | 3405000 | 351 | 3405200 | 100.0000 | 0 |
| Rill | N/N | 141.230 | 12.88 | 11.59 | 14.88 | 8.75 | 4816200 | 470 | 4816500 | 100.0000 | 0 |
| Rill | N/B | 144.907 | 12.71 | 11.40 | 14.76 | 8.64 | 4667600 | 471 | 4667800 | 100.0000 | 0 |
| Tokio | B/B | 166.913 | 11.18 | 9.75 | 12.57 | 7.48 | 3488700 | 358 | 3488900 | 100.0000 | 0 |
| Tokio | B/N | 163.848 | 11.29 | 9.83 | 12.75 | 7.57 | 3587700 | 361 | 3588000 | 100.0000 | 0 |
| Tokio | N/N | 144.301 | 13.06 | 11.10 | 14.44 | 8.66 | 4650200 | 463 | 4650400 | 100.0000 | 0 |
| Tokio | N/B | 143.543 | 12.94 | 11.10 | 14.51 | 8.65 | 4659300 | 469 | 4659600 | 100.0000 | 0 |
| C++ epoll | B/B | 174.627 | 10.27 | 9.63 | 12.46 | 7.16 | 3179900 | 343 | 3180100 | 100.0000 | 0 |
| C++ epoll | B/N | 156.496 | 10.50 | 9.84 | 12.74 | 7.32 | 3681700 | 554 | 3682000 | 100.0000 | 0 |
| C++ epoll | N/N | 144.107 | 12.51 | 11.60 | 14.98 | 8.66 | 4650300 | 459 | 4650500 | 100.0000 | 0 |
| C++ epoll | N/B | 146.691 | 12.30 | 11.44 | 14.81 | 8.54 | 4545000 | 459 | 4545200 | 100.0000 | 0 |

## 150K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. The offer is below the rate target.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 149.985 | 10.27 | 9.30 | 12.18 | 3.37 | 2116 | 348 | 2493 | 4.5082 | — |
| Rill | B/N | 149.985 | 10.23 | 9.27 | 12.18 | 3.36 | 3346 | 345 | 3676 | 6.0797 | — |
| Rill | N/N | 147.317 | 12.90 | 11.57 | 14.13 | 4.05 | 71613 | 475 | 71854 | 100.0000 | — |
| Rill | N/B | 149.778 | 12.53 | 11.30 | 13.77 | 3.95 | 44729 | 480 | 44990 | 100.0000 | — |
| Tokio | B/B | 149.985 | 11.37 | 9.83 | 12.60 | 3.59 | 7614 | 391 | 7934 | 21.9115 | — |
| Tokio | B/N | 149.985 | 11.22 | 9.70 | 12.56 | 3.57 | 5064 | 366 | 5387 | 7.9830 | — |
| Tokio | N/N | 149.979 | 12.27 | 10.58 | 12.97 | 3.78 | 84466 | 456 | 84736 | 73.8418 | — |
| Tokio | N/B | 149.914 | 11.60 | 10.02 | 12.74 | 3.65 | 22338 | 409 | 22601 | 31.0042 | — |
| C++ epoll | B/B | 149.986 | 9.77 | 9.15 | 11.91 | 3.25 | 2182 | 340 | 2545 | 4.4153 | — |
| C++ epoll | B/N | 149.985 | 9.97 | 9.35 | 12.19 | 3.32 | 5249 | 342 | 5550 | 5.8275 | — |
| C++ epoll | N/N | 147.560 | 12.63 | 11.75 | 14.29 | 4.04 | 65529 | 468 | 65795 | 100.0000 | — |
| C++ epoll | N/B | 149.954 | 12.38 | 11.53 | 14.04 | 3.96 | 24908 | 461 | 25180 | 97.7812 | — |

## Changing one endpoint at a time

Each count is the number of pairs in which the second policy had the lower value. Nine pairs per row match the stack, rate, client workload and round. Ties count toward neither policy. Switch columns use voluntary switches per verified update.

| Stack | First | Second | Server CPU | Client CPU | Server switches | Client switches | Scheduled p99 | Late fraction |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | N/B | 0 | 0 | 0 | 9 | 0 | 0 |
| Rill | B/N | N/N | 0 | 0 | 0 | 6 | 0 | 2 |
| Rill | B/B | B/N | 3 | 5 | 8 | 1 | 3 | 2 |
| Rill | N/B | N/N | 0 | 0 | 1 | 0 | 1 | 2 |
| Tokio | B/B | N/B | 1 | 0 | 0 | 8 | 1 | 2 |
| Tokio | B/N | N/N | 0 | 0 | 0 | 3 | 1 | 0 |
| Tokio | B/B | B/N | 2 | 1 | 8 | 1 | 2 | 3 |
| Tokio | N/B | N/N | 0 | 1 | 0 | 0 | 1 | 0 |
| C++ epoll | B/B | N/B | 0 | 0 | 0 | 9 | 0 | 1 |
| C++ epoll | B/N | N/N | 0 | 0 | 0 | 9 | 0 | 1 |
| C++ epoll | B/B | B/N | 1 | 2 | 9 | 0 | 1 | 3 |
| C++ epoll | N/B | N/N | 1 | 2 | 4 | 0 | 3 | 0 |

## Switches at 315K/s with ordinary senders

Voluntary and involuntary context switches per 1,000 verified updates are per-process medians. Unsent and outstanding count all three cutoffs. Misses sum over all replies. A sender can miss dispatch while waiting for earlier replies or waiting to run.

| Stack | Policy | Server voluntary | Server involuntary | Client voluntary | Client involuntary | Unsent | Outstanding | Late at dispatch | Newly late after dispatch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 62.9 | 0.3 | 62.6 | 0.6 | 1622266 | 116 | 3779918 | 82 |
| Rill | B/N | 62.4 | 15.6 | 77.3 | 0.6 | 1623912 | 131 | 3779937 | 51 |
| Rill | N/N | 419.5 | 41.1 | 90.9 | 369.8 | 2031157 | 103 | 3779950 | 34 |
| Rill | N/B | 351.3 | 0.3 | 55.0 | 296.7 | 1883045 | 108 | 3779879 | 121 |
| Tokio | B/B | 63.2 | 0.6 | 62.7 | 1.0 | 1717609 | 136 | 3779879 | 121 |
| Tokio | B/N | 62.5 | 14.2 | 76.0 | 0.8 | 1820584 | 163 | 3779885 | 107 |
| Tokio | N/N | 251.3 | 49.4 | 105.6 | 195.0 | 2045040 | 132 | 3779909 | 91 |
| Tokio | N/B | 231.5 | 0.5 | 60.8 | 171.3 | 1871196 | 137 | 3779907 | 88 |
| C++ epoll | B/B | 63.0 | 0.3 | 62.6 | 0.7 | 1589574 | 183 | 3779906 | 94 |
| C++ epoll | B/N | 61.8 | 26.7 | 87.8 | 0.7 | 1628083 | 115 | 3779973 | 27 |
| C++ epoll | N/N | 508.8 | 32.0 | 71.0 | 466.6 | 1973441 | 91 | 3779852 | 141 |
| C++ epoll | N/B | 516.8 | 0.5 | 41.3 | 476.1 | 2022257 | 114 | 3779908 | 84 |

## Ordinary writes and pipelined GETs

Medians of three trials. Eight HTTP clients verify 1 MiB objects. Each of 24 Redis clients checks 16 replies per batch. Balance is the slowest client’s operation count as a percentage of the fastest in the same run.

| Stack | Policy | HTTP Gbit/s | Server µs/body | Client µs/body | p99 µs | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Batch p99 µs | Balance % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | B/B | 84.88 | 243.67 | 146.94 | 1212 | 96.9 | 2.309 | 831.6 | 891.9 | 741 | 96.4 |
| Rill | B/N | 85.06 | 243.01 | 148.84 | 1546 | 97.0 | 2.255 | 910.0 | 853.5 | 858 | 96.4 |
| Rill | N/N | 84.73 | 247.41 | 145.86 | 1566 | 96.1 | 2.261 | 908.5 | 854.3 | 831 | 95.5 |
| Rill | N/B | 84.69 | 243.50 | 145.57 | 1221 | 97.1 | 2.308 | 833.8 | 894.7 | 747 | 96.4 |
| Tokio | B/B | 83.39 | 248.17 | 150.90 | 1244 | 95.0 | 2.316 | 826.7 | 891.1 | 763 | 95.0 |
| Tokio | B/N | 85.02 | 246.61 | 147.27 | 1534 | 96.5 | 2.260 | 905.5 | 855.6 | 857 | 96.3 |
| Tokio | N/N | 84.85 | 244.88 | 147.95 | 1561 | 96.4 | 2.263 | 901.8 | 856.3 | 854 | 96.6 |
| Tokio | N/B | 83.34 | 243.95 | 150.88 | 1301 | 96.7 | 2.313 | 827.4 | 891.8 | 813 | 96.3 |
| C++ epoll | B/B | 83.29 | 246.56 | 146.76 | 1252 | 93.5 | 2.369 | 795.7 | 884.8 | 739 | 95.8 |
| C++ epoll | B/N | 85.04 | 244.59 | 147.63 | 1526 | 95.6 | 2.307 | 874.4 | 849.8 | 862 | 95.2 |
| C++ epoll | N/N | 84.99 | 247.45 | 143.56 | 1547 | 96.0 | 2.311 | 874.0 | 851.4 | 865 | 96.4 |
| C++ epoll | N/B | 85.57 | 245.62 | 145.86 | 1186 | 92.8 | 2.355 | 796.4 | 891.7 | 803 | 96.7 |

## Server resident memory

Medians in MiB across three runs. WebSocket samples bracket the 315K/s workload with ordinary senders, from after warm-up through drain. HTTP and Redis show end-of-run RSS. These process snapshots exclude kernel socket buffers and do not measure allocations.

| Stack | Policy | WebSocket start | WebSocket end | HTTP end | Redis end |
|---|---:|---:|---:|---:|---:|
| Rill | B/B | 6.23 | 6.23 | 6.42 | 5.50 |
| Rill | B/N | 6.26 | 6.26 | 6.42 | 5.45 |
| Rill | N/N | 6.27 | 6.27 | 6.39 | 5.49 |
| Rill | N/B | 6.29 | 6.29 | 6.43 | 5.46 |
| Tokio | B/B | 9.65 | 9.65 | 4.15 | 3.30 |
| Tokio | B/N | 9.68 | 9.68 | 4.11 | 3.27 |
| Tokio | N/N | 9.69 | 9.69 | 4.10 | 3.31 |
| Tokio | N/B | 9.64 | 9.64 | 4.17 | 3.27 |
| C++ epoll | B/B | 7.24 | 7.24 | 5.02 | 4.14 |
| C++ epoll | B/N | 7.27 | 7.27 | 4.99 | 4.10 |
| C++ epoll | N/N | 7.24 | 7.24 | 5.02 | 4.13 |
| C++ epoll | N/B | 7.27 | 7.27 | 5.03 | 4.16 |

## Diagnostic windows on one Rill worker and sender

A separate build timestamps complete FIFO groups on sender 0. Pace includes refill and waiting until the last target is due. Send runs from first dispatch until all writes return. Verify includes reads and state checks. Each measured group starts after the previous verification. The first group is excluded. Late first counts groups whose first dispatch was at least 500 µs late. These windows are outside the ranking.

When perf ran, only complete groups in the common clock interval enter this table. Running means scheduled on CPU, runnable includes waiting for CPU after wakeup, and sleeping ends at a recorded wakeup. A missing wakeup leaves an unknown interval. A dash means no scheduler trace. State times are averages in µs per group in the named sender phase.

| Policy | Groups | Late first | Sender phase | Duration µs | Sender running | Sender runnable | Sender sleeping | Sender unknown | Worker running | Worker runnable | Worker sleeping | Worker unknown |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| B/B | 5596 | 5596 | pace | 0.39 | 0.39 | 0.00 | 0.00 | 0.00 | 0.00 | 0.00 | 0.39 | 0.00 |
| B/B | 5596 | 5596 | send | 157.09 | 155.50 | 1.59 | 0.00 | 0.00 | 1.10 | 145.70 | 10.28 | 0.01 |
| B/B | 5596 | 5596 | verify | 201.72 | 28.63 | 155.40 | 17.69 | 0.00 | 172.43 | 4.59 | 24.70 | 0.00 |
| N/B | 5084 | 5084 | pace | 0.43 | 0.43 | 0.00 | 0.00 | 0.00 | 0.00 | 0.00 | 0.43 | 0.00 |
| N/B | 5084 | 5084 | send | 205.01 | 173.18 | 31.83 | 0.00 | 0.00 | 31.10 | 141.11 | 32.80 | 0.00 |
| N/B | 5084 | 5084 | verify | 189.92 | 29.29 | 143.50 | 17.13 | 0.00 | 160.13 | 5.28 | 24.52 | 0.00 |
| N/N | 4594 | 4594 | pace | 0.40 | 0.40 | 0.00 | 0.00 | 0.00 | 0.00 | 0.01 | 0.38 | 0.00 |
| N/N | 4594 | 4594 | send | 261.57 | 188.04 | 73.53 | 0.00 | 0.00 | 72.67 | 128.07 | 60.83 | 0.00 |
| N/N | 4594 | 4594 | verify | 175.22 | 34.40 | 111.66 | 29.16 | 0.00 | 139.90 | 13.29 | 22.03 | 0.00 |
| B/N | 5455 | 5455 | pace | 0.41 | 0.41 | 0.00 | 0.00 | 0.00 | 0.00 | 0.00 | 0.41 | 0.00 |
| B/N | 5455 | 5455 | send | 157.73 | 157.52 | 0.21 | 0.00 | 0.00 | 0.18 | 147.00 | 10.54 | 0.00 |
| B/N | 5455 | 5455 | verify | 210.19 | 31.31 | 155.33 | 23.56 | 0.00 | 178.07 | 7.36 | 24.76 | 0.00 |

See the [trace status](manifest.txt), [phase totals](handoff.csv) and [separate pressure trials](probe.csv).
