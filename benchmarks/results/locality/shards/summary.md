# Four independent single-worker WebSocket servers

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

Each server shares one logical CPU with its sender. CPU totals sum the four processes. Launch policy is inherited. Each sender has eight outstanding slots.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 316.3 | 281.5–340.0 | 194 | 5.94 | 1.49 | 4.44 | 6.69 | 24.55 | — | 532 | 467.68 | 2.8 |
| match-tokio | 258.0 | 257.8–307.6 | 203 | 7.31 | 2.05 | 5.08 | 8.17 | 23.10 | — | 415 | 332.78 | 1.1 |
| match-cpp | 302.6 | 297.8–312.4 | 161 | 6.23 | 0.86 | 5.30 | 6.94 | 20.55 | — | 800 | 772.53 | 1.0 |

## Fixed arrival schedule

| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 330 | 307.7 | 257.4–327.3 | 89232 | 89264 | 346.28 | 197 | 344.000 | 344.100 | 100.00% | 6.07 | 6.81 | 3.1 |
| match-tokio | 330 | 296.5 | 233.4–307.7 | 134096 | 134128 | 461.14 | 203 | 457.300 | 457.400 | 100.00% | 6.36 | 7.04 | 2.0 |
| match-cpp | 330 | 313.2 | 303.5–314.1 | 66992 | 67024 | 257.93 | 164 | 291.000 | 291.100 | 99.82% | 6.01 | 6.70 | 1.3 |

Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.

Server RSS sums all four processes at the end of each trial. Shared mappings count separately for each process.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
