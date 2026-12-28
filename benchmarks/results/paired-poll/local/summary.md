# Stateful WebSocket updates with two workers

Three fresh processes per row. Each value is the median after normalizing each trial. Stock is the normal Native AOT speed binary. The last six profiles use a separate diagnostic build with poll and GC counters. Both use server GC, the wheel and full ready batches.

Saturation refills one slot at a time. The 315K/s schedule refills groups of 16 and counts replies verified by four seconds. CPU cost includes draining every dispatched request. The first p99 starts at dispatch. The schedule p99 includes late dispatch. Passes count individual scheduled runs over 300K verified/s with server CPU under 4.5 µs/update and schedule p99 under 500 µs.

| Offer | Profile | k/s | Range | Server cores | CPU µs | System µs | Client cores | Client µs | p99 µs | Schedule p99 ms | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Saturated | stock | 310.19 | 292.61–330.82 | 1.45 | 4.49 | 3.80 | 1.86 | 6.01 | 259 | — | — |
| Saturated | tokio | 308.08 | 280.71–313.30 | 1.73 | 5.53 | 4.22 | 1.65 | 5.39 | 256 | — | — |
| Saturated | cpp | 313.35 | 271.44–358.50 | 1.47 | 4.62 | 4.13 | 1.85 | 5.88 | 266 | — | — |
| Saturated | level | 274.30 | 260.26–281.85 | 1.54 | 5.45 | 4.80 | 1.75 | 6.51 | 309 | — | — |
| Saturated | edge | 301.03 | 288.31–327.12 | 1.50 | 4.95 | 4.25 | 1.79 | 5.95 | 278 | — | — |
| Saturated | short | 290.52 | 289.61–330.52 | 1.43 | 4.91 | 4.23 | 1.83 | 5.91 | 278 | — | — |
| Saturated | pair-level | 337.72 | 308.65–387.91 | 1.86 | 5.57 | 4.75 | 1.81 | 5.05 | 270 | — | — |
| Saturated | pair-edge | 289.32 | 266.21–342.17 | 1.64 | 5.73 | 4.80 | 1.82 | 6.16 | 255 | — | — |
| Saturated | pair-short | 308.16 | 304.37–359.23 | 1.60 | 4.94 | 3.96 | 1.83 | 5.92 | 251 | — | — |
| 315K/s | stock | 251.53 | 244.68–267.19 | 1.29 | 4.93 | 4.17 | 1.64 | 6.45 | 178 | 907.70 | 0/3 |
| 315K/s | tokio | 209.95 | 201.91–227.69 | 1.60 | 8.09 | 6.54 | 1.26 | 5.97 | 203 | 2295.50 | 0/3 |
| 315K/s | cpp | 247.71 | 239.74–253.76 | 1.27 | 5.08 | 4.56 | 1.65 | 6.56 | 188 | 1023.60 | 0/3 |
| 315K/s | level | 228.14 | 219.27–228.54 | 1.30 | 5.60 | 4.87 | 1.62 | 7.32 | 212 | 1431.50 | 0/3 |
| 315K/s | edge | 229.42 | 219.57–242.08 | 1.34 | 5.71 | 4.92 | 1.57 | 6.64 | 193 | 1350.00 | 0/3 |
| 315K/s | short | 242.89 | 241.46–248.00 | 1.27 | 5.19 | 4.48 | 1.63 | 6.62 | 190 | 1126.30 | 0/3 |
| 315K/s | pair-level | 214.15 | 180.70–258.66 | 1.78 | 8.15 | 6.81 | 1.36 | 5.87 | 245 | 1634.20 | 0/3 |
| 315K/s | pair-edge | 212.62 | 202.60–215.28 | 1.44 | 6.75 | 5.87 | 1.45 | 6.66 | 213 | 1808.20 | 0/3 |
| 315K/s | pair-short | 208.90 | 201.39–220.10 | 1.38 | 6.45 | 5.47 | 1.37 | 6.53 | 224 | 1855.60 | 0/3 |

## Work per 1,000 verified updates

Wait counts entries to the native poller. Worker polls include inbox-only visits and monitor waits. Events are delivered after merging. Forwarded includes merged notifications. Blocks count would-block I/O returns.

