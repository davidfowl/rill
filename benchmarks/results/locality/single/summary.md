# Single-process WebSocket comparison

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Each server uses one listener and four pinned workers. Each worker shares a CPU with one sender. Rill uses speed-optimized Native AOT and the hierarchical wheel. All peers use the same compiled parser. Launch policy is SCHED_BATCH.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed | 360.3 | 309.2–378.3 | 302 | 4.65 | 1.02 | 3.63 | 6.37 | 8.11 | — | 63 | 0.31 | 1.2 |
| tokio | 353.5 | 312.6–353.8 | 264 | 4.87 | 1.37 | 3.54 | 6.43 | 10.81 | — | 63 | 0.29 | 1.0 |
| cpp | 392.3 | 331.4–394.1 | 268 | 4.02 | 0.46 | 3.56 | 6.16 | 7.62 | — | 63 | 0.22 | 1.7 |

## Fixed arrival schedule

| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed | 300 | 300.0 | 300.0–300.0 | 19 | 83 | 0.16 | 311 | 44.977 | 45.190 (29.487–46.345) | 21.95% | 4.80 | 8.43 | 0.8 |
| tokio | 300 | 300.0 | 300.0–300.0 | 7 | 64 | 0.23 | 328 | 26.699 | 26.912 (17.910–30.767) | 8.02% | 4.62 | 8.70 | 1.6 |
| cpp | 300 | 300.0 | 299.9–300.0 | 7 | 68 | 0.23 | 351 | 30.900 | 31.113 (16.148–41.033) | 11.73% | 4.04 | 9.27 | 1.7 |

Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.

Parentheses give the full run range for scheduled p99.

## Updates at or above 500 µs from scheduled arrival

| Configuration | Late updates | Already late at dispatch | Share already late | Mean before dispatch, µs | Mean after dispatch, µs | Share of elapsed time before dispatch |
|---|---:|---:|---:|---:|---:|---:|
| aot-speed | 263374 | 251098 | 95.34% | 11301.95 | 214.34 | 98.15% |
| tokio | 96212 | 85217 | 89.57% | 9325.80 | 219.05 | 97.69% |
| cpp | 140755 | 129106 | 88.42% | 6841.56 | 218.50 | 96.85% |

Both intervals refer to the same late updates. Percentages and per-update means are calculated per trial before taking medians. A trial without misses contributes zero. Time before dispatch includes waiting for earlier responses, scheduling delays and client work. Time after dispatch includes encoding, both TCP paths, server work and client verification.

## Per-session progress and CPU use

| Configuration | Fewest updates | Most updates | Fewest / most | Client cores | Server cores | Throttled ms |
|---|---:|---:|---:|---:|---:|---:|
| aot-speed | 293 | 294 | 99.66% | 2.53 | 1.44 | 88.45 |
| tokio | 293 | 294 | 99.66% | 2.61 | 1.38 | 8.93 |
| cpp | 293 | 294 | 99.66% | 2.78 | 1.21 | 3.38 |

The ratio compares the least and most active sessions within each paced run. CPU throttling is cgroup-wide and includes other processes in the same group.

Server RSS is the process snapshot at the end of each trial.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
