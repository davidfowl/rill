# Native AOT startup and reply ownership

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

One listener, four worker and sender pairs, 16 outstanding slots per sender. All builds use speed optimization and wheel timers. The original startup is aot-speed-base. The other two use a lighter startup callback. Only aot-speed-reuse shares drained reply arrays. Launch policy is SCHED_BATCH.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed-base | 368.7 | 337.8–375.4 | 284 | 4.51 | 1.01 | 3.58 | 6.30 | 8.14 | — | 63 | 0.29 | 1.6 |
| aot-speed | 354.6 | 328.1–360.0 | 288 | 4.68 | 1.04 | 3.65 | 6.56 | 7.78 | — | 63 | 0.29 | 2.3 |
| aot-speed-reuse | 363.5 | 338.1–374.9 | 289 | 4.49 | 0.85 | 3.64 | 6.46 | 6.93 | — | 63 | 0.28 | 1.6 |

## Idle sessions with five-minute deadlines

| Build | RSS at 1, MiB | At 1,024 | At 4,096 | Range at 4,096 | Below 7 MiB |
|---|---:|---:|---:|---:|---:|
| aot-speed-base | 6.50 | 6.91 | 8.14 | 7.95–8.17 | 0/3 |
| aot-speed | 6.18 | 6.59 | 7.82 | 7.77–7.84 | 0/3 |
| aot-speed-reuse | 6.20 | 6.40 | 6.98 | 6.92–6.99 | 3/3 |

Each idle sweep uses another fresh server. Linux smaps measures all resident pages after 500 ms at each connection count. Every client verifies an update before measurement and a second one before close.

Server RSS is the process snapshot at the end of each trial.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
