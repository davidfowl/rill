# WebSocket event loop and connection placement

Medians over 6 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Four pinned sender and worker pairs, 16 outstanding slots per sender. All servers use one listener and the same compiled protocol. The four Rill variants share one speed-optimized Native AOT executable with reply reuse and wheel timers. Home groups slots by worker. Finish gives the returned level-triggered batch a turn before polling again. Launch policy is SCHED_BATCH.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| default | 371.4 | 359.3–389.2 | 266 | 4.39 | 0.86 | 3.54 | 6.28 | 6.94 | — | 63 | 0.25 | 1.1 |
| home | 367.5 | 317.9–386.2 | 301 | 4.43 | 0.81 | 3.63 | 6.43 | 6.93 | — | 63 | 0.23 | 1.1 |
| finish | 378.2 | 356.2–406.8 | 287 | 4.23 | 0.78 | 3.50 | 6.27 | 6.93 | — | 63 | 0.22 | 1.9 |
| both | 362.6 | 339.7–383.2 | 274 | 4.44 | 0.79 | 3.63 | 6.53 | 6.94 | — | 63 | 0.25 | 1.4 |
| tokio | 355.2 | 346.6–361.4 | 292 | 4.88 | 1.33 | 3.53 | 6.36 | 10.83 | — | 63 | 0.25 | 1.2 |
| cpp | 381.6 | 330.5–413.3 | 269 | 4.12 | 0.50 | 3.56 | 6.31 | 7.62 | — | 63 | 0.24 | 1.5 |

## Rill readiness counters over the whole process lifetime

The counters include admission, warm-up, verification and shutdown. Timed results exclude those phases. Repeats count readiness notifications that found the connection already queued.

| Configuration | Turns | Polls per 1,000 turns | Events per poll | Repeats | Repeats / events |
|---|---:|---:|---:|---:|---:|
| default | 2263599 | 133.15 | 11.21 | 1119852 | 33.1372% |
| home | 2211921 | 133.32 | 11.20 | 1094096 | 33.1351% |
| finish | 2282531 | 71.08 | 14.04 | 0 | 0.0000% |
| both | 2193072 | 71.43 | 13.97 | 0 | 0.0000% |

Server RSS is the process snapshot at the end of each trial.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
