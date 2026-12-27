# Rill TCP comparison

Medians across 8 trials per variant with two Balanced workers. Ranges are observed minima and maxima. The ≥50 ms column adds all slow responses across the trials.

Baseline is 0.2 when supplied. Session and Protocol use the same build and parsers. Timed adds one rolling idle deadline per connection.

## HTTP object

| Variant | Gbit/s | Range | CPU µs/op | p99 ms | Alloc B/op | Peak MiB | ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 45.41 | 34.47–51.23 | 368.808 | 4.572 | 1.7615 | 38.98 | 0 |
| session | 46.03 | 32.51–49.21 | 364.221 | 4.973 | 1.6549 | 39.42 | 0 |
| protocol | 44.78 | 18.37–49.55 | 373.797 | 5.019 | 1.7015 | 39.56 | 7 |
| timed | 42.52 | 36.50–52.21 | 391.663 | 5.056 | 1.8435 | 39.65 | 5 |

## RESP2 cache

| Variant | M GET/s | Range | CPU µs/op | p99 ms | Alloc B/op | Peak MiB | ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 3.17 | 2.50–3.34 | 0.583 | 0.418 | 0.0029 | 38.83 | 0 |
| session | 3.17 | 1.47–3.41 | 0.578 | 0.438 | 0.0029 | 39.32 | 0 |
| protocol | 2.97 | 2.44–3.35 | 0.618 | 0.548 | 0.0034 | 39.77 | 0 |
| timed | 3.04 | 2.58–3.35 | 0.608 | 0.427 | 0.0030 | 39.89 | 0 |

## WebSocket state

| Variant | updates/s | Range | CPU µs/op | p99 ms | Alloc B/op | Peak MiB | ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 2559.65 | 2559.37–2559.77 | 14.227 | 9.274 | 1.7758 | 47.25 | 128 |
| session | 2559.50 | 2559.36–2559.97 | 15.808 | 11.333 | 1.7766 | 47.30 | 247 |
| protocol | 2559.58 | 2556.45–2559.90 | 13.588 | 9.137 | 1.7766 | 47.36 | 0 |
| timed | 2559.83 | 2559.53–2559.99 | 14.471 | 6.389 | 1.7766 | 47.48 | 126 |

## Idle WebSockets

Median growth over a warmed server after forced collection, in three fresh processes per variant.

| Variant | Heap B/connection at 4,096 | RSS growth MiB | Heap growth after close KiB |
|---|---:|---:|---:|
| baseline | 160.4 | 7.57 | 4.73 |
| session | 161.9 | 7.30 | 4.65 |
| protocol | 161.9 | 7.27 | 10.65 |
| timed | 213.8 | 7.62 | 218.31 |

## Longer WebSocket trials

| Variant | Seconds | Updates | p99 ms | Maximum ms | ≥50 ms | CPU seconds | Peak MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 60 | 153600 | 10.924 | 101.354 | 359 | 1.91 | 48.52 |
| timed | 60 | 153600 | 10.662 | 20.148 | 0 | 2.32 | 48.80 |

The RESP2 latency sample covers a 16-GET pipeline. WebSocket throughput is paced at 2,560 updates/s. Latency includes the client schedule and verification. Process memory excludes kernel socket buffers.

## Simultaneous deadlines

One worker pushes 100 messages per client at 50 Hz. The 128 clients share the same starting deadline. Lateness is measured at callback entry.

| Run | Callbacks | p50 µs | p99 µs | Max µs | ≥20 ms |
|---|---:|---:|---:|---:|---:|
| 1 | 12800 | 735.6 | 3855 | 7223 | 0 |
| 2 | 12800 | 558.7 | 9472.1 | 25325.1 | 38 |
| 3 | 12800 | 546.2 | 4739.6 | 7212.8 | 0 |
