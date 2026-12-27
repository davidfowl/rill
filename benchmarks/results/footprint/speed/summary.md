# Matched Linux loopback trials

Medians of 4 runs per configuration. Ranges span all runs. Each p99 is the median of the run percentiles. CPU time includes all process threads.

## Scheduling and timer controls

| Server | Setting | k updates/s | Range | p99 µs | Server µs/update | Client µs/update | Server cores | Client cores | Server voluntary switches/1k updates | Throttled ms/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | rolling | 217.0 | 76–235 | 893 | 6.25 | 8.77 | 1.35 | 1.90 | 157 | 0.0 |
| match-aot-small | rolling | 217.7 | 177–233 | 852 | 6.16 | 8.85 | 1.34 | 1.93 | 163 | 0.0 |
| match-tokio | rolling | 273.9 | 248–286 | 546 | 6.07 | 7.13 | 1.66 | 1.95 | 69 | 2.2 |
| match-cpp | rolling | 204.3 | 77–218 | 984 | 5.67 | 9.44 | 1.14 | 1.91 | 228 | 0.0 |

## CPU and scheduler events

| Server | Server user µs/update | Server kernel µs/update | Client user µs/update | Client kernel µs/update | Polls/update | Would-block/update | Rearms/update | Steals/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 1.54 | 4.76 | 0.99 | 7.78 | — | — | — | — |
| match-aot-small | 1.53 | 4.70 | 0.95 | 7.93 | — | — | — | — |
| match-tokio | 1.54 | 4.60 | 0.88 | 6.26 | — | — | — | — |
| match-cpp | 0.78 | 4.95 | 1.03 | 8.41 | — | — | — | — |

## HTTP, Redis and idle WebSockets

| Server | HTTP Gbit/s | CPU µs/object | p99 ms | M GET/s | CPU µs/GET | Batch p99 µs | Idle MiB at 1 | At 1,024 | At 4,096 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 47.18 | 341.66 | 6.20 | 2.58 | 0.670 | 1452 | 5.89 | 6.19 | 7.10 |
| match-aot-small | 53.87 | 297.36 | 5.31 | 2.44 | 0.715 | 1522 | 5.69 | 5.99 | 6.90 |
| match-tokio | 56.13 | 289.52 | 4.54 | 2.38 | 0.760 | 820 | 4.13 | 5.63 | 10.13 |
| match-cpp | 54.10 | 303.85 | 5.29 | 2.79 | 0.615 | 1136 | 4.33 | 5.15 | 7.57 |

## Server memory under load

| Server | HTTP MiB | Redis MiB | WebSocket MiB |
|---|---:|---:|---:|
| match-aot | 6.02 | 5.08 | 7.51 |
| match-aot-small | 5.77 | 4.86 | 7.27 |
| match-tokio | 4.24 | 3.40 | 10.64 |
| match-cpp | 4.55 | 3.66 | 7.58 |

Median whole-process RSS at the end of each timed run. The samples include native libraries and exclude the separate client and kernel socket buffers. The WebSocket trial starts with 4,096 sockets and expires four.
