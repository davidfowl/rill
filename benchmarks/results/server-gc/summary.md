# Native loopback comparison

Rill and Kestrel use server GC. Tokio, Netty and libuv rows are from the earlier run on this host.

3 trials per runtime and workload, 2 workers or Kestrel I/O queues, 3 s warm-up. Reported values are medians of individual runs. The ≥50 ms column totals late observations. CPU and RSS cover the entire server process.

All servers implement the same narrow wire formats. Kestrel uses ConnectionHandler and the Rill benchmark parsers. The RESP2 workload uses a read-only fixture. WebSocket delivery is paced and includes client scheduling.

## HTTP downloads

| Runtime | Gbit/s | Range | CPU µs/op | CPU cores | p99 ms | p99.9 ms | ≥50 ms | End RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 50.50 | 49.42–51.98 | 331.544 | 1.986 | 3.330 | 9.222 | 0 | 33.20 |
| Tokio | 70.17 | 69.56–71.51 | 236.625 | 1.976 | 2.826 | 7.001 | 0 | 2.70 |
| Netty | 65.24 | 61.07–66.70 | 258.750 | 2.012 | 3.361 | 10.714 | 0 | 97.18 |
| libuv | 67.53 | 67.39–72.02 | 244.529 | 1.976 | 3.054 | 8.214 | 0 | 3.59 |
| Kestrel | 39.70 | 39.41–41.44 | 522.388 | 2.485 | 6.160 | 15.736 | 0 | 68.30 |

## RESP2 cache

| Runtime | M GET/s | Range | CPU µs/op | CPU cores | p99 ms | p99.9 ms | ≥50 ms | End RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 3.49 | 3.24–3.53 | 0.512 | 1.796 | 0.338 | 2.754 | 3 | 35.16 |
| Tokio | 3.11 | 2.05–3.32 | 0.595 | 1.853 | 0.320 | 1.750 | 0 | 1.87 |
| Netty | 2.80 | 2.74–2.86 | 0.699 | 1.960 | 0.360 | 2.943 | 0 | 121.30 |
| libuv | 3.32 | 2.71–3.41 | 0.552 | 1.819 | 0.343 | 2.414 | 2 | 2.69 |
| Kestrel | 1.82 | 1.69–1.97 | 1.409 | 2.518 | 0.873 | 6.694 | 0 | 57.98 |

## WebSocket state

| Runtime | updates/s | Range | CPU µs/op | CPU cores | p99 ms | p99.9 ms | ≥50 ms | End RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 2559.64 | 2559.59–2559.80 | 9.115 | 0.023 | 4.949 | 5.634 | 0 | 41.84 |
| Tokio | 2559.66 | 2559.60–2559.77 | 7.161 | 0.018 | 6.796 | 12.897 | 0 | 3.01 |
| Netty | 2559.66 | 2559.65–2559.99 | 18.880 | 0.048 | 4.641 | 10.595 | 0 | 94.02 |
| libuv | 2559.98 | 2559.64–2559.99 | 8.464 | 0.022 | 13.826 | 30.303 | 0 | 4.71 |
| Kestrel | 2559.78 | 2559.59–2559.86 | 20.182 | 0.052 | 14.403 | 16.722 | 0 | 65.85 |

## Longer WebSocket trial

60 seconds per runtime in fresh processes. Every session was verified again at the end.

| Runtime | Updates | CPU s | CPU µs/update | p99 ms | p99.9 ms | Max ms | ≥50 ms | Start MiB | End MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 153600 | 1.15 | 7.487 | 4.496 | 10.388 | 13.256 | 0 | 42.23 | 42.21 |
| Kestrel | 153600 | 3.13 | 20.378 | 8.732 | 26.236 | 32.928 | 0 | 67.94 | 66.24 |
| Tokio | 153600 | 1.41 | 9.180 | 8.241 | 27.341 | 31.174 | 0 | 3.03 | 3.03 |
| Netty | 153600 | 1.87 | 12.174 | 7.197 | 50.514 | 57.724 | 186 | 93.12 | 88.59 |
| libuv | 153600 | 1.39 | 9.049 | 12.029 | 32.336 | 47.734 | 0 | 4.72 | 4.72 |

## Idle WebSockets

Fresh server processes, no forced collections. Each session is checked before and after the sweep. RSS excludes kernel buffers.

| Runtime | 1 client MiB | 1,024 clients MiB | 4,096 clients MiB | Growth from 1 to 4,096 MiB |
|---|---:|---:|---:|---:|
| Rill | 36.58 | 42.04 | 43.03 | 6.45 |
| Tokio | 1.65 | 3.02 | 7.15 | 5.50 |
| Netty | 69.39 | 94.00 | 124.32 | 55.10 |
| libuv | 3.53 | 4.71 | 8.27 | 4.74 |
| Kestrel | 54.54 | 62.24 | 82.21 | 27.75 |

Rates include response verification by a separate client process on the same host. HTTP counts body bytes. Cache latency covers a pipeline of 16 GETs, CPU is per GET. All WebSocket servers are offered 2,560 updates/s. These tests do not establish maximum WebSocket capacity or isolate scheduler cost.

## .NET server configuration

Separate groups of trials. Differences include run-to-run variation.

| Server | Workload | GC | Rate | CPU µs/op | p99 ms | End RSS MiB |
|---|---|---|---:|---:|---:|---:|
| Rill | HTTP downloads | workstation | 49.30 Gbit/s | 336.547 | 3.567 | 32.80 |
| Rill | HTTP downloads | server | 50.50 Gbit/s | 331.544 | 3.330 | 33.20 |
| Kestrel | HTTP downloads | workstation | 34.14 Gbit/s | 619.679 | 5.919 | 85.18 |
| Kestrel | HTTP downloads | server | 39.70 Gbit/s | 522.388 | 6.160 | 68.30 |
| Rill | RESP2 cache | workstation | 3.24 M GET/s | 0.566 | 0.378 | 34.78 |
| Rill | RESP2 cache | server | 3.49 M GET/s | 0.512 | 0.338 | 35.16 |
| Kestrel | RESP2 cache | workstation | 1.68 M GET/s | 1.485 | 1.159 | 57.59 |
| Kestrel | RESP2 cache | server | 1.82 M GET/s | 1.409 | 0.873 | 57.98 |
| Rill | WebSocket state | workstation | 2559.77 updates/s | 10.417 | 7.834 | 41.75 |
| Rill | WebSocket state | server | 2559.64 updates/s | 9.115 | 4.949 | 41.84 |
| Kestrel | WebSocket state | workstation | 2559.74 updates/s | 21.484 | 11.874 | 65.19 |
| Kestrel | WebSocket state | server | 2559.78 updates/s | 20.182 | 14.403 | 65.85 |

## Rill HTTP budget experiment

Four paired trials on two Balanced workers. The low-depth budget is four times the quantum.

| Quantum KiB | Gbit/s | CPU µs/download | p99 ms | Turns/download | Slowest / fastest client % |
|---:|---:|---:|---:|---:|---:|
| 64 | 48.66 | 344.22 | 3.060 | 5.000 | 95.3 |
| 512 | 68.08 | 245.62 | 2.812 | 1.000 | 85.1 |
