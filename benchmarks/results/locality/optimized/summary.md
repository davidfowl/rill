# WebSocket comparison with sixteen slots per sender

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Each server shares one logical CPU with its sender. CPU totals sum the four processes. Launch policy is SCHED_BATCH. Rill uses the speed-optimized Native AOT host and hierarchical wheel. Each server runs the same compiled wire protocol.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed | 383.1 | 369.3–402.1 | 277 | 4.42 | 0.93 | 3.56 | 6.01 | 25.41 | — | 63 | 0.24 | 1.3 |
| tokio | 358.2 | 352.0–365.9 | 316 | 4.96 | 1.54 | 3.40 | 6.22 | 23.08 | — | 63 | 0.24 | 2.0 |
| cpp | 388.5 | 323.9–391.1 | 286 | 4.05 | 0.48 | 3.63 | 6.24 | 20.55 | — | 63 | 0.25 | 1.2 |

## Fixed arrival schedule

| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed | 300 | 300.0 | 300.0–300.0 | 8 | 71 | 0.17 | 318 | 31.890 | 32.104 | 10.14% | 4.50 | 8.82 | 1.7 |
| tokio | 300 | 294.6 | 284.8–299.9 | 21552 | 21616 | 122.97 | 601 | 137.800 | 138.000 | 62.14% | 5.71 | 7.83 | 7.1 |
| cpp | 300 | 300.0 | 300.0–300.0 | 10 | 74 | 0.24 | 320 | 29.155 | 29.363 | 11.63% | 4.16 | 9.08 | 1.6 |

Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.

Server RSS sums all four processes at the end of each trial. Shared mappings count separately for each process.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
