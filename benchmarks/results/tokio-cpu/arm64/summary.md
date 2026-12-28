# Rill and Tokio on stateful WebSockets

Client CPUs 0,1. Server CPUs 2,3. Medians of three untraced trials. Rates at saturation include all replies. The 315K/s rate counts updates verified within the four-second schedule. CPU includes the drain. User and system costs use process counters. Component medians may not sum to the median total.

| Mode | Stack | k/s | Range k/s | Server cores | Server µs | Server user µs | Server system µs | Client cores | Client µs | Client system µs | Server voluntary switches / 1K | Client voluntary switches / 1K | From encode p99 µs | Scheduled p99 ms |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Saturated | rill | 216.04 | 211.42–226.33 | 1.56 | 7.16 | 0.68 | 6.50 | 1.99 | 9.21 | 8.45 | 151.9 | 0.3 | 178 | — |
| Saturated | tokio | 233.14 | 232.43–234.41 | 1.76 | 7.56 | 1.21 | 6.36 | 1.97 | 8.50 | 7.79 | 74.7 | 4.8 | 172 | — |
| 315K/s | rill | 204.67 | 197.79–204.91 | 1.51 | 7.37 | 0.71 | 6.67 | 1.87 | 9.10 | 8.37 | 140.5 | 38.0 | 141 | 2144.9 |
| 315K/s | tokio | 173.20 | 169.03–175.16 | 1.58 | 9.11 | 1.47 | 7.66 | 1.59 | 9.17 | 8.38 | 142.4 | 122.4 | 132 | 3224.2 |

## Saturation under strace

A separate attachment per server for 1.5 seconds. The counts include completed calls only. The two ends of the sampling window may split a request and reply. Tracing can change both scheduling and the number of events returned by epoll.

| Stack | 22 B receives | 18 B sends | Empty reads | Epoll calls | Events / call | Epoll / 1K sends | Epoll ctl | Futex calls |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| rill | 26145 | 26143 | 0 | 4699 | 5.57 | 179.7 | 0 | 0 |
| tokio | 23893 | 23894 | 0 | 1102 | 21.72 | 46.1 | 0 | 798 |

## CPU clock samples

Fraction of on-CPU samples by process in separate profiled trials. Kernel operations are identified by syscall ancestors on the sampled stack. The remaining kernel column includes interrupts and stacks without a recognized ancestor. User samples include runtime and application code.

| Offer | Stack | Process | Samples | User % | Kernel send % | Kernel receive % | Kernel epoll % | Kernel futex % | Other kernel % | Unresolved % |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Saturated | rill | server | 6052 | 9.4 | 58.5 | 13.0 | 13.8 | 0.0 | 5.3 | 0.0 |
| Saturated | rill | client | 7934 | 7.9 | 76.9 | 10.2 | 0.0 | 0.0 | 5.1 | 0.0 |
| Saturated | tokio | server | 6980 | 15.5 | 54.9 | 12.7 | 7.0 | 5.0 | 4.8 | 0.0 |
| Saturated | tokio | client | 7903 | 8.0 | 75.4 | 10.9 | 0.0 | 0.0 | 5.7 | 0.0 |
| 315000 | rill | server | 5962 | 9.7 | 59.6 | 12.9 | 12.8 | 0.0 | 5.0 | 0.0 |
| 315000 | rill | client | 7480 | 7.5 | 79.4 | 8.6 | 0.0 | 0.0 | 4.5 | 0.0 |
| 315000 | tokio | server | 6137 | 16.5 | 54.5 | 12.1 | 7.3 | 5.8 | 3.9 | 0.0 |
| 315000 | tokio | client | 6272 | 8.7 | 74.7 | 11.3 | 0.0 | 0.0 | 5.3 | 0.0 |
