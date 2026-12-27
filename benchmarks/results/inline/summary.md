# Rill TCP comparison

Medians across 4 trials per variant. Ranges are observed minima and maxima. The ≥50 ms column adds all slow responses across the trials.

Original uses the 0.3 object protocol when supplied. Session, protocol and inline use the current build. Timed variants refresh a five-minute idle deadline. Direct bypasses the Reply adapter in the inline Redis handler.

The current server processes use workstation GC. The client retains its own runtime settings.

All use two Balanced workers except single and four (one and four workers) and rearm and steal (two workers with a different scheduling policy). The scheduling variants all use inline state.

## HTTP object

| Variant | Gbit/s | Range | CPU µs/op | p99 ms | Alloc B/op | Peak MiB | ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| original | 49.09 | 47.30–50.48 | 343.945 | 3.471 | 1.5523 | 39.51 | 2 |
| session | 46.29 | 45.02–48.12 | 363.442 | 4.067 | 1.6455 | 39.12 | 0 |
| protocol | 48.86 | 48.04–51.21 | 343.521 | 3.638 | 1.5590 | 39.32 | 0 |
| inline | 46.63 | 39.28–52.72 | 359.132 | 4.442 | 1.6389 | 39.20 | 4 |
| timed | 48.55 | 41.69–50.17 | 346.078 | 3.747 | 1.5692 | 39.42 | 1 |
| inline-timed | 47.16 | 40.67–51.02 | 355.838 | 3.548 | 1.6151 | 39.30 | 0 |
| single | 23.86 | 21.22–26.38 | 356.758 | 7.300 | 3.0067 | 39.03 | 0 |
| four | 68.05 | 63.13–74.38 | 249.732 | 8.459 | 1.2594 | 39.32 | 1 |
| rearm | 48.03 | 42.12–51.34 | 348.934 | 3.594 | 1.7311 | 39.14 | 0 |
| steal | 43.63 | 37.08–49.27 | 381.569 | 4.223 | 1.7474 | 39.12 | 0 |

## RESP2 cache

| Variant | M GET/s | Range | CPU µs/op | p99 ms | Alloc B/op | Peak MiB | ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| original | 3.13 | 3.00–3.32 | 0.580 | 0.387 | 0.0029 | 39.77 | 10 |
| session | 3.26 | 3.08–3.52 | 0.562 | 0.350 | 0.0028 | 40.88 | 0 |
| protocol | 3.27 | 3.06–3.52 | 0.567 | 0.305 | 0.0028 | 41.21 | 0 |
| inline | 3.35 | 2.95–3.66 | 0.541 | 0.334 | 0.0027 | 41.08 | 0 |
| timed | 3.34 | 3.12–3.45 | 0.568 | 0.323 | 0.0027 | 41.29 | 0 |
| inline-timed | 3.32 | 2.66–3.39 | 0.562 | 0.354 | 0.0031 | 41.09 | 0 |
| single | 1.59 | 1.57–1.67 | 0.636 | 0.538 | 0.0054 | 40.91 | 0 |
| four | 3.33 | 2.99–3.56 | 0.636 | 0.625 | 0.0031 | 41.16 | 1 |
| rearm | 3.03 | 2.68–3.26 | 0.609 | 0.633 | 0.0030 | 41.05 | 0 |
| steal | 2.98 | 2.85–3.20 | 0.634 | 0.554 | 0.0040 | 41.27 | 0 |
| direct | 3.27 | 2.99–3.43 | 0.579 | 0.355 | 0.0028 | 40.89 | 0 |

## WebSocket state

