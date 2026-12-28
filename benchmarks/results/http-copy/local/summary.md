# Ordinary HTTP sends

Eight rounds per source. Each source runs once at each position and follows each other source once within rounds. The same four logical CPUs host the server and eight verifying clients. Throughput counts the 1 MiB body. CPU is µs per verified response. Each trial follows two seconds of warm-up.

The table reports medians and the rate range over four-second trials. The final three columns compare each source with the ordinary Rill array within each round. A positive rate change means a faster transfer. Negative system CPU means less server kernel time per response. Joint wins count rounds with both higher throughput and lower system CPU.

| Source | Gbit/s | Range | Over 80 | Server µs | System µs | Client µs | p99 µs | Progress | RSS MiB | Rate change | System change | Joint wins |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 111.06 | 92.71–136.44 | 8/8 | 186.93 | 180.79 | 104.66 | 1258 | 72.7% | 4.89 | — | — | — |
| Rill 64-byte alignment | 111.74 | 96.11–129.74 | 8/8 | 185.46 | 178.47 | 110.70 | 1292 | 72.6% | 4.93 | 1.86% | -5.12% | 5/8 |
| Rill offset 8 | 115.89 | 102.83–139.67 | 8/8 | 181.71 | 176.10 | 104.17 | 1179 | 68.9% | 4.91 | -0.63% | -2.65% | 4/8 |
| Rill offset 16 | 112.60 | 90.86–127.08 | 8/8 | 185.98 | 179.33 | 104.62 | 1271 | 69.0% | 4.92 | 0.84% | -0.90% | 4/8 |
| Rill offset 32 | 113.91 | 84.99–134.67 | 8/8 | 176.24 | 169.80 | 111.58 | 1279 | 67.6% | 4.92 | 8.78% | -11.19% | 5/8 |
| Rill offset 88 | 121.42 | 102.66–149.88 | 8/8 | 171.82 | 166.47 | 99.02 | 1211 | 69.5% | 4.92 | 14.85% | -12.38% | 7/8 |
| C++ epoll | 122.20 | 103.51–143.04 | 8/8 | 170.75 | 167.53 | 106.06 | 1179 | 65.9% | 3.11 | 13.21% | -12.91% | 6/8 |
| Tokio | 120.93 | 100.36–141.75 | 8/8 | 171.32 | 164.04 | 99.62 | 1205 | 66.1% | 2.89 | 11.73% | -12.46% | 6/8 |

## Separate socket diagnostics

Offsets are the start of the entire response modulo 4,096. The first column of offsets comes from the eight untraced Rill processes at startup. The tracer samples sendto on all server threads for 0.8 seconds in a separate process. All captured calls must use MSG_NOSIGNAL. An initial send requests all 1,048,660 bytes. A continuation requests a smaller remainder. Tracing changes timing.

| Source | Untraced offsets | Traced offset | Initial | Full initial | Continuation | Partial | Failed |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 88 | 88 | 7816 | 7816 | 0 | 0 | 0 |
| Rill 64-byte alignment | 128 | 128 | 8768 | 8768 | 0 | 0 | 0 |
| Rill offset 8 | 8 | 8 | 7087 | 7087 | 0 | 0 | 0 |
| Rill offset 16 | 16 | 16 | 7800 | 7800 | 0 | 0 | 0 |
| Rill offset 32 | 32 | 32 | 7558 | 7558 | 0 | 0 | 0 |
| Rill offset 88 | 88 | 88 | 6817 | 6817 | 0 | 0 | 0 |
| C++ epoll | — | 16 | 5992 | 5992 | 0 | 0 | 0 |
| Tokio | — | 32 | 7405 | 7405 | 0 | 0 | 0 |

No perf samples on this host.
