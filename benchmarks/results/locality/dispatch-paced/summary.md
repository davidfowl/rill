# WebSocket polling at 300K scheduled arrivals per second

Medians over 4 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Four pinned sender and worker pairs, one listener and the same compiled protocol. Each sender keeps up to 16 outstanding requests. Both Rill rows use the same speed-optimized Native AOT build with wheel timers and reuse of drained replies. Finish allows one turn per event before checking epoll again, with a minimum of eight turns. Launch policy is SCHED_BATCH.

## Rill readiness counters over the whole process lifetime

The counters include admission, warm-up, verification and shutdown. Timed results exclude those phases. Repeats count readiness notifications that found the connection already queued.

| Configuration | Turns | Polls per 1,000 turns | Events per poll | Repeats | Repeats / events |
|---|---:|---:|---:|---:|---:|
| default | 1937505 | 134.49 | 11.09 | 957001 | 33.1095% |
| finish | 1850280 | 73.10 | 13.65 | 0 | 0.0000% |

## Fixed arrival schedule

| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| default | 300 | 300.0 | 299.9–300.0 | 9 | 72 | 0.42 | 388 | 50.694 | 50.907 (19.079–90.770) | 25.48% | 4.59 | 8.70 | 2.1 |
| finish | 300 | 300.0 | 300.0–300.0 | 4 | 65 | 0.14 | 348 | 25.282 | 25.496 (17.065–71.133) | 16.72% | 4.58 | 8.72 | 1.3 |
| tokio | 300 | 300.0 | 300.0–300.0 | 6 | 69 | 0.20 | 368 | 33.386 | 33.599 (14.098–118.000) | 21.58% | 5.05 | 8.20 | 2.3 |
| cpp | 300 | 295.8 | 291.4–300.0 | 16931 | 16995 | 78.06 | 453 | 153.248 | 153.454 (27.027–258.000) | 58.24% | 5.01 | 8.36 | 3.8 |

Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.

Parentheses give the full run range for scheduled p99.

## Updates at or above 500 µs from scheduled arrival

| Configuration | Late updates | Already late at dispatch | Share already late | Mean before dispatch, µs | Mean after dispatch, µs | Share of elapsed time before dispatch |
|---|---:|---:|---:|---:|---:|---:|
| default | 305752 | 295795 | 96.38% | 15246.48 | 214.22 | 98.61% |
| finish | 200682 | 184847 | 93.06% | 8404.89 | 215.01 | 97.34% |
| tokio | 258929 | 240777 | 92.90% | 9745.49 | 215.32 | 97.50% |
| cpp | 698827 | 685709 | 98.00% | 48282.80 | 216.98 | 99.34% |

Both intervals refer to the same late updates. Percentages and per-update means are calculated per trial before taking medians. A trial without misses contributes zero. Time before dispatch includes waiting for earlier responses, scheduling delays and client work. Time after dispatch includes encoding, both TCP paths, server work and client verification.

## Per-session progress and CPU use

| Configuration | Fewest updates | Most updates | Fewest / most | Client cores | Server cores | Throttled ms |
|---|---:|---:|---:|---:|---:|---:|
| default | 293 | 294 | 99.66% | 2.61 | 1.38 | 12.81 |
| finish | 293 | 294 | 99.66% | 2.62 | 1.37 | 7.19 |
| tokio | 293 | 294 | 99.66% | 2.46 | 1.51 | 7.29 |
| cpp | 293 | 294 | 99.66% | 2.45 | 1.47 | 78.47 |

The ratio compares the least and most active sessions within each paced run. CPU throttling is cgroup-wide and includes other processes in the same group.

Server RSS is the process snapshot at the end of each trial.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
