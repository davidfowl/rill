# Windows registered I/O comparison

[Source](https://github.com/davidfowl/rill/commit/4212f97663afe2697030a178e304360e5632956e) · [Host and binary hashes](manifest.txt) · [Raw echo samples](echo.csv)

Each row summarizes six trials. All 9,437,184 measured 64-byte echoes were verified. CPU is µs per echo on the issuing threads. Latency is the median of each run’s p99 in µs. RSS is the child process working set at the end. Registered KiB counts ranges passed to Winsock.

| Sockets | Batch | Server | Client | K/s | Worker CPU | Client CPU | p99 | Server MiB | Server reg KiB | Client reg KiB |
|---:|---:|---|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | 16 | iocp | iocp | 39.4 | 12.64 | 12.99 | 39.0 | 34.92 | 0 | 0 |
| 1 | 16 | posted | iocp | 39.3 | 13.59 | 12.52 | 39.5 | 34.94 | 0 | 0 |
| 1 | 16 | rio | iocp | 40.4 | 11.92 | 12.76 | 39.5 | 35.11 | 8 | 0 |
| 1 | 16 | iocp | rio | 45.2 | 12.52 | 11.21 | 35.5 | 34.95 | 0 | 8 |
| 1 | 16 | posted | rio | 45.6 | 13.35 | 10.97 | 36.0 | 34.95 | 0 | 8 |
| 1 | 16 | rio | rio | 45.7 | 11.44 | 10.61 | 34.5 | 35.10 | 8 | 8 |
| 16 | 16 | iocp | iocp | 165.9 | 5.72 | 5.96 | 158.0 | 34.96 | 0 | 0 |
| 16 | 16 | posted | iocp | 168.2 | 5.96 | 5.48 | 141.0 | 34.95 | 0 | 0 |
| 16 | 16 | rio | iocp | 178.9 | 4.65 | 5.48 | 132.0 | 35.17 | 36 | 0 |
| 16 | 16 | iocp | rio | 150.3 | 6.68 | 4.53 | 167.0 | 34.91 | 0 | 68 |
| 16 | 16 | posted | rio | 149.8 | 6.68 | 4.77 | 173.5 | 34.91 | 0 | 68 |
| 16 | 16 | rio | rio | 168.0 | 5.96 | 4.29 | 142.0 | 35.18 | 36 | 68 |
| 64 | 1 | iocp | iocp | 162.0 | 6.08 | 5.96 | 694.0 | 35.00 | 0 | 0 |
| 64 | 1 | posted | iocp | 146.5 | 6.56 | 5.96 | 687.0 | 35.00 | 0 | 0 |
| 64 | 1 | rio | iocp | 147.9 | 5.96 | 6.68 | 632.5 | 35.71 | 260 | 0 |
| 64 | 1 | iocp | rio | 142.4 | 6.91 | 5.01 | 716.0 | 34.97 | 0 | 260 |
| 64 | 1 | posted | rio | 126.9 | 7.87 | 4.89 | 762.5 | 35.02 | 0 | 260 |
| 64 | 1 | rio | rio | 161.6 | 6.08 | 4.77 | 573.0 | 35.69 | 260 | 260 |
| 64 | 16 | iocp | iocp | 170.8 | 5.84 | 5.48 | 585.0 | 34.99 | 0 | 0 |
| 64 | 16 | posted | iocp | 168.7 | 5.96 | 5.48 | 547.0 | 35.00 | 0 | 0 |
| 64 | 16 | rio | iocp | 179.5 | 4.89 | 5.36 | 610.5 | 35.29 | 56 | 0 |
| 64 | 16 | iocp | rio | 154.0 | 6.44 | 4.53 | 535.5 | 34.97 | 0 | 260 |
| 64 | 16 | posted | rio | 147.0 | 6.79 | 4.53 | 735.5 | 34.99 | 0 | 260 |
| 64 | 16 | rio | rio | 168.2 | 5.96 | 4.77 | 556.0 | 35.24 | 36 | 260 |

## Matched changes

Each row changes only the indicated endpoint. Positive rate changes and negative CPU or latency changes favor RIO. CPU combines the two measured threads. Each percentage is the median of six within-round ratios.

| Sockets | Batch | Change | Other endpoint | Rate Δ % | Higher rate /6 | CPU Δ % | p99 Δ % |
|---:|---:|---|---|---:|---:|---:|---:|
| 1 | 16 | server iocp → rio | iocp | 2.3 | 4 | -2.4 | 1.3 |
| 1 | 16 | server posted → rio | iocp | 2.2 | 4 | -5.0 | 0.0 |
| 1 | 16 | server iocp → rio | rio | 1.3 | 6 | -4.1 | -2.8 |
| 1 | 16 | server posted → rio | rio | 0.6 | 4 | -9.2 | -5.6 |
| 1 | 16 | client iocp → rio | iocp | 14.9 | 6 | -7.5 | -7.8 |
| 1 | 16 | client iocp → rio | posted | 15.9 | 6 | -6.9 | -7.7 |
| 1 | 16 | client iocp → rio | rio | 14.5 | 6 | -10.6 | -13.0 |
| 16 | 16 | server iocp → rio | iocp | 8.2 | 6 | -13.9 | -10.2 |
| 16 | 16 | server posted → rio | iocp | 6.1 | 6 | -16.1 | -6.7 |
| 16 | 16 | server iocp → rio | rio | 12.0 | 6 | -9.4 | -13.7 |
| 16 | 16 | server posted → rio | rio | 12.5 | 6 | -14.3 | -25.3 |
| 16 | 16 | client iocp → rio | iocp | -9.3 | 0 | -3.1 | 3.3 |
| 16 | 16 | client iocp → rio | posted | -11.9 | 1 | 1.0 | 16.9 |
| 16 | 16 | client iocp → rio | rio | -5.0 | 0 | 0.1 | -0.7 |
| 64 | 1 | server iocp → rio | iocp | -10.8 | 0 | 5.9 | 1.3 |
| 64 | 1 | server posted → rio | iocp | 1.2 | 5 | 0.0 | -2.3 |
| 64 | 1 | server iocp → rio | rio | 13.4 | 6 | -7.9 | -10.0 |
| 64 | 1 | server posted → rio | rio | 26.0 | 6 | -13.5 | -24.8 |
| 64 | 1 | client iocp → rio | iocp | -11.8 | 0 | -2.0 | 3.6 |
| 64 | 1 | client iocp → rio | posted | -13.8 | 0 | 0.0 | 13.2 |
| 64 | 1 | client iocp → rio | rio | 9.9 | 6 | -12.5 | -12.5 |
| 64 | 16 | server iocp → rio | iocp | 4.8 | 6 | -11.3 | -3.2 |
| 64 | 16 | server posted → rio | iocp | 5.5 | 6 | -9.6 | 7.1 |
| 64 | 16 | server iocp → rio | rio | 9.1 | 6 | -2.2 | -0.5 |
| 64 | 16 | server posted → rio | rio | 14.9 | 6 | -7.5 | -29.6 |
| 64 | 16 | client iocp → rio | iocp | -10.0 | 0 | -4.1 | -2.9 |
| 64 | 16 | client iocp → rio | posted | -12.5 | 0 | 2.1 | 35.9 |
| 64 | 16 | client iocp → rio | rio | -5.8 | 0 | 3.5 | -8.8 |

## Completion behavior

Medians at 64 sockets with a batch limit of 16. A wait is a port call, including immediate returns. Completions/batch excludes empty polls. Allocation totals cover six measured intervals on each issuing thread.

| Server | Client | Server completions/batch | Client completions/batch | Server waits | Client waits | Server notify | Client notify | Worker alloc B | Client alloc B |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| posted | rio | 8.00 | 1.34 | 16387.0 | 35767.5 | 0.0 | 35767.5 | 0 | 0 |
| rio | iocp | 1.94 | 11.12 | 9445.5 | 12229.0 | 9444.0 | 0.0 | 83200 | 0 |
| posted | iocp | 6.72 | 2.27 | 19500.0 | 57781.0 | 0.0 | 0.0 | 0 | 0 |
| rio | rio | 7.04 | 1.48 | 942.0 | 29740.5 | 941.0 | 29740.5 | 225040 | 0 |
| iocp | rio | 7.99 | 1.76 | 8209.5 | 16284.0 | 0.0 | 16284.0 | 0 | 0 |
| iocp | iocp | 6.98 | 3.68 | 9410.5 | 36570.5 | 0.0 | 0.0 | 0 | 0 |

## Idle TCP

One sample per server. All 4,096 receive requests were pending at the snapshot. Working set includes runtime startup.

| Server | Initial MiB | 4,096 idle MiB | Registered KiB |
|---|---:|---:|---:|
| [iocp](idle-iocp.csv) | 34.68 | 37.49 | 0 |
| [rio](idle-rio.csv) | 35.04 | 41.05 | 256 |

## Applications

Four runs per row with a fixed client. CPU and allocation are for the server process per operation. Redis p99 covers a pipeline of 16 GETs, HTTP one 1 MiB body and WebSocket one update from its scheduled tick. HTTP reports body goodput. Gen 0 is the sum of collections in measured intervals.

| Work | Server | Ops/s | Gbit/s | CPU µs | p99 µs | Alloc B | Gen 0 | End MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| redis | iocp | 838553 | 0.4293 | 1.991 | 715.0 | 0.0018 | 0 | 39.59 |
| redis | rio | 282997 | 0.1449 | 6.301 | 1790.5 | 0.0052 | 0 | 40.39 |
| http | iocp | 8364 | 70.1640 | 226.860 | 1541.0 | 0.1769 | 0 | 40.31 |
| http | rio | 341 | 2.8591 | 5325.236 | 31486.0 | 4.3228 | 0 | 40.91 |
| ws | iocp | 2555 | 0.0003 | 10.681 | 17948.5 | 0.4336 | 0 | 40.79 |
| ws | rio | 2555 | 0.0003 | 16.022 | 18557.0 | 104.8461 | 0 | 43.20 |
