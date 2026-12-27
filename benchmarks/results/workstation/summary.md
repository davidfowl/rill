# Native loopback comparison

Rill and Kestrel use workstation GC.

3 trials per runtime and workload, 2 workers or Kestrel I/O queues, 3 s warm-up. Reported values are medians of individual runs. The ≥50 ms column totals late observations. CPU and RSS cover the entire server process.

All servers implement the same narrow wire formats. Kestrel uses ConnectionHandler and the Rill benchmark parsers. The RESP2 workload uses a read-only fixture. WebSocket delivery is paced and includes client scheduling.

## HTTP downloads

| Runtime | Gbit/s | Range | CPU µs/op | CPU cores | p99 ms | p99.9 ms | ≥50 ms | End RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 49.30 | 49.20–49.57 | 336.547 | 1.989 | 3.567 | 9.587 | 0 | 32.80 |
| Tokio | 70.17 | 69.56–71.51 | 236.625 | 1.976 | 2.826 | 7.001 | 0 | 2.70 |
| Netty | 65.24 | 61.07–66.70 | 258.750 | 2.012 | 3.361 | 10.714 | 0 | 97.18 |
| libuv | 67.53 | 67.39–72.02 | 244.529 | 1.976 | 3.054 | 8.214 | 0 | 3.59 |
| Kestrel | 34.14 | 30.00–42.46 | 619.679 | 2.522 | 5.919 | 17.610 | 0 | 85.18 |

## RESP2 cache

| Runtime | M GET/s | Range | CPU µs/op | CPU cores | p99 ms | p99.9 ms | ≥50 ms | End RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 3.24 | 3.03–3.42 | 0.566 | 1.791 | 0.378 | 3.158 | 3 | 34.78 |
| Tokio | 3.11 | 2.05–3.32 | 0.595 | 1.853 | 0.320 | 1.750 | 0 | 1.87 |
| Netty | 2.80 | 2.74–2.86 | 0.699 | 1.960 | 0.360 | 2.943 | 0 | 121.30 |
| libuv | 3.32 | 2.71–3.41 | 0.552 | 1.819 | 0.343 | 2.414 | 2 | 2.69 |
| Kestrel | 1.68 | 1.66–1.81 | 1.485 | 2.509 | 1.159 | 6.229 | 0 | 57.59 |

## WebSocket state

| Runtime | updates/s | Range | CPU µs/op | CPU cores | p99 ms | p99.9 ms | ≥50 ms | End RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2559.77 | 2559.65–2559.99 | 10.417 | 0.027 | 7.834 | 10.728 | 0 | 41.75 |
| Tokio | 2559.66 | 2559.60–2559.77 | 7.161 | 0.018 | 6.796 | 12.897 | 0 | 3.01 |
| Netty | 2559.66 | 2559.65–2559.99 | 18.880 | 0.048 | 4.641 | 10.595 | 0 | 94.02 |
| libuv | 2559.98 | 2559.64–2559.99 | 8.464 | 0.022 | 13.826 | 30.303 | 0 | 4.71 |
| Kestrel | 2559.74 | 2559.67–2559.96 | 21.484 | 0.055 | 11.874 | 12.580 | 0 | 65.19 |

## Longer WebSocket trial

60 seconds per runtime in fresh processes. Every session was verified again at the end.

| Runtime | Updates | CPU s | CPU µs/update | p99 ms | p99.9 ms | Max ms | ≥50 ms | Start MiB | End MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 153600 | 1.20 | 7.813 | 7.332 | 26.614 | 71.402 | 34 | 41.72 | 41.70 |
| Tokio | 153600 | 1.41 | 9.180 | 8.241 | 27.341 | 31.174 | 0 | 3.03 | 3.03 |
| Netty | 153600 | 1.87 | 12.174 | 7.197 | 50.514 | 57.724 | 186 | 93.12 | 88.59 |
| libuv | 153600 | 1.39 | 9.049 | 12.029 | 32.336 | 47.734 | 0 | 4.72 | 4.72 |
| Kestrel | 153600 | 3.35 | 21.810 | 7.992 | 18.483 | 35.930 | 0 | 67.65 | 66.61 |

## Idle WebSockets

Fresh server processes, no forced collections. Each session is checked before and after the sweep. RSS excludes kernel buffers.

| Runtime | 1 client MiB | 1,024 clients MiB | 4,096 clients MiB | Growth from 1 to 4,096 MiB |
|---|---:|---:|---:|---:|
| Rill | 36.04 | 41.75 | 42.75 | 6.64 |
| Tokio | 1.65 | 3.02 | 7.15 | 5.50 |
| Netty | 69.39 | 94.00 | 124.32 | 55.10 |
| libuv | 3.53 | 4.71 | 8.27 | 4.74 |
| Kestrel | 54.21 | 63.34 | 82.51 | 28.26 |

Rates include response verification by a separate client process on the same host. HTTP counts body bytes. Cache latency covers a pipeline of 16 GETs, CPU is per GET. All WebSocket servers are offered 2,560 updates/s. These tests do not establish maximum WebSocket capacity or isolate scheduler cost.
