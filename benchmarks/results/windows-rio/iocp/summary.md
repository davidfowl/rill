# Windows registered I/O comparison

[Source](https://github.com/davidfowl/rill/commit/4212f97663afe2697030a178e304360e5632956e) · [Host and binary hashes](manifest.txt) · [Raw echo samples](echo.csv)

Each row summarizes six trials. All 9,437,184 measured 64-byte echoes were verified. CPU is µs per echo on the issuing threads. Latency is the median of each run’s p99 in µs. RSS is the child process working set at the end. Registered KiB counts ranges passed to Winsock.

| Sockets | Batch | Server | Client | K/s | Worker CPU | Client CPU | p99 | Server MiB | Server reg KiB | Client reg KiB |
|---:|---:|---|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | 16 | iocp | iocp | 21.3 | 26.82 | 22.65 | 79.0 | 34.81 | 0 | 0 |
| 1 | 16 | posted | iocp | 21.3 | 25.03 | 25.39 | 80.5 | 34.79 | 0 | 0 |
| 1 | 16 | rio | iocp | 22.2 | 23.13 | 23.72 | 76.5 | 34.98 | 8 | 0 |
| 1 | 16 | iocp | rio | 24.2 | 24.08 | 21.46 | 72.0 | 34.81 | 0 | 8 |
| 1 | 16 | posted | rio | 24.2 | 26.11 | 20.98 | 73.0 | 34.82 | 0 | 8 |
| 1 | 16 | rio | rio | 25.5 | 19.79 | 21.10 | 69.0 | 35.01 | 8 | 8 |
| 16 | 16 | iocp | iocp | 115.9 | 8.23 | 8.11 | 258.5 | 34.82 | 0 | 0 |
| 16 | 16 | posted | iocp | 118.9 | 8.34 | 7.51 | 253.5 | 34.80 | 0 | 0 |
| 16 | 16 | rio | iocp | 128.1 | 7.63 | 7.75 | 253.5 | 35.05 | 36 | 0 |
| 16 | 16 | iocp | rio | 108.9 | 9.06 | 7.15 | 269.5 | 34.82 | 0 | 68 |
| 16 | 16 | posted | rio | 101.4 | 9.78 | 7.39 | 262.5 | 34.80 | 0 | 68 |
| 16 | 16 | rio | rio | 106.3 | 9.30 | 7.15 | 264.0 | 35.04 | 36 | 68 |
| 64 | 1 | iocp | iocp | 115.8 | 8.58 | 8.34 | 1025.0 | 34.86 | 0 | 0 |
| 64 | 1 | posted | iocp | 101.6 | 9.78 | 8.58 | 1074.0 | 34.86 | 0 | 0 |
| 64 | 1 | rio | iocp | 115.7 | 7.87 | 8.23 | 1060.0 | 35.58 | 260 | 0 |
| 64 | 1 | iocp | rio | 100.8 | 9.89 | 7.39 | 1317.0 | 34.86 | 0 | 260 |
| 64 | 1 | posted | rio | 92.4 | 10.73 | 7.03 | 1031.5 | 34.90 | 0 | 260 |
| 64 | 1 | rio | rio | 103.5 | 9.42 | 6.56 | 948.0 | 35.55 | 260 | 260 |
| 64 | 16 | iocp | iocp | 118.7 | 8.23 | 8.11 | 962.0 | 34.86 | 0 | 0 |
| 64 | 16 | posted | iocp | 121.1 | 7.99 | 7.63 | 946.5 | 34.85 | 0 | 0 |
| 64 | 16 | rio | iocp | 125.7 | 7.15 | 7.87 | 972.5 | 35.16 | 40 | 0 |
| 64 | 16 | iocp | rio | 110.2 | 8.94 | 7.15 | 976.0 | 34.88 | 0 | 260 |
| 64 | 16 | posted | rio | 101.7 | 9.89 | 6.91 | 1093.0 | 34.88 | 0 | 260 |
| 64 | 16 | rio | rio | 106.8 | 9.06 | 7.51 | 918.0 | 35.13 | 36 | 260 |

## Matched changes

Each row changes only the indicated endpoint. Positive rate changes and negative CPU or latency changes favor RIO. CPU combines the two measured threads. Each percentage is the median of six within-round ratios.

| Sockets | Batch | Change | Other endpoint | Rate Δ % | Higher rate /6 | CPU Δ % | p99 Δ % |
|---:|---:|---|---|---:|---:|---:|---:|
| 1 | 16 | server iocp → rio | iocp | 4.3 | 6 | -6.0 | -2.5 |
| 1 | 16 | server posted → rio | iocp | 4.0 | 6 | -6.9 | -5.6 |
| 1 | 16 | server iocp → rio | rio | 5.3 | 6 | -7.0 | -3.5 |
| 1 | 16 | server posted → rio | rio | 4.6 | 6 | -9.2 | -5.3 |
| 1 | 16 | client iocp → rio | iocp | 13.7 | 6 | -10.7 | -8.9 |
| 1 | 16 | client iocp → rio | posted | 14.3 | 6 | -7.5 | -7.1 |
| 1 | 16 | client iocp → rio | rio | 14.8 | 6 | -12.1 | -10.5 |
| 16 | 16 | server iocp → rio | iocp | 9.7 | 6 | -7.2 | -1.9 |
| 16 | 16 | server posted → rio | iocp | 7.4 | 6 | -3.0 | -2.4 |
| 16 | 16 | server iocp → rio | rio | -2.7 | 1 | 3.1 | -1.6 |
| 16 | 16 | server posted → rio | rio | 5.9 | 5 | -4.2 | -0.9 |
| 16 | 16 | client iocp → rio | iocp | -6.0 | 0 | -2.9 | 7.6 |
| 16 | 16 | client iocp → rio | posted | -14.0 | 0 | 3.7 | 5.5 |
| 16 | 16 | client iocp → rio | rio | -16.2 | 0 | 9.6 | 5.3 |
| 64 | 1 | server iocp → rio | iocp | -1.4 | 3 | -4.2 | 1.9 |
| 64 | 1 | server posted → rio | iocp | 13.0 | 6 | -11.2 | 2.2 |
| 64 | 1 | server iocp → rio | rio | 4.0 | 6 | -4.8 | -28.7 |
| 64 | 1 | server posted → rio | rio | 11.8 | 6 | -11.8 | -10.8 |
| 64 | 1 | client iocp → rio | iocp | -12.6 | 0 | 2.1 | 20.4 |
| 64 | 1 | client iocp → rio | posted | -9.4 | 0 | -1.9 | -6.3 |
| 64 | 1 | client iocp → rio | rio | -9.5 | 1 | -2.1 | -12.8 |
| 64 | 16 | server iocp → rio | iocp | 7.2 | 6 | -8.7 | -0.9 |
| 64 | 16 | server posted → rio | iocp | 1.6 | 6 | -3.7 | 0.3 |
| 64 | 16 | server iocp → rio | rio | -3.6 | 0 | 3.6 | -5.5 |
| 64 | 16 | server posted → rio | rio | 5.4 | 6 | -0.7 | -20.0 |
| 64 | 16 | client iocp → rio | iocp | -7.5 | 0 | -2.2 | -2.2 |
| 64 | 16 | client iocp → rio | posted | -16.8 | 0 | 8.4 | 18.5 |
| 64 | 16 | client iocp → rio | rio | -15.1 | 0 | 10.3 | -1.4 |

## Completion behavior

Medians at 64 sockets with a batch limit of 16. A wait is a port call, including immediate returns. Completions/batch excludes empty polls. Allocation totals cover six measured intervals on each issuing thread.

| Server | Client | Server completions/batch | Client completions/batch | Server waits | Client waits | Server notify | Client notify | Worker alloc B | Client alloc B |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| posted | rio | 7.23 | 1.57 | 18122.5 | 26829.5 | 0.0 | 26829.5 | 0 | 0 |
| rio | iocp | 2.69 | 9.73 | 3691.5 | 13536.0 | 3690.5 | 0.0 | 50424 | 0 |
| posted | iocp | 7.21 | 2.68 | 18194.5 | 48934.0 | 0.0 | 0.0 | 0 | 0 |
| rio | rio | 6.60 | 1.58 | 1294.5 | 25552.0 | 1293.5 | 25552.0 | 25352 | 0 |
| iocp | rio | 7.08 | 1.96 | 9278.0 | 10376.5 | 0.0 | 10376.5 | 0 | 0 |
| iocp | iocp | 7.76 | 6.78 | 8453.0 | 19365.5 | 0.0 | 0.0 | 0 | 0 |

## Idle TCP

One sample per server. All 4,096 receive requests were pending at the snapshot. Working set includes runtime startup.

| Server | Initial MiB | 4,096 idle MiB | Registered KiB |
|---|---:|---:|---:|
| [iocp](idle-iocp.csv) | 34.73 | 37.47 | 0 |
| [rio](idle-rio.csv) | 34.86 | 40.79 | 256 |

## Applications

Four runs per row with a fixed client. CPU and allocation are for the server process per operation. Redis p99 covers a pipeline of 16 GETs, HTTP one 1 MiB body and WebSocket one update from its scheduled tick. HTTP reports body goodput. Gen 0 is the sum of collections in measured intervals.

| Work | Server | Ops/s | Gbit/s | CPU µs | p99 µs | Alloc B | Gen 0 | End MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| redis | iocp | 442463 | 0.2265 | 3.771 | 1288.5 | 0.0033 | 0 | 39.53 |
| redis | rio | 143132 | 0.0733 | 12.386 | 3569.5 | 0.0104 | 0 | 40.32 |
| http | iocp | 5818 | 48.8057 | 317.389 | 1955.5 | 0.2543 | 0 | 40.34 |
| http | rio | 199 | 1.6652 | 9101.158 | 50542.5 | 7.4211 | 0 | 40.89 |
| ws | iocp | 2551 | 0.0003 | 19.836 | 19758.0 | 0.4336 | 0 | 40.58 |
| ws | rio | 2555 | 0.0003 | 21.362 | 20250.0 | 104.8461 | 0 | 43.02 |
