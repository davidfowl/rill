# Fixed and pooled WebSocket arrival schedules

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

One listener, four worker and sender pairs, 16 outstanding slots per sender, one shared parser. Each sender cycles through its own sockets. Fixed assigns every fourth arrival to the same sender. Pooled assigns each arrival to the next available sender. Launch policy is SCHED_BATCH.

## Fixed arrival schedule

| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed fixed | 300 | 300.0 | 299.8–300.0 | 12 | 75 | 0.33 | 341 | 26.859 | 27.072 (23.875–56.628) | 18.35% | 4.76 | 8.53 | 1.4 |
| aot-speed pooled | 300 | 300.0 | 300.0–300.0 | 0 | 64 | 0.12 | 345 | 3.714 | 3.957 (3.811–67.074) | 6.16% | 4.65 | 8.67 | 1.9 |
| tokio fixed | 300 | 300.0 | 300.0–300.0 | 16 | 80 | 0.18 | 343 | 17.575 | 17.788 (14.279–41.212) | 9.54% | 4.78 | 8.54 | 1.6 |
| tokio pooled | 300 | 300.0 | 299.1–300.0 | 2 | 66 | 0.24 | 305 | 21.281 | 21.493 (14.164–23.329) | 14.78% | 4.97 | 8.32 | 0.9 |
| cpp fixed | 300 | 300.0 | 297.6–300.0 | 7 | 66 | 0.20 | 330 | 138.100 | 138.300 (21.566–282.100) | 18.43% | 4.27 | 8.85 | 2.5 |
| cpp pooled | 300 | 300.0 | 299.8–300.0 | 5 | 69 | 0.33 | 335 | 15.924 | 16.137 (8.546–17.998) | 9.14% | 4.22 | 9.04 | 1.3 |

Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.

Parentheses give the full run range for scheduled p99.

## Updates at or above 500 µs from scheduled arrival

| Configuration | Late updates | Already late at dispatch | Share already late | Mean before dispatch, µs | Mean after dispatch, µs | Share of elapsed time before dispatch |
|---|---:|---:|---:|---:|---:|---:|
| aot-speed fixed | 220216 | 204605 | 92.91% | 8639.49 | 215.43 | 97.56% |
| aot-speed pooled | 73878 | 60691 | 83.04% | 1994.14 | 232.23 | 89.28% |
| tokio fixed | 114456 | 97923 | 85.56% | 5659.74 | 220.16 | 96.26% |
| tokio pooled | 177407 | 169860 | 95.75% | 6833.54 | 222.24 | 96.91% |
| cpp fixed | 221198 | 211390 | 91.94% | 33295.02 | 218.18 | 99.34% |
| cpp pooled | 109676 | 95908 | 87.59% | 5200.46 | 231.69 | 95.89% |

Both intervals refer to the same late updates. Percentages and per-update means are calculated per trial before taking medians. A trial without misses contributes zero. Time before dispatch includes waiting for earlier responses, scheduling delays and client work. Time after dispatch includes encoding, both TCP paths, server work and client verification.

## Per-session progress and CPU use

| Configuration | Fewest updates | Most updates | Fewest / most | Client cores | Server cores | Throttled ms |
|---|---:|---:|---:|---:|---:|---:|
| aot-speed fixed | 293 | 294 | 99.66% | 2.56 | 1.42 | 38.57 |
| aot-speed pooled | 287 | 297 | 96.31% | 2.60 | 1.39 | 9.96 |
| tokio fixed | 293 | 294 | 99.66% | 2.56 | 1.43 | 21.58 |
| tokio pooled | 289 | 296 | 97.64% | 2.49 | 1.49 | 69.89 |
| cpp fixed | 293 | 294 | 99.66% | 2.64 | 1.26 | 154.85 |
| cpp pooled | 290 | 297 | 97.64% | 2.71 | 1.27 | 9.74 |

The ratio compares the least and most active sessions within each paced run. CPU throttling is cgroup-wide and includes other processes in the same group.

Steal is the guest-wide fraction from Linux CPU accounting.
