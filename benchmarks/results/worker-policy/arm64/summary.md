# Change only Rill’s network workers

Measured source `72acc740faac5a014cbb765bc735949f00ce1b1c`. Four pinned pairs use Linux loopback. Each [policy check](placement.csv) covers every network worker and sender. B means SCHED_BATCH and N means Linux’s normal SCHED_OTHER. The server is listed first. W uses SCHED_BATCH on the four event loops only and checks that helpers retain SCHED_OTHER. In the [N/N blind control](blind/summary.md) 0/8 pairs passed all variation limits and 0/16 trials verified at least 99% by cutoff.
**Calibration failed. Treat the results as diagnostic.**

## 315K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 192.252 | 9.34 | 8.28 | 11.22 | 6.45 | 2447800 | 425 | 2448000 | 100.0000 | 0 |
| Rill | W/N | 260.573 | 6.54 | 5.83 | 8.72 | 4.81 | 812200 | 264 | 812300 | 99.9975 | 0 |
| Rill | B/N | 247.618 | 6.79 | 6.06 | 9.27 | 5.06 | 1062800 | 274 | 1063000 | 99.9975 | 0 |

## 315K updates/s with extra sender work

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Each sender spent at least 1 µs of additional thread CPU per update. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 179.017 | 9.43 | 8.40 | 12.74 | 7.03 | 3033400 | 434 | 3033600 | 99.9987 | 0 |
| Rill | W/N | 232.908 | 6.69 | 5.98 | 10.21 | 5.37 | 1379900 | 275 | 1380000 | 99.9979 | 0 |
| Rill | B/N | 238.316 | 6.78 | 6.02 | 10.01 | 5.24 | 1249400 | 265 | 1249600 | 99.9987 | 0 |

## 150K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. The offer is below the rate target.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 149.986 | 10.17 | 8.93 | 12.58 | 3.41 | 4125 | 423 | 4338 | 15.5445 | — |
| Rill | W/N | 149.989 | 6.50 | 5.67 | 10.16 | 2.48 | 156 | 258 | 385 | 0.5818 | — |
| Rill | B/N | 149.989 | 6.42 | 5.68 | 8.85 | 2.29 | 151 | 254 | 379 | 0.4725 | — |

## Changing one endpoint at a time

Each count is the number of pairs in which the second policy had the lower value. Nine pairs per row match the stack, rate, client workload and round. Ties count toward neither policy. Switch columns use voluntary switches per verified update.

| Stack | First | Second | Server CPU | Client CPU | Server switches | Client switches | Scheduled p99 | Late fraction |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | W/N | 9 | 9 | 9 | 3 | 9 | 8 |
| Rill | N/N | B/N | 9 | 9 | 9 | 3 | 9 | 7 |
| Rill | B/N | W/N | 5 | 3 | 2 | 6 | 4 | 2 |

## Switches at 315K/s with ordinary senders

Voluntary and involuntary context switches per 1,000 verified updates are per-process medians. Unsent and outstanding count all three cutoffs. Misses sum over all replies. A sender can miss dispatch while waiting for earlier replies or waiting to run.

| Stack | Policy | Server voluntary | Server involuntary | Client voluntary | Client involuntary | Unsent | Outstanding | Late at dispatch | Newly late after dispatch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 329.7 | 43.0 | 98.4 | 275.6 | 1435197 | 117 | 3779931 | 37 |
| Rill | W/N | 61.5 | 29.7 | 90.7 | 0.5 | 669691 | 127 | 3779611 | 293 |
| Rill | B/N | 61.3 | 31.6 | 92.4 | 0.5 | 786214 | 112 | 3779651 | 253 |

## Ordinary writes and pipelined GETs

Medians of three trials. Eight HTTP clients verify 1 MiB objects. Each of 24 Redis clients checks 16 replies per batch. Balance is the slowest client’s operation count as a percentage of the fastest in the same run.

| Stack | Policy | HTTP Gbit/s | Server µs/body | Client µs/body | p99 µs | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Batch p99 µs | Balance % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 94.08 | 173.83 | 180.35 | 1765 | 92.4 | 2.697 | 746.1 | 733.2 | 812 | 94.3 |
| Rill | W/N | 94.84 | 173.78 | 178.19 | 1698 | 92.3 | 2.666 | 752.1 | 739.6 | 895 | 94.7 |
| Rill | B/N | 94.92 | 172.75 | 179.35 | 1701 | 92.6 | 2.712 | 737.3 | 732.4 | 810 | 93.4 |

## Server resident memory

Medians in MiB across three runs. WebSocket samples bracket the 315K/s workload with ordinary senders, from after warm-up through drain. HTTP and Redis show end-of-run RSS. These process snapshots exclude kernel socket buffers and do not measure allocations.

| Stack | Policy | WebSocket start | WebSocket end | HTTP end | Redis end |
|---|---:|---:|---:|---:|---:|
| Rill | N/N | 5.60 | 5.60 | 5.68 | 4.77 |
| Rill | W/N | 5.60 | 5.60 | 5.69 | 4.77 |
| Rill | B/N | 5.60 | 5.60 | 5.69 | 4.77 |
