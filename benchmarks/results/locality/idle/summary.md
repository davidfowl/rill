# Worker wakeups and CPU placement

Medians over 3 fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.

The split layout has two senders and two workers on disjoint CPUs, 32 slots per sender. The shared layout pins four workers and four senders to the same four CPUs, eight slots per sender. Probes are extra zero-timeout polls allowed after work.

## Saturation

| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Split, 0 probes | 228.6 | 152.5–230.9 | 1192 | 5.90 | 1.44 | 4.46 | 8.44 | 43.52 | 0.54 | 158 | 0.44 | 5.6 |
| Split, 4 probes | 212.5 | 184.6–244.3 | 1037 | 6.46 | 1.58 | 4.88 | 8.91 | 43.25 | 1.20 | 140 | 0.50 | 4.8 |
| Split, 16 probes | 186.8 | 122.3–234.1 | 2460 | 8.57 | 1.75 | 7.03 | 9.64 | 43.36 | 2.84 | 102 | 0.92 | 10.0 |
| Shared, shuffle | 218.4 | 181.5–226.9 | 488 | 7.03 | 1.53 | 5.61 | 9.40 | 44.71 | 0.41 | 222 | 131.96 | 2.8 |
| Shared, paired | 300.3 | 293.0–309.6 | 177 | 6.24 | 1.58 | 4.72 | 7.06 | 44.64 | 0.54 | 536 | 471.38 | 1.3 |

## Fixed arrival schedule

| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Shared, paired | 300 | 296.7 | 223.7–300.0 | 13363 | 13395 | 101.07 | 180 | 209.500 | 209.700 | 91.61% | 6.31 | 7.19 | 1.7 |
| Shared, paired | 330 | 273.6 | 258.2–281.3 | 225578 | 225610 | 841.28 | 211 | 832.900 | 833.000 | 99.96% | 6.70 | 7.54 | 2.2 |

Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.

Server RSS is the process snapshot at the end of each trial.

Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.
