# Matched Linux loopback trials

Medians of 4 runs per configuration. Ranges span all runs. Each p99 is the median of the run percentiles. CPU time includes all process threads.

## Scheduling and timer controls

| Server | Setting | k updates/s | Range | p99 µs | Server µs/update | Client µs/update | Server cores | Client cores | Server voluntary switches/1k updates | Throttled ms/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | rolling | 224.4 | 209–256 | 683 | 6.27 | 8.62 | 1.41 | 1.93 | 134 | 0.0 |
| match-aot-reuse | rolling | 231.6 | 216–246 | 629 | 5.79 | 8.42 | 1.37 | 1.95 | 164 | 0.0 |

## CPU and scheduler events

| Server | Server user µs/update | Server kernel µs/update | Client user µs/update | Client kernel µs/update | Polls/update | Would-block/update | Rearms/update | Steals/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 1.44 | 4.86 | 0.88 | 7.73 | — | — | — | — |
| match-aot-reuse | 1.22 | 4.57 | 0.84 | 7.54 | — | — | — | — |

## HTTP, Redis and idle WebSockets

| Server | HTTP Gbit/s | CPU µs/object | p99 ms | M GET/s | CPU µs/GET | Batch p99 µs | Idle MiB at 1 | At 1,024 | At 4,096 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 62.56 | 260.79 | 4.60 | 3.06 | 0.593 | 526 | 5.90 | 6.19 | 7.11 |
| match-aot-reuse | 57.67 | 282.86 | 4.68 | 3.01 | 0.607 | 567 | 5.89 | 5.98 | 6.27 |

## Server memory under load

| Server | HTTP MiB | Redis MiB | WebSocket MiB |
|---|---:|---:|---:|
| match-aot | 5.98 | 5.07 | 7.51 |
| match-aot-reuse | 5.96 | 5.04 | 6.67 |

Median whole-process RSS at the end of each timed run. The samples include native libraries and exclude the separate client and kernel socket buffers. The WebSocket trial starts with 4,096 sockets and expires four.
