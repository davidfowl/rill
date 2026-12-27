# WebSocket output storage and sample allocations

Linux smaps medians over 3 fresh servers per setting. Ranges include all runs. The last column counts runs below 7 MiB at 4,096 sessions. Growth divides each process’s RSS change by 4,095 additional sessions.

## No deadline

| Server | RSS MiB at 1 | At 1,024 | At 4,096 | Range at 4,096 | Anonymous MiB | Crypto mappings MiB | Growth B/session | Below 7 MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-reference | 6.12 | 6.44 | 7.44 | 7.39–7.44 | 3.05 | 2.46 | 339 | 0/3 |
| aot | 6.12 | 6.21 | 6.46 | 6.46–6.53 | 2.07 | 2.46 | 88 | 3/3 |
| aot-small | 5.90 | 5.99 | 6.25 | 6.18–6.25 | 2.04 | 2.46 | 88 | 3/3 |

## Five-minute deadline per connection

| Server | RSS MiB at 1 | At 1,024 | At 4,096 | Range at 4,096 | Anonymous MiB | Crypto mappings MiB | Growth B/session | Below 7 MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-reference | 6.12 | 6.54 | 7.81 | 7.81–7.85 | 3.42 | 2.46 | 433 | 0/3 |
| aot | 6.11 | 6.33 | 6.86 | 6.86–6.86 | 2.47 | 2.46 | 191 | 3/3 |
| aot-small | 5.90 | 6.12 | 6.65 | 6.65–6.65 | 2.45 | 2.46 | 191 | 3/3 |

## C# WebSocket sample with a three-second idle deadline

| Server | k updates/s | Range | p99 µs | Server µs/update | Kernel µs/update | Client µs/update | Client cores |
|---|---:|---:|---:|---:|---:|---:|---:|
| aot-reference | 232.6 | 223.8–250.0 | 680 | 6.03 | 4.58 | 8.33 | 1.94 |
| aot | 233.9 | 183.9–255.1 | 756 | 5.69 | 4.63 | 8.23 | 1.92 |
| aot-small | 196.7 | 195.7–201.3 | 1373 | 6.27 | 4.94 | 9.27 | 1.87 |

Medians over 3 fresh processes per build. All data replies and four expirations verified per trial.

## JIT with Server GC and timed sample protocols

| Work | Verified operations | Total worker 0 bytes | Total worker 1 bytes | Positive control bytes per worker |
|---|---:|---:|---:|---:|
| http | 3072 | 0 | 0 | 4120–4120 |
| redis | 1572864 | 0 | 0 | 4120–4120 |
| ws | 196608 | 0 | 0 | 4120–4120 |

Totals across 3 trials per workload. Control allocations occurred before each measured window. Setup, the load generator, native memory and other threads are excluded.
