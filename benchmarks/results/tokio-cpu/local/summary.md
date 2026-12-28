# Rill and Tokio on stateful WebSockets

Client CPUs 0,1. Server CPUs 2,3. Medians of three untraced trials. Rates at saturation include all replies. The 315K/s rate counts updates verified within the four-second schedule. CPU includes the drain. User and system costs use process counters. Component medians may not sum to the median total.

| Mode | Stack | k/s | Range k/s | Server cores | Server µs | Server user µs | Server system µs | Client cores | Client µs | Client system µs | Server voluntary switches / 1K | Client voluntary switches / 1K | From encode p99 µs | Scheduled p99 ms |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Saturated | rill | 281.15 | 271.73–303.25 | 1.49 | 4.94 | 0.66 | 4.27 | 1.82 | 6.33 | 5.73 | 114.8 | 21.9 | 279 | — |
| Saturated | tokio | 290.61 | 278.91–293.94 | 1.75 | 6.02 | 1.34 | 4.77 | 1.59 | 5.46 | 4.76 | 55.3 | 81.4 | 253 | — |
| 315K/s | rill | 232.55 | 218.84–235.43 | 1.26 | 5.94 | 0.74 | 5.13 | 1.64 | 6.98 | 6.25 | 189.8 | 85.8 | 199 | 1477.8 |
| 315K/s | tokio | 200.31 | 195.24–218.37 | 1.58 | 7.67 | 1.61 | 6.02 | 1.32 | 6.09 | 5.43 | 121.1 | 156.9 | 193 | 2130.6 |

## Saturation under strace

A separate attachment per server for 1.5 seconds. The counts include completed calls only. The two ends of the sampling window may split a request and reply. Tracing can change both scheduling and the number of events returned by epoll.

| Stack | 22 B receives | 18 B sends | Empty reads | Epoll calls | Events / call | Epoll / 1K sends | Epoll ctl | Futex calls |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| rill | 22636 | 22635 | 0 | 5788 | 3.91 | 255.7 | 0 | 0 |
| tokio | 24732 | 24731 | 0 | 1162 | 21.35 | 47.0 | 0 | 864 |

## Unpaced window control

Same executable hashes and CPU masks. Separate rotation of three runs with no profiler. Depth and refill are per sender.

| Depth | Refill | Stack | k/s | Range k/s | Server µs | Client µs | Server cores | Server voluntary switches / 1K | Client voluntary switches / 1K | p99 µs |
|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 16 | 1 | rill | 258.93 | 224.18–278.90 | 5.30 | 7.21 | 1.37 | 157.4 | 11.6 | 303 |
| 16 | 1 | tokio | 287.93 | 273.74–299.60 | 5.96 | 5.97 | 1.72 | 60.6 | 47.1 | 217 |
| 16 | 16 | rill | 226.74 | 210.97–231.50 | 5.39 | 7.39 | 1.22 | 203.1 | 72.9 | 188 |
| 16 | 16 | tokio | 208.52 | 202.35–223.69 | 7.60 | 6.46 | 1.58 | 120.2 | 152.2 | 176 |
| 64 | 1 | rill | 273.68 | 262.26–333.54 | 4.81 | 7.05 | 1.43 | 144.4 | 5.3 | 927 |
| 64 | 1 | tokio | 310.97 | 293.66–311.88 | 5.55 | 6.19 | 1.72 | 47.5 | 9.1 | 902 |
