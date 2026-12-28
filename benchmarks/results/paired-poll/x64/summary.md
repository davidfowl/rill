# Stateful WebSocket updates with two workers

Three fresh processes per row. Each value is the median after normalizing each trial. Stock is the normal Native AOT speed binary. The last six profiles use a separate diagnostic build with poll and GC counters. Both use server GC, the wheel and full ready batches.

Saturation refills one slot at a time. The 315K/s schedule refills groups of 16 and counts replies verified by four seconds. CPU cost includes draining every dispatched request. The first p99 starts at dispatch. The schedule p99 includes late dispatch. Passes count individual scheduled runs over 300K verified/s with server CPU under 4.5 µs/update and schedule p99 under 500 µs.

| Offer | Profile | k/s | Range | Server cores | CPU µs | System µs | Client cores | Client µs | p99 µs | Schedule p99 ms | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Saturated | stock | 227.99 | 227.03–228.68 | 1.82 | 7.97 | 7.16 | 1.99 | 8.74 | 166 | — | — |
| Saturated | tokio | 208.79 | 207.60–209.56 | 1.83 | 8.78 | 7.11 | 1.84 | 8.80 | 200 | — | — |
| Saturated | cpp | 224.67 | 210.81–227.17 | 1.79 | 7.99 | 7.39 | 1.97 | 8.78 | 247 | — | — |
| Saturated | level | 218.71 | 212.48–227.55 | 1.76 | 8.05 | 7.21 | 1.96 | 8.95 | 261 | — | — |
| Saturated | edge | 227.40 | 226.14–227.78 | 1.85 | 8.13 | 7.23 | 1.99 | 8.75 | 174 | — | — |
| Saturated | short | 221.89 | 216.47–222.32 | 1.77 | 7.95 | 7.13 | 1.99 | 8.95 | 180 | — | — |
| Saturated | pair-level | 228.66 | 227.72–229.41 | 1.93 | 8.45 | 7.44 | 1.98 | 8.68 | 162 | — | — |
| Saturated | pair-edge | 226.22 | 225.32–229.01 | 1.89 | 8.37 | 7.33 | 1.99 | 8.79 | 172 | — | — |
| Saturated | pair-short | 228.21 | 221.04–229.16 | 1.85 | 8.11 | 7.16 | 1.99 | 8.74 | 166 | — | — |
| 315K/s | stock | 187.21 | 185.77–188.74 | 1.55 | 8.28 | 7.40 | 1.74 | 9.32 | 135 | 2666.50 | 0/3 |
| 315K/s | tokio | 161.27 | 155.70–161.28 | 1.61 | 9.95 | 7.79 | 1.48 | 9.15 | 128 | 3758.20 | 0/3 |
| 315K/s | cpp | 187.36 | 185.80–187.66 | 1.55 | 8.25 | 7.57 | 1.74 | 9.29 | 135 | 2682.60 | 0/3 |
| 315K/s | level | 183.49 | 177.67–185.24 | 1.54 | 8.28 | 7.42 | 1.75 | 9.41 | 136 | 2763.50 | 0/3 |
| 315K/s | edge | 181.34 | 171.30–181.65 | 1.55 | 8.52 | 7.55 | 1.71 | 9.39 | 136 | 2881.50 | 0/3 |
| 315K/s | short | 187.68 | 186.13–187.94 | 1.54 | 8.14 | 7.25 | 1.76 | 9.32 | 134 | 2646.70 | 0/3 |
| 315K/s | pair-level | 179.11 | 171.80–180.36 | 1.77 | 9.77 | 8.36 | 1.66 | 9.18 | 130 | 2929.10 | 0/3 |
| 315K/s | pair-edge | 178.97 | 169.31–180.16 | 1.61 | 8.91 | 7.72 | 1.67 | 9.32 | 133 | 2953.70 | 0/3 |
| 315K/s | pair-short | 183.88 | 182.77–184.00 | 1.59 | 8.55 | 7.51 | 1.72 | 9.28 | 134 | 2759.60 | 0/3 |

