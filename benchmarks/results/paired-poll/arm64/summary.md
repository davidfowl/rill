# Stateful WebSocket updates with two workers

Three fresh processes per row. Each value is the median after normalizing each trial. Stock is the normal Native AOT speed binary. The last six profiles use a separate diagnostic build with poll and GC counters. Both use server GC, the wheel and full ready batches.

Saturation refills one slot at a time. The 315K/s schedule refills groups of 16 and counts replies verified by four seconds. CPU cost includes draining every dispatched request. The first p99 starts at dispatch. The schedule p99 includes late dispatch. Passes count individual scheduled runs over 300K verified/s with server CPU under 4.5 µs/update and schedule p99 under 500 µs.

| Offer | Profile | k/s | Range | Server cores | CPU µs | System µs | Client cores | Client µs | p99 µs | Schedule p99 ms | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Saturated | stock | 234.11 | 228.43–237.65 | 1.55 | 6.71 | 6.05 | 1.99 | 8.50 | 166 | — | — |
| Saturated | tokio | 256.48 | 252.58–260.66 | 1.78 | 6.94 | 5.90 | 1.97 | 7.70 | 155 | — | — |
| Saturated | cpp | 232.00 | 230.88–240.11 | 1.48 | 6.38 | 6.02 | 1.99 | 8.60 | 164 | — | — |
| Saturated | level | 238.55 | 236.24–243.09 | 1.58 | 6.63 | 5.89 | 1.99 | 8.35 | 166 | — | — |
| Saturated | edge | 242.74 | 231.94–261.98 | 1.63 | 6.71 | 5.93 | 1.99 | 8.21 | 160 | — | — |
| Saturated | short | 232.19 | 231.11–239.98 | 1.55 | 6.57 | 5.91 | 1.99 | 8.59 | 163 | — | — |
| Saturated | pair-level | 253.41 | 251.45–268.21 | 1.89 | 7.47 | 6.30 | 1.99 | 7.86 | 151 | — | — |
| Saturated | pair-edge | 240.33 | 235.60–242.25 | 1.77 | 7.39 | 6.37 | 1.99 | 8.28 | 161 | — | — |
| Saturated | pair-short | 239.12 | 231.08–245.16 | 1.72 | 7.21 | 6.22 | 1.99 | 8.34 | 158 | — | — |
| 315K/s | stock | 242.35 | 235.15–243.41 | 1.57 | 6.53 | 5.93 | 1.84 | 7.62 | 116 | 1209.90 | 0/3 |
| 315K/s | tokio | 194.77 | 194.69–200.43 | 1.59 | 8.05 | 6.75 | 1.63 | 8.13 | 117 | 2383.30 | 0/3 |
| 315K/s | cpp | 243.01 | 240.48–248.01 | 1.53 | 6.29 | 5.94 | 1.88 | 7.79 | 118 | 1165.20 | 0/3 |
| 315K/s | level | 233.58 | 229.92–235.36 | 1.54 | 6.61 | 5.97 | 1.86 | 7.97 | 122 | 1379.20 | 0/3 |
| 315K/s | edge | 232.58 | 231.08–232.69 | 1.57 | 6.75 | 5.99 | 1.82 | 7.87 | 120 | 1406.40 | 0/3 |
| 315K/s | short | 236.33 | 232.57–239.62 | 1.54 | 6.48 | 5.82 | 1.87 | 7.86 | 121 | 1275.80 | 0/3 |
| 315K/s | pair-level | 210.34 | 208.68–214.07 | 1.78 | 8.38 | 7.11 | 1.71 | 8.18 | 121 | 1954.60 | 0/3 |
| 315K/s | pair-edge | 208.32 | 203.20–209.28 | 1.62 | 7.74 | 6.71 | 1.69 | 8.11 | 121 | 2007.50 | 0/3 |
| 315K/s | pair-short | 215.58 | 214.00–219.97 | 1.61 | 7.43 | 6.48 | 1.76 | 8.11 | 123 | 1814.40 | 0/3 |

