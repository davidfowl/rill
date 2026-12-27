# Native AOT code generation

Medians over 4 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Each server shares one logical CPU with its sender. CPU totals sum the four processes. Launch policy is SCHED_BATCH. Each sender has sixteen slots. Both builds use the hierarchical wheel.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot | 358.6 | 314.2–362.9 | 293 | 4.64 | 1.04 | 3.61 | 6.39 | 24.62 | — | 63 | 0.30 | 1.7 |
| aot-speed | 367.5 | 352.8–385.7 | 295 | 4.47 | 0.93 | 3.54 | 6.25 | 25.29 | — | 63 | 0.49 | 2.4 |

Server RSS sums all four processes at the end of each trial. Shared mappings count separately for each process.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