| Offer | Profile | Wait | Worker polls | Events | Blocks | Forwarded | Merged | Monitor waits |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Saturated | level | 386.7 | 386.7 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Saturated | edge | 451.8 | 451.8 | 1000.0 | 1000.0 | 0.0 | 0.0 | 0.0 |
| Saturated | short | 467.8 | 467.8 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Saturated | pair-level | 880.6 | 1017.8 | 1384.9 | 384.9 | 6120.8 | 5233.3 | 24.7 |
| Saturated | pair-edge | 316.8 | 475.6 | 1000.0 | 1000.0 | 502.0 | 0.0 | 40.6 |
| Saturated | pair-short | 324.1 | 490.6 | 1000.0 | 0.0 | 502.1 | 0.0 | 44.3 |
| 315K/s | level | 565.7 | 565.7 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | edge | 543.8 | 543.8 | 1000.0 | 1000.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | short | 561.8 | 561.8 | 1000.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| 315K/s | pair-level | 2685.2 | 2896.5 | 1396.8 | 396.8 | 11984.1 | 11083.7 | 44.1 |
| 315K/s | pair-edge | 382.5 | 591.0 | 1000.0 | 1000.0 | 502.1 | 0.0 | 65.3 |
| 315K/s | pair-short | 389.7 | 582.6 | 1000.0 | 0.0 | 501.6 | 0.0 | 63.9 |

## Memory, fairness and context switches

RSS is sampled after active traffic. Fairness is the least active session’s count divided by the most active one’s, excluding four idle sessions. Switches are voluntary per 1,000 verified updates.

| Offer | Profile | RSS MiB | Fairness % | Server switches | Client switches |
|---|---|---:|---:|---:|---:|
| Saturated | stock | 4.51 | 95.81 | 118.2 | 16.8 |
| Saturated | tokio | 8.35 | 97.70 | 56.0 | 70.1 |
| Saturated | cpp | 5.15 | 94.51 | 120.7 | 17.4 |
| Saturated | level | 4.57 | 98.05 | 95.8 | 36.1 |
| Saturated | edge | 4.54 | 97.89 | 116.2 | 30.1 |
| Saturated | short | 4.51 | 98.60 | 134.3 | 24.2 |
| Saturated | pair-level | 4.60 | 97.70 | 28.0 | 24.9 |
| Saturated | pair-edge | 4.69 | 96.86 | 93.3 | 22.2 |
| Saturated | pair-short | 4.62 | 95.72 | 97.0 | 16.5 |
| 315K/s | stock | 4.52 | 98.07 | 174.1 | 88.6 |
| 315K/s | tokio | 8.34 | 97.44 | 113.9 | 173.9 |
| 315K/s | cpp | 5.16 | 96.18 | 185.4 | 82.4 |
| 315K/s | level | 4.56 | 97.44 | 180.0 | 100.4 |
| 315K/s | edge | 4.51 | 98.07 | 163.9 | 111.7 |
| 315K/s | short | 4.52 | 96.81 | 175.8 | 95.9 |
| 315K/s | pair-level | 4.63 | 95.56 | 59.4 | 171.2 |
| 315K/s | pair-edge | 4.63 | 95.56 | 158.5 | 144.4 |
| 315K/s | pair-short | 4.65 | 98.71 | 165.5 | 163.7 |

## Diagnostic GC counters

Totals across 36 measured windows and 44870822 replies. Each positive control recorded at least 4120 bytes outside its measured interval.

| Allocated bytes | Gen 0 | Gen 1 | Gen 2 | Pause ticks |
|---:|---:|---:|---:|---:|
| 0 | 0 | 0 | 0 | 0 |

[Placement and binary hashes](manifest.txt) · [All trials](pressure.csv) · [Poll and allocation deltas](poll.csv)

## Server strace with continuous refills

Separate 1.5-second attachments. One per server. Only completed calls with decoded results count. Tracing affects coalescing, parking and throughput. Columns after the raw send count are calls per 1,000 completed 18-byte sends.

| Profile | Sends | 22 B receives | Empty receives | Epoll waits | Epoll ctl | Futex | Yield |
|---|---:|---:|---:|---:|---:|---:|---:|
| stock | 25396 | 1000.0 | 0.0 | 232.5 | 0.0 | 0.0 | 0.0 |
| tokio | 19718 | 1000.0 | 0.0 | 48.5 | 0.0 | 33.6 | 0.0 |
| cpp | 23867 | 1000.0 | 0.0 | 244.8 | 0.0 | 0.0 | 0.0 |
| level | 24719 | 1000.0 | 0.0 | 215.1 | 0.0 | 0.0 | 0.0 |
| edge | 16648 | 1000.1 | 1000.1 | 204.9 | 0.0 | 0.0 | 0.0 |
| short | 24892 | 1000.0 | 0.0 | 216.6 | 0.0 | 0.0 | 0.0 |
| pair-level | 18557 | 999.9 | 485.2 | 767.2 | 0.0 | 0.6 | 0.1 |
| pair-edge | 17619 | 1000.0 | 999.9 | 242.0 | 0.0 | 1.9 | 0.0 |
| pair-short | 26598 | 1000.0 | 0.0 | 227.8 | 0.0 | 2.9 | 0.0 |

[Trace configuration](tracer.txt) · [Call counts](trace.csv) · [Diagnostic runs](traced.csv)