## Work per 1,000 verified updates

Wait counts entries to the native poller. Worker polls include inbox-only visits and monitor waits. Events are delivered after merging. Forwarded includes merged notifications. Blocks count would-block I/O returns.

| Offer | Profile | Wait | Worker polls | Events | Blocks | Forwarded | Merged | Monitor waits |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Saturated | level | 600.4 | 600.4 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Saturated | edge | 572.2 | 572.2 | 1000.0 | 1000.0 | 0.0 | 0.0 | 0.0 |
| Saturated | short | 614.4 | 614.4 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Saturated | pair-level | 959.6 | 1203.7 | 1374.5 | 374.5 | 3337.9 | 2455.3 | 41.5 |
| Saturated | pair-edge | 391.2 | 625.8 | 1000.0 | 1000.0 | 504.0 | 0.0 | 46.1 |
| Saturated | pair-short | 423.8 | 684.9 | 1000.0 | 0.0 | 503.3 | 0.0 | 58.2 |
| 315K/s | level | 528.1 | 528.1 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | edge | 513.2 | 513.2 | 1000.0 | 1000.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | short | 537.8 | 537.8 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | pair-level | 1465.7 | 1708.1 | 1355.2 | 355.2 | 4559.4 | 3701.9 | 57.1 |
| 315K/s | pair-edge | 322.2 | 524.8 | 1000.0 | 1000.0 | 502.4 | 0.0 | 56.5 |
| 315K/s | pair-short | 354.4 | 573.2 | 1000.0 | 0.0 | 500.1 | 0.0 | 62.9 |

## Memory, fairness and context switches

RSS is sampled after active traffic. Fairness is the least active session’s count divided by the most active one’s, excluding four idle sessions. Switches are voluntary per 1,000 verified updates.

| Offer | Profile | RSS MiB | Fairness % | Server switches | Client switches |
|---|---|---:|---:|---:|---:|
| Saturated | stock | 5.30 | 97.45 | 149.8 | 0.4 |
| Saturated | tokio | 9.20 | 96.81 | 71.4 | 5.6 |
| Saturated | cpp | 6.75 | 98.25 | 183.6 | 0.1 |
| Saturated | level | 5.35 | 97.10 | 140.7 | 0.9 |
| Saturated | edge | 5.36 | 98.45 | 121.8 | 0.4 |
| Saturated | short | 5.36 | 97.38 | 153.7 | 0.2 |
| Saturated | pair-level | 5.46 | 98.39 | 40.6 | 0.2 |
| Saturated | pair-edge | 5.46 | 98.31 | 107.2 | 0.1 |
| Saturated | pair-short | 5.46 | 96.52 | 132.3 | 0.1 |
| 315K/s | stock | 5.30 | 98.71 | 108.6 | 50.5 |
| 315K/s | tokio | 9.19 | 98.71 | 132.1 | 109.9 |
| 315K/s | cpp | 6.75 | 98.07 | 130.8 | 34.2 |
| 315K/s | level | 5.37 | 98.71 | 120.3 | 43.1 |
| 315K/s | edge | 5.36 | 98.71 | 113.9 | 54.4 |
| 315K/s | short | 5.36 | 99.03 | 126.2 | 39.3 |
| 315K/s | pair-level | 5.46 | 96.49 | 74.3 | 100.6 |
| 315K/s | pair-edge | 5.46 | 98.07 | 114.7 | 104.3 |
| 315K/s | pair-short | 5.46 | 97.44 | 127.5 | 83.3 |

## Diagnostic GC counters

Totals across 36 measured windows and 40138082 replies. Each positive control recorded at least 4120 bytes outside its measured interval.

| Allocated bytes | Gen 0 | Gen 1 | Gen 2 | Pause ticks |
|---:|---:|---:|---:|---:|
| 120 | 0 | 0 | 0 | 0 |

[Placement and binary hashes](manifest.txt) · [All trials](pressure.csv) · [Poll and allocation deltas](poll.csv)
