# Change only Rill’s network workers

Measured source `c1086cae2f6b1d8bb0a114549e1d5b9f87487fc0`. Four pinned pairs use Linux loopback. Each [policy check](placement.csv) covers every network worker and sender. B means SCHED_BATCH and N means Linux’s normal SCHED_OTHER. The server is listed first. W uses SCHED_BATCH on the four event loops only and checks that helpers retain SCHED_OTHER. In the [N/N blind control](blind/summary.md) 0/8 pairs passed all variation limits and 10/16 trials verified at least 99% by cutoff.
**Calibration failed. Treat the results as diagnostic.**

## 315K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 314.961 | 5.47 | 4.59 | 7.02 | 3.94 | 31855 | 220 | 31959 | 36.0050 | 0 |
| Rill | W/N | 314.984 | 4.21 | 3.58 | 7.17 | 3.58 | 2138 | 205 | 2321 | 2.8374 | 0 |
| Rill | B/N | 314.984 | 4.30 | 3.62 | 7.36 | 3.67 | 3040 | 251 | 3228 | 11.3127 | 0 |

## 315K updates/s with extra sender work

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. Each sender spent at least 1 µs of additional thread CPU per update. Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 306.663 | 5.39 | 4.52 | 7.63 | 4.10 | 111600 | 214 | 111700 | 99.9897 | 0 |
| Rill | W/N | 314.980 | 4.29 | 3.63 | 8.14 | 3.91 | 34720 | 204 | 34848 | 31.0347 | 0 |
| Rill | B/N | 314.889 | 4.57 | 3.76 | 8.10 | 3.99 | 72438 | 229 | 72567 | 77.4078 | 0 |

## 150K updates/s with ordinary senders

Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. Demand extrapolates total logical CPUs at the offer using the measured CPU cost. Scheduled p99 starts at intended arrival. Late means at least 500 µs. The offer is below the rate target.

| Stack | Policy | Verified K/s | Server µs | Kernel µs | Client µs | Demand | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Late % | Pass /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 149.989 | 6.20 | 5.02 | 8.94 | 2.27 | 416 | 299 | 659 | 1.9010 | — |
| Rill | W/N | 149.993 | 4.27 | 3.45 | 7.91 | 1.83 | 436 | 401 | 807 | 2.6753 | — |
| Rill | B/N | 149.989 | 4.23 | 3.37 | 7.67 | 1.78 | 416 | 389 | 819 | 2.3868 | — |

## Changing one endpoint at a time

Each count is the number of pairs in which the second policy had the lower value. Nine pairs per row match the stack, rate, client workload and round. Ties count toward neither policy. Switch columns use voluntary switches per verified update.

| Stack | First | Second | Server CPU | Client CPU | Server switches | Client switches | Scheduled p99 | Late fraction |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | W/N | 9 | 6 | 9 | 1 | 5 | 7 |
| Rill | N/N | B/N | 9 | 4 | 9 | 4 | 7 | 8 |
| Rill | B/N | W/N | 4 | 4 | 2 | 4 | 5 | 4 |

## Switches at 315K/s with ordinary senders

Voluntary and involuntary context switches per 1,000 verified updates are per-process medians. Unsent and outstanding count all three cutoffs. Misses sum over all replies. A sender can miss dispatch while waiting for earlier replies or waiting to run.

| Stack | Policy | Server voluntary | Server involuntary | Client voluntary | Client involuntary | Unsent | Outstanding | Late at dispatch | Newly late after dispatch |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 428.4 | 16.4 | 88.6 | 371.1 | 59968 | 83 | 1143586 | 49088 |
| Rill | W/N | 62.9 | 0.2 | 103.5 | 0.5 | 66 | 124 | 214448 | 26118 |
| Rill | B/N | 62.8 | 0.2 | 95.4 | 0.3 | 78 | 97 | 503337 | 46141 |

## Ordinary writes and pipelined GETs

Medians of three trials. Eight HTTP clients verify 1 MiB objects. Each of 24 Redis clients checks 16 replies per batch. Balance is the slowest client’s operation count as a percentage of the fastest in the same run.

| Stack | Policy | HTTP Gbit/s | Server µs/body | Client µs/body | p99 µs | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Batch p99 µs | Balance % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | N/N | 96.50 | 141.88 | 145.60 | 1333 | 58.0 | 6.679 | 277.7 | 320.9 | 109 | 96.0 |
| Rill | W/N | 117.22 | 115.37 | 136.28 | 1294 | 61.8 | 6.318 | 288.7 | 339.5 | 116 | 96.9 |
| Rill | B/N | 87.67 | 164.99 | 145.23 | 1528 | 83.8 | 6.584 | 279.6 | 327.6 | 113 | 95.0 |

## Server resident memory

Medians in MiB across three runs. WebSocket samples bracket the 315K/s workload with ordinary senders, from after warm-up through drain. HTTP and Redis show end-of-run RSS. These process snapshots exclude kernel socket buffers and do not measure allocations.

| Stack | Policy | WebSocket start | WebSocket end | HTTP end | Redis end |
|---|---:|---:|---:|---:|---:|
| Rill | N/N | 4.75 | 4.75 | 4.94 | 4.01 |
| Rill | W/N | 4.74 | 4.74 | 4.94 | 4.03 |
| Rill | B/N | 4.75 | 4.75 | 4.93 | 4.00 |
