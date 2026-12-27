# Timer index and sender window

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Each server shares one logical CPU with its sender. CPU totals sum the four processes. Launch policy is SCHED_BATCH. Window sizes are per sender. Both timer indexes use the same Native AOT binary.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot × 8 | 345.4 | 344.2–350.2 | 138 | 4.89 | 1.21 | 3.68 | 6.66 | 24.51 | — | 126 | 0.24 | 0.8 |
| match-aot-wheel × 8 | 341.2 | 301.1–361.3 | 156 | 4.86 | 1.08 | 3.69 | 6.84 | 24.61 | — | 126 | 0.25 | 1.2 |
| match-aot × 16 | 352.3 | 283.3–354.1 | 275 | 4.89 | 1.20 | 3.70 | 6.45 | 24.54 | — | 63 | 0.25 | 1.1 |
| match-aot-wheel × 16 | 353.4 | 353.2–367.3 | 258 | 4.73 | 1.08 | 3.64 | 6.53 | 24.56 | — | 63 | 0.23 | 1.4 |

Server RSS sums all four processes at the end of each trial. Shared mappings count separately for each process.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
