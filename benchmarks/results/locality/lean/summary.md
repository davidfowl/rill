# Optimized WebSocket comparison with reply reuse

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

One listener and four pinned worker and sender pairs. All three runtimes execute the same compiled protocol. Rill uses speed-optimized Native AOT, a wheel and per-worker reuse of drained output buffers. Tokio and C++ keep a reply array per connection. Launch policy is SCHED_BATCH.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed-reuse | 312.8 | 302.8–348.2 | 343 | 5.32 | 0.95 | 4.36 | 7.40 | 6.93 | — | 63 | 0.32 | 1.3 |
| tokio | 343.9 | 342.3–367.3 | 296 | 5.00 | 1.37 | 3.61 | 6.56 | 10.70 | — | 63 | 0.27 | 1.5 |
| cpp | 321.8 | 289.0–390.3 | 383 | 4.94 | 0.47 | 4.47 | 7.41 | 7.62 | — | 63 | 0.32 | 2.5 |

## Fixed arrival schedule

| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed-reuse | 300 | 300.0 | 300.0–300.0 | 4 | 68 | 0.21 | 347 | 73.686 | 73.899 (29.729–203.400) | 23.34% | 4.59 | 8.65 | 2.7 |
| tokio | 300 | 299.9 | 299.9–300.0 | 179 | 229 | 2.03 | 340 | 27.188 | 27.402 (15.772–53.995) | 23.06% | 5.04 | 8.22 | 1.7 |
| cpp | 300 | 300.0 | 300.0–300.0 | 3 | 65 | 0.17 | 356 | 28.203 | 28.415 (10.977–102.100) | 12.85% | 4.18 | 9.11 | 2.1 |

Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.

Parentheses give the full run range for scheduled p99.

## Updates at or above 500 µs from scheduled arrival

| Configuration | Late updates | Already late at dispatch | Share already late | Mean before dispatch, µs | Mean after dispatch, µs | Share of elapsed time before dispatch |
|---|---:|---:|---:|---:|---:|---:|
| aot-speed-reuse | 280126 | 271043 | 96.76% | 24406.28 | 214.16 | 99.13% |
| tokio | 276778 | 262751 | 94.68% | 9535.35 | 214.85 | 97.80% |
| cpp | 154212 | 142294 | 92.27% | 10278.26 | 217.01 | 97.93% |

Both intervals refer to the same late updates. Percentages and per-update means are calculated per trial before taking medians. A trial without misses contributes zero. Time before dispatch includes waiting for earlier responses, scheduling delays and client work. Time after dispatch includes encoding, both TCP paths, server work and client verification.

## Per-session progress and CPU use

| Configuration | Fewest updates | Most updates | Fewest / most | Client cores | Server cores | Throttled ms |
|---|---:|---:|---:|---:|---:|---:|
| aot-speed-reuse | 293 | 294 | 99.66% | 2.59 | 1.38 | 101.89 |
| tokio | 293 | 294 | 99.66% | 2.46 | 1.51 | 28.27 |
| cpp | 293 | 294 | 99.66% | 2.73 | 1.25 | 20.52 |

The ratio compares the least and most active sessions within each paced run. CPU throttling is cgroup-wide and includes other processes in the same group.

Server RSS is the process snapshot at the end of each trial.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