| Variant | updates/s | Range | CPU µs/op | p99 ms | Alloc B/op | Peak MiB | ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| original | 2559.39 | 2559.11–2559.54 | 12.607 | 4.772 | 2.3687 | 47.46 | 0 |
| session | 2559.66 | 2559.41–2559.94 | 12.883 | 5.173 | 2.3677 | 47.49 | 0 |
| protocol | 2559.65 | 2559.40–2559.85 | 14.517 | 13.161 | 2.3682 | 47.58 | 0 |
| inline | 2559.66 | 2559.25–2559.98 | 18.960 | 8.437 | 2.3677 | 47.54 | 0 |
| timed | 2559.83 | 2559.45–2559.96 | 20.535 | 5.948 | 2.3687 | 47.60 | 0 |
| inline-timed | 2559.38 | 2559.07–2559.68 | 17.761 | 9.086 | 2.3687 | 47.53 | 0 |
| single | 2559.79 | 2559.35–2559.81 | 11.235 | 5.681 | 2.2260 | 47.45 | 0 |
| four | 2559.42 | 2559.11–2560.00 | 18.160 | 12.340 | 2.6531 | 47.43 | 0 |
| rearm | 2559.44 | 2559.11–2559.86 | 13.376 | 5.707 | 2.3682 | 47.45 | 0 |
| steal | 2559.59 | 2559.23–2559.94 | 20.646 | 7.792 | 2.3687 | 47.42 | 0 |

## Idle WebSockets

Median growth over a warmed server after forced collection, in three fresh processes per variant.

| Variant | Heap B/connection at 4,096 | RSS growth MiB | Heap growth after close KiB |
|---|---:|---:|---:|
| original | 161.9 | 7.31 | 10.63 |
| session | 161.9 | 7.37 | 4.73 |
| protocol | 161.9 | 7.47 | 4.70 |
| inline | 137.5 | 7.39 | 10.63 |
| timed | 213.8 | 7.80 | 218.35 |
| inline-timed | 189.5 | 7.95 | 218.37 |

## Longer WebSocket trials

| Variant | Seconds | Updates | p99 ms | Maximum ms | ≥50 ms | CPU seconds | Peak MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| inline-timed | 60 | 153600 | 8.598 | 61.291 | 80 | 1.71 | 48.72 |

The RESP2 latency sample covers a 16-GET pipeline. WebSocket throughput is paced at 2,560 updates/s. Latency includes the client schedule and verification. Process memory excludes kernel socket buffers.

## Simultaneous deadlines

One worker pushes 100 messages per client at 50 Hz. The 128 clients share the same starting deadline. Lateness is measured at callback entry.

| Run | Callbacks | p50 µs | p99 µs | Max µs | ≥20 ms |
|---|---:|---:|---:|---:|---:|
| 1 | 12800 | 445.1 | 14079.5 | 15796.1 | 0 |
| 2 | 12800 | 553 | 5208.4 | 7729.9 | 0 |
| 3 | 12800 | 520.4 | 8764 | 11405.5 | 0 |

## In-process callback cost

No network I/O. Each cache exchange parses and encodes a pipeline of 16 GETs. Times include the harness loop, context and buffer bookkeeping. Allocation is measured on the calling thread after warm-up.

| Work | Path | ns/exchange | Range | Slot B | Total measured B allocated |
|---|---|---:|---:|---:|---:|
| echo | protocol | 9.79 | 8.75–12.25 | 64 | 0 |
| echo | inline | 3.66 | 3.43–5.17 | 64 | 0 |
| redis | session | 404.13 | 184.99–588.12 | 64 | 0 |
| redis | protocol | 230.21 | 220.19–321.17 | 64 | 0 |
| redis | inline | 93.84 | 81.61–113.56 | 64 | 0 |
| redis | direct | 91.75 | 81.09–212.41 | 64 | 0 |

## HTTP turn budget

Four paired trials with the same two Balanced workers. Three seconds each of warm-up and measurement. The low-depth byte budget is four times the quantum.

| Quantum KiB | Gbit/s | Range | CPU µs/download | p99 ms | Turns/download | Slowest / fastest client % |
|---|---:|---:|---:|---:|---:|---:|
| 64 | 49.29 | 45.18–50.84 | 339.14 | 3.330 | 5.000 | 94.6 |
| 512 | 67.31 | 63.88–70.07 | 245.40 | 3.238 | 1.000 | 87.8 |
