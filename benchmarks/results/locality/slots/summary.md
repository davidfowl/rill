# Connection slot placement

Medians over 4 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Four worker and sender pairs share CPUs in one server process. Both settings use the same speed-optimized Native AOT binary, wheel timers and 16 outstanding slots per sender. Launch policy is SCHED_BATCH.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Admission order | 350.4 | 345.9–357.4 | 273 | 4.73 | 1.09 | 3.69 | 6.63 | 8.12 | — | 63 | 0.24 | 1.2 |
| Grouped by home worker | 367.7 | 351.4–382.8 | 282 | 4.52 | 1.01 | 3.52 | 6.32 | 8.10 | — | 63 | 0.23 | 1.5 |

Server RSS is the process snapshot at the end of each trial.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
