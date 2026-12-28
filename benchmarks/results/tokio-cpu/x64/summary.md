# Rill and Tokio on stateful WebSockets

Client CPUs 0,1. Server CPUs 2,3. Medians of three untraced trials. Rates at saturation include all replies. The 315K/s rate counts updates verified within the four-second schedule. CPU includes the drain. User and system costs use process counters. Component medians may not sum to the median total.

| Mode | Stack | k/s | Range k/s | Server cores | Server µs | Server user µs | Server system µs | Client cores | Client µs | Client system µs | Server voluntary switches / 1K | Client voluntary switches / 1K | From encode p99 µs | Scheduled p99 ms |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Saturated | rill | 211.83 | 202.37–212.10 | 1.88 | 8.86 | 0.83 | 8.07 | 1.98 | 9.36 | 8.68 | 44.6 | 1.6 | 187 | — |
| Saturated | tokio | 204.22 | 195.93–205.52 | 1.90 | 9.33 | 1.31 | 8.02 | 1.93 | 9.47 | 8.72 | 36.3 | 27.3 | 202 | — |
| 315K/s | rill | 176.58 | 175.81–176.98 | 1.64 | 9.32 | 0.83 | 8.44 | 1.76 | 9.99 | 9.25 | 99.6 | 104.8 | 145 | 3112.0 |
| 315K/s | tokio | 159.18 | 157.87–159.30 | 1.71 | 10.68 | 1.81 | 8.90 | 1.57 | 9.80 | 9.05 | 131.1 | 143.1 | 139 | 3848.0 |

## Saturation under strace

A separate attachment per server for 1.5 seconds. The counts include completed calls only. The two ends of the sampling window may split a request and reply. Tracing can change both scheduling and the number of events returned by epoll.

| Stack | 22 B receives | 18 B sends | Empty reads | Epoll calls | Events / call | Epoll / 1K sends | Epoll ctl | Futex calls |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| rill | 24744 | 24742 | 0 | 4559 | 5.43 | 184.3 | 0 | 0 |
| tokio | 25721 | 25720 | 0 | 1213 | 21.23 | 47.2 | 0 | 740 |

## CPU clock samples

Fraction of on-CPU samples by process in separate profiled trials. Kernel operations are identified by syscall ancestors on the sampled stack. The remaining kernel column includes interrupts and stacks without a recognized ancestor. User samples include runtime and application code.

| Offer | Stack | Process | Samples | User % | Kernel send % | Kernel receive % | Kernel epoll % | Kernel futex % | Other kernel % | Unresolved % |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Saturated | rill | server | 7491 | 8.6 | 66.6 | 11.2 | 7.7 | 0.0 | 5.8 | 0.0 |
| Saturated | rill | client | 7942 | 7.2 | 78.6 | 10.1 | 0.0 | 0.0 | 4.1 | 0.0 |
| Saturated | tokio | server | 7615 | 15.0 | 66.0 | 10.2 | 3.2 | 1.5 | 4.1 | 0.0 |
| Saturated | tokio | client | 7789 | 7.5 | 78.2 | 10.4 | 0.0 | 0.0 | 3.9 | 0.0 |
| 315000 | rill | server | 6209 | 9.3 | 65.9 | 10.6 | 9.4 | 0.0 | 4.8 | 0.0 |
| 315000 | rill | client | 6834 | 7.4 | 77.0 | 11.7 | 0.0 | 0.0 | 3.9 | 0.0 |
| 315000 | tokio | server | 6533 | 16.5 | 62.0 | 9.9 | 3.9 | 3.9 | 3.8 | 0.0 |
| 315000 | tokio | client | 6227 | 8.0 | 76.9 | 11.5 | 0.0 | 0.0 | 3.6 | 0.0 |

## Process tracepoint counters

Server syscall entries in a separate 1.5-second perf stat interval. Normalization uses the same interval’s sendto entry count.

| Offer | Stack | Send entries | Receives / 1K | Epoll / 1K | Futex / 1K |
|---|---|---:|---:|---:|---:|
| Saturated | rill | 168237 | 1000.00 | 323.03 | 0.04 |
| Saturated | tokio | 298902 | 1000.00 | 67.81 | 58.95 |
| 315000 | rill | 251126 | 999.99 | 447.93 | 0.00 |
| 315000 | tokio | 226880 | 1000.00 | 230.52 | 171.31 |
