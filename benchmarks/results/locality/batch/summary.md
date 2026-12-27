# Four independent single-worker WebSocket servers

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Each server shares one logical CPU with its sender. CPU totals sum the four processes. Launch policy is SCHED_BATCH. Each sender has eight outstanding slots.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 347.0 | 297.0–373.0 | 152 | 4.87 | 1.17 | 3.70 | 6.65 | 24.55 | — | 126 | 0.27 | 2.5 |
| match-tokio | 344.8 | 326.1–348.7 | 175 | 5.18 | 1.75 | 3.59 | 6.40 | 23.11 | — | 125 | 0.22 | 2.0 |
| match-cpp | 383.3 | 355.4–386.5 | 149 | 4.08 | 0.49 | 3.59 | 6.29 | 20.55 | — | 125 | 0.25 | 2.4 |

## Fixed arrival schedule

| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 330 | 328.1 | 288.2–328.4 | 7480 | 7512 | 45.18 | 152 | 124.600 | 124.700 | 91.48% | 5.11 | 7.07 | 2.3 |
| match-tokio | 330 | 316.2 | 273.5–329.8 | 55312 | 55344 | 288.86 | 181 | 284.600 | 284.700 | 95.04% | 5.53 | 6.97 | 1.8 |
| match-cpp | 330 | 317.8 | 310.8–330.0 | 48700 | 48732 | 229.24 | 150 | 224.900 | 225.000 | 49.84% | 4.63 | 7.82 | 0.8 |

Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.

Server RSS sums all four processes at the end of each trial. Shared mappings count separately for each process.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
