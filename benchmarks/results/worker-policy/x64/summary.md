# Change only Rill’s network workers

Measured source `72acc740faac5a014cbb765bc735949f00ce1b1c`. Four pinned pairs use Linux loopback. Each [policy check](placement.csv) covers every network worker and sender. B means SCHED_BATCH and N means Linux’s normal SCHED_OTHER. The server is listed first. W uses SCHED_BATCH on the four event loops only and checks that helpers retain SCHED_OTHER. In the [N/N blind control](blind/summary.md) 2/8 pairs passed all variation limits and 0/16 trials verified at least 99% by cutoff.
**Calibration failed. Treat the results as diagnostic.**

## 315K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 192.776 | 9.83 | 8.87 | 10.96 | 6.55 | 2553100 | 367 | 2553300 | 99.9980 | 0 |
| Rill | W/N | 219.861 | 8.37 | 7.63 | 9.77 | 5.71 | 1749700 | 284 | 1749900 | 99.9987 | 0 |
| Rill | B/N | 228.849 | 8.20 | 7.47 | 9.13 | 5.46 | 1466200 | 270 | 1466400 | 99.9975 | 0 |

## 315K updates/s with extra sender work

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Each sender spent at least 1 µs of additional thread CPU per update. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 185.926 | 9.76 | 8.83 | 11.77 | 6.78 | 2813500 | 364 | 2813700 | 99.9990 | 0 |
| Rill | W/N | 204.187 | 8.38 | 7.63 | 11.23 | 6.18 | 2189800 | 292 | 2190000 | 100.0000 | 0 |
| Rill | B/N | 217.857 | 8.19 | 7.44 | 10.28 | 5.82 | 1816800 | 276 | 1817000 | 99.9987 | 0 |

## 150K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. The offer is below the rate target.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 149.989 | 8.17 | 7.35 | 9.86 | 2.70 | 1212 | 343 | 1555 | 2.2122 | — |
| Rill | W/N | 149.989 | 7.25 | 6.62 | 8.53 | 2.37 | 146 | 254 | 382 | 0.6720 | — |
| Rill | B/N | 149.989 | 7.28 | 6.68 | 9.02 | 2.45 | 151 | 259 | 388 | 0.6865 | — |

## Changing one endpoint at a time

Each count is the number of pairs in which the second policy had the lower value. Nine pairs per row match the stack, rate, client workload and round. Ties count toward neither policy. Switch columns use voluntary switches per verified update.

| Stack | First | Second | Server CPU | Client CPU | Server switches | Client switches | Scheduled p99 | Late fraction |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | W/N | 9 | 9 | 9 | 1 | 9 | 4 |
| Rill | N/N | B/N | 9 | 9 | 9 | 1 | 9 | 7 |
| Rill | B/N | W/N | 2 | 4 | 4 | 5 | 3 | 2 |

## Switches at 315K/s with ordinary senders

Voluntary and involuntary context switches per 1,000 verified updates are per-process medians. Unsent and outstanding count all three cutoffs. Misses sum over all replies. A sender can miss dispatch while waiting for earlier replies or waiting to run.

| Stack | Policy | Server voluntary | Server involuntary | Client voluntary | Client involuntary | Unsent | Outstanding | Late at dispatch | Newly late after dispatch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 494.2 | 23.5 | 69.6 | 448.0 | 1405213 | 86 | 3779837 | 90 |
| Rill | W/N | 61.8 | 34.7 | 94.8 | 0.9 | 1108593 | 139 | 3779780 | 172 |
| Rill | B/N | 61.6 | 27.5 | 88.5 | 0.6 | 1042637 | 149 | 3779701 | 205 |

## Ordinary writes and pipelined GETs

Medians of three trials. Eight HTTP clients verify 1 MiB objects. Each of 24 Redis clients checks 16 replies per batch. Balance is the slowest client’s operation count as a percentage of the fastest in the same run.

| Stack | Policy | HTTP Gbit/s | Server µs/body | Client µs/body | p99 µs | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Batch p99 µs | Balance % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 107.16 | 184.91 | 127.09 | 1219 | 94.6 | 3.056 | 674.7 | 628.0 | 681 | 97.3 |
| Rill | W/N | 109.57 | 184.87 | 119.53 | 1217 | 97.6 | 3.061 | 674.6 | 629.4 | 674 | 96.4 |
| Rill | B/N | 109.73 | 184.21 | 120.37 | 1220 | 96.3 | 3.083 | 669.8 | 623.0 | 595 | 96.9 |

## Server resident memory

Medians in MiB across three runs. WebSocket samples bracket the 315K/s workload with ordinary senders, from after warm-up through drain. HTTP and Redis show end-of-run RSS. These process snapshots exclude kernel socket buffers and do not measure allocations.

| Stack | Policy | WebSocket start | WebSocket end | HTTP end | Redis end |
|---|---:|---:|---:|---:|---:|
| Rill | N/N | 6.20 | 6.20 | 6.31 | 5.43 |
| Rill | W/N | 6.22 | 6.22 | 6.34 | 5.39 |
| Rill | B/N | 6.21 | 6.21 | 6.36 | 5.39 |