## Work per 1,000 verified updates

Wait counts entries to the native poller. Worker polls include inbox-only visits and monitor waits. Events are delivered after merging. Forwarded includes merged notifications. Blocks count would-block I/O returns.

| Offer | Profile | Wait | Worker polls | Events | Blocks | Forwarded | Merged | Monitor waits |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Saturated | level | 430.1 | 430.1 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Saturated | edge | 357.6 | 357.6 | 1000.0 | 1000.0 | 0.0 | 0.0 | 0.0 |
| Saturated | short | 454.8 | 454.8 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Saturated | pair-level | 378.9 | 536.7 | 1338.7 | 338.7 | 2012.2 | 1169.0 | 28.5 |
| Saturated | pair-edge | 264.6 | 410.7 | 1000.0 | 1000.0 | 506.2 | 0.0 | 23.9 |
| Saturated | pair-short | 342.1 | 539.1 | 1000.0 | 0.0 | 503.0 | 0.0 | 36.2 |
| 315K/s | level | 500.4 | 500.4 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | edge | 468.5 | 468.5 | 1000.0 | 1000.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | short | 503.6 | 503.6 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | pair-level | 1198.0 | 1462.2 | 1339.7 | 339.7 | 3305.7 | 2457.5 | 68.9 |
| 315K/s | pair-edge | 326.5 | 541.3 | 1000.0 | 1000.0 | 501.1 | 0.0 | 63.6 |
| 315K/s | pair-short | 346.7 | 570.5 | 1000.0 | 0.0 | 504.7 | 0.0 | 66.8 |

## Memory, fairness and context switches

RSS is sampled after active traffic. Fairness is the least active session’s count divided by the most active one’s, excluding four idle sessions. Switches are voluntary per 1,000 verified updates.

| Offer | Profile | RSS MiB | Fairness % | Server switches | Client switches |
|---|---|---:|---:|---:|---:|
| Saturated | stock | 5.99 | 98.67 | 57.6 | 0.8 |
| Saturated | tokio | 9.79 | 99.02 | 49.8 | 54.1 |
| Saturated | cpp | 7.18 | 99.10 | 60.5 | 1.6 |
| Saturated | level | 6.04 | 99.07 | 64.0 | 2.2 |
| Saturated | edge | 5.95 | 96.46 | 44.6 | 1.2 |
| Saturated | short | 6.05 | 98.62 | 69.6 | 0.8 |
| Saturated | pair-level | 6.09 | 97.36 | 31.7 | 0.3 |
| Saturated | pair-edge | 6.15 | 99.10 | 51.2 | 0.6 |
| Saturated | pair-short | 6.13 | 98.22 | 75.1 | 0.1 |
| 315K/s | stock | 6.03 | 99.35 | 107.6 | 89.7 |
| 315K/s | tokio | 9.80 | 99.35 | 151.4 | 156.5 |
| 315K/s | cpp | 7.25 | 99.35 | 108.1 | 89.1 |
| 315K/s | level | 6.02 | 99.35 | 110.9 | 88.0 |
| 315K/s | edge | 6.04 | 99.35 | 101.7 | 103.2 |
| 315K/s | short | 5.96 | 98.71 | 111.5 | 85.0 |
| 315K/s | pair-level | 6.14 | 99.35 | 96.5 | 111.7 |
| 315K/s | pair-edge | 6.16 | 99.03 | 120.3 | 116.3 |
| 315K/s | pair-short | 6.14 | 98.71 | 126.6 | 101.6 |

## Diagnostic GC counters

Totals across 36 measured windows and 38862437 replies. Each positive control recorded at least 4120 bytes outside its measured interval.

| Allocated bytes | Gen 0 | Gen 1 | Gen 2 | Pause ticks |
|---:|---:|---:|---:|---:|
| 120 | 0 | 0 | 0 | 0 |

[Placement and binary hashes](manifest.txt) · [All trials](pressure.csv) · [Poll and allocation deltas](poll.csv)
