# Windows registered I/O comparison

[Source](https://github.com/davidfowl/rill/commit/73b1ed8fe676c9f47257617a69bbc94e7528d27b) · [Host and binary hashes](manifest.txt) · [Raw echo samples](echo.csv)

Each row summarizes six trials. All 9,437,184 measured 64-byte echoes were verified. CPU is µs per echo on the issuing threads. Latency is the median of each run’s p99 in µs. RSS is the child process working set at the end. Registered KiB counts ranges passed to Winsock.

| Sockets | Batch | Server | Client | K/s | Worker CPU | Client CPU | p99 | Server MiB | Server reg KiB | Client reg KiB |
|---:|---:|---|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | 16 | iocp | iocp | 38.4 | 13.95 | 14.07 | 40.0 | 35.75 | 0 | 0 |
| 1 | 16 | posted | iocp | 38.3 | 13.95 | 13.95 | 40.0 | 35.77 | 0 | 0 |
| 1 | 16 | rio | iocp | 39.4 | 12.87 | 13.71 | 39.5 | 35.92 | 8 | 0 |
| 1 | 16 | iocp | rio | 42.9 | 12.99 | 12.52 | 37.0 | 35.77 | 0 | 8 |
| 1 | 16 | posted | rio | 44.1 | 13.95 | 12.64 | 37.0 | 35.78 | 0 | 8 |
| 1 | 16 | rio | rio | 43.6 | 12.76 | 11.92 | 35.5 | 35.93 | 8 | 8 |
| 16 | 16 | iocp | iocp | 142.2 | 6.91 | 6.91 | 182.0 | 35.77 | 0 | 0 |
| 16 | 16 | posted | iocp | 140.3 | 7.15 | 6.44 | 181.0 | 35.76 | 0 | 0 |
| 16 | 16 | rio | iocp | 151.0 | 5.96 | 6.68 | 183.0 | 36.01 | 36 | 0 |
| 16 | 16 | iocp | rio | 132.8 | 7.51 | 5.36 | 179.5 | 35.77 | 0 | 68 |
| 16 | 16 | posted | rio | 131.3 | 7.51 | 5.72 | 185.5 | 35.80 | 0 | 68 |
| 16 | 16 | rio | rio | 146.1 | 6.79 | 5.72 | 152.0 | 36.03 | 36 | 68 |
| 64 | 1 | iocp | iocp | 139.4 | 7.03 | 7.03 | 806.5 | 35.80 | 0 | 0 |
| 64 | 1 | posted | iocp | 127.1 | 7.63 | 6.68 | 816.5 | 35.79 | 0 | 0 |
| 64 | 1 | rio | iocp | 134.1 | 6.56 | 7.39 | 727.0 | 36.52 | 260 | 0 |
| 64 | 1 | iocp | rio | 129.1 | 7.63 | 5.84 | 789.5 | 35.81 | 0 | 260 |
| 64 | 1 | posted | rio | 114.7 | 8.82 | 5.96 | 886.0 | 35.83 | 0 | 260 |
| 64 | 1 | rio | rio | 143.8 | 6.91 | 5.36 | 568.0 | 36.52 | 260 | 260 |
| 64 | 16 | iocp | iocp | 147.9 | 6.68 | 6.68 | 640.5 | 35.90 | 0 | 0 |
| 64 | 16 | posted | iocp | 144.3 | 6.91 | 6.32 | 670.5 | 35.83 | 0 | 0 |
| 64 | 16 | rio | iocp | 158.6 | 5.96 | 6.44 | 694.0 | 36.07 | 40 | 0 |
| 64 | 16 | iocp | rio | 135.2 | 7.39 | 5.48 | 733.0 | 35.81 | 0 | 260 |
| 64 | 16 | posted | rio | 133.6 | 7.51 | 5.01 | 580.5 | 35.85 | 0 | 260 |
| 64 | 16 | rio | rio | 147.6 | 6.68 | 5.72 | 649.5 | 36.07 | 36 | 260 |

## Matched changes

Each row changes only the indicated endpoint. Positive rate changes and negative CPU or latency changes favor RIO. CPU combines the two measured threads. Each percentage is the median of six within-round ratios.

| Sockets | Batch | Change | Other endpoint | Rate Δ % | Higher rate /6 | CPU Δ % | p99 Δ % |
|---:|---:|---|---|---:|---:|---:|---:|
| 1 | 16 | server iocp → rio | iocp | 2.5 | 6 | -3.0 | -1.3 |
| 1 | 16 | server posted → rio | iocp | 2.9 | 6 | -5.1 | 0.0 |
| 1 | 16 | server iocp → rio | rio | 1.5 | 6 | -3.3 | -4.1 |
| 1 | 16 | server posted → rio | rio | -1.3 | 0 | -6.0 | -4.1 |
| 1 | 16 | client iocp → rio | iocp | 11.9 | 6 | -8.2 | -7.5 |
| 1 | 16 | client iocp → rio | posted | 15.0 | 6 | -6.5 | -7.5 |
| 1 | 16 | client iocp → rio | rio | 10.6 | 6 | -8.1 | -10.1 |
| 16 | 16 | server iocp → rio | iocp | 6.2 | 6 | -9.4 | -1.3 |
| 16 | 16 | server posted → rio | iocp | 7.3 | 6 | -5.3 | 2.0 |
| 16 | 16 | server iocp → rio | rio | 10.5 | 6 | -7.3 | -13.7 |
| 16 | 16 | server posted → rio | rio | 11.2 | 6 | -5.2 | -15.0 |
| 16 | 16 | client iocp → rio | iocp | -6.6 | 0 | -5.2 | -1.7 |
| 16 | 16 | client iocp → rio | posted | -5.9 | 0 | -2.6 | 2.7 |
| 16 | 16 | client iocp → rio | rio | -2.6 | 1 | -1.0 | -13.1 |
| 64 | 1 | server iocp → rio | iocp | -4.1 | 0 | -0.8 | -10.3 |
| 64 | 1 | server posted → rio | iocp | 5.5 | 6 | -4.2 | -11.8 |
| 64 | 1 | server iocp → rio | rio | 11.9 | 6 | -9.3 | -20.6 |
| 64 | 1 | server posted → rio | rio | 25.2 | 6 | -15.0 | -32.9 |
| 64 | 1 | client iocp → rio | iocp | -7.9 | 0 | -1.7 | -0.8 |
| 64 | 1 | client iocp → rio | posted | -9.9 | 0 | 2.5 | 8.0 |
| 64 | 1 | client iocp → rio | rio | 7.3 | 6 | -11.3 | -18.2 |
| 64 | 16 | server iocp → rio | iocp | 6.7 | 6 | -6.2 | 8.3 |
| 64 | 16 | server posted → rio | iocp | 10.9 | 6 | -6.3 | -1.8 |
| 64 | 16 | server iocp → rio | rio | 9.9 | 6 | -0.8 | -6.2 |
| 64 | 16 | server posted → rio | rio | 10.8 | 6 | -1.9 | 11.9 |
| 64 | 16 | client iocp → rio | iocp | -8.4 | 0 | 0.0 | 11.4 |
| 64 | 16 | client iocp → rio | posted | -7.7 | 0 | -4.6 | -7.8 |
| 64 | 16 | client iocp → rio | rio | -7.4 | 0 | 2.0 | 2.9 |

## Completion behavior

Medians at 64 sockets with a batch limit of 16. A wait is a port call, including immediate returns. Completions/batch excludes empty polls. Allocation totals cover six measured intervals on each issuing thread.

| Server | Client | Server completions/batch | Client completions/batch | Server waits | Client waits | Server notify | Client notify | Worker alloc B | Client alloc B |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| posted | rio | 7.97 | 1.41 | 16444.5 | 32120.0 | 0.0 | 32120.0 | 0 | 0 |
| rio | iocp | 1.97 | 11.98 | 8303.0 | 11032.0 | 8301.5 | 0.0 | 41880 | 0 |
| posted | iocp | 6.97 | 2.09 | 18814.5 | 62796.0 | 0.0 | 0.0 | 0 | 0 |
| rio | rio | 7.89 | 1.39 | 104.0 | 32950.0 | 102.5 | 32950.0 | 83736 | 0 |
| iocp | rio | 6.97 | 1.74 | 9409.0 | 15613.0 | 0.0 | 15613.0 | 0 | 0 |
| iocp | iocp | 6.82 | 4.37 | 9625.5 | 30158.0 | 0.0 | 0.0 | 0 | 0 |

## Idle TCP

One sample per server. All 4,096 receive requests were pending at the snapshot. Working set includes runtime startup.

| Server | Initial MiB | 4,096 idle MiB | Registered KiB |
|---|---:|---:|---:|
| [iocp](idle-iocp.csv) | 35.48 | 38.29 | 0 |
| [rio](idle-rio.csv) | 35.83 | 41.38 | 256 |

## Applications

Four runs per row with a fixed client. CPU and allocation are for the server process per operation. Redis p99 covers a pipeline of 16 GETs, HTTP one 1 MiB body and WebSocket one update from its scheduled tick. HTTP reports body goodput. Gen 0 is the sum of collections in measured intervals.

| Work | Server | Ops/s | Gbit/s | CPU µs | p99 µs | Alloc B | Gen 0 | End MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| redis | iocp | 757409 | 0.3878 | 2.262 | 757.0 | 0.0020 | 0 | 40.35 |
| redis | rio | 267611 | 0.1370 | 6.809 | 1875.0 | 0.0056 | 0 | 41.28 |
| http | iocp | 7993 | 67.0534 | 237.360 | 1416.0 | 0.1851 | 0 | 41.09 |
| http | rio | 332 | 2.7822 | 5617.479 | 29245.0 | 4.4503 | 0 | 41.75 |
| ws | iocp | 2553 | 0.0003 | 13.733 | 18073.0 | 0.4336 | 0 | 41.56 |
| ws | rio | 2557 | 0.0003 | 14.496 | 18682.0 | 104.8461 | 0 | 44.05 |

## Receive and send sizes

Medians of four rounds with a fixed client. The server order rotates and reverses between rounds. A shape names the bytes each socket's receive holds, the size of registrations rented for output above one page and the send pages each worker registers at startup. Turns, CPU and allocation are per operation. Registered KiB is the high-water total across both workers after the measured interval.

| Work | Server | Receive B | Bulk send B | Warm sends | Ops/s | Gbit/s | CPU µs | p99 µs | Turns | Alloc B | Gen 0 | Registered KiB | End MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| redis | iocp | — | — | — | 727779 | 0.3726 | 2.158 | 762.5 | 0.06 | 0.0020 | 0 | 0 | 40.34 |
| redis | rio | 64 | 0 | 0 | 264090 | 0.1352 | 6.988 | 1861.0 | 0.75 | 0.0056 | 0 | 74 | 41.32 |
| redis | rio | 512 | 0 | 0 | 1301602 | 0.6664 | 1.249 | 458.0 | 0.12 | 0.0011 | 0 | 80 | 41.04 |
| redis | rio | 64 | 65536 | 0 | 268420 | 0.1374 | 6.943 | 1799.0 | 0.75 | 0.0056 | 0 | 72 | 41.29 |
| redis | rio | 512 | 65536 | 0 | 1274763 | 0.6527 | 1.241 | 470.5 | 0.12 | 0.0012 | 0 | 80 | 41.03 |
| redis | rio | 512 | 65536 | 128 | 1258779 | 0.6445 | 1.263 | 465.0 | 0.12 | 0.0012 | 0 | 1040 | 42.94 |
| http | iocp | — | — | — | 7654 | 64.2039 | 241.022 | 1635.5 | 5.00 | 0.2089 | 0 | 0 | 41.12 |
| http | rio | 64 | 0 | 0 | 336 | 2.8187 | 5630.395 | 28178.5 | 258.00 | 4.3888 | 0 | 40 | 41.76 |
| http | rio | 512 | 0 | 0 | 336 | 2.8202 | 5650.939 | 28406.0 | 258.00 | 4.3866 | 0 | 40 | 41.74 |
| http | rio | 64 | 65536 | 0 | 3823 | 32.0708 | 492.310 | 2752.5 | 18.00 | 0.3877 | 0 | 552 | 42.27 |
| http | rio | 512 | 65536 | 0 | 3514 | 29.4808 | 501.729 | 3375.5 | 18.00 | 0.4249 | 0 | 552 | 42.28 |
| http | rio | 512 | 65536 | 128 | 3609 | 30.2728 | 491.291 | 3313.0 | 18.00 | 0.4087 | 0 | 1544 | 44.74 |
| ws | iocp | — | — | — | 2556 | 0.0003 | 10.681 | 18180.5 | 1.00 | 0.4336 | 0 | 0 | 41.72 |
| ws | rio | 64 | 0 | 0 | 2557 | 0.0003 | 13.733 | 18333.0 | 2.00 | 104.8461 | 0 | 576 | 43.89 |
| ws | rio | 512 | 0 | 0 | 2555 | 0.0003 | 16.785 | 18760.0 | 2.00 | 104.4820 | 0 | 1024 | 44.80 |
| ws | rio | 64 | 65536 | 0 | 2560 | 0.0003 | 15.259 | 18603.0 | 2.00 | 104.8461 | 0 | 576 | 43.93 |
| ws | rio | 512 | 65536 | 0 | 2553 | 0.0003 | 14.496 | 18705.0 | 2.00 | 104.4820 | 0 | 1024 | 44.87 |
| ws | rio | 512 | 65536 | 128 | 2553 | 0.0003 | 13.733 | 18372.5 | 2.00 | 2.4023 | 0 | 1536 | 46.50 |

### Idle TCP by receive size

One sample per size with all 4,096 receives pending.

| Receive B | Initial MiB | 4,096 idle MiB | Registered KiB |
|---:|---:|---:|---:|
| [512](idle-rio-512.csv) | 35.84 | 46.00 | 2048 |
| [4096](idle-rio-4096.csv) | 35.77 | 73.89 | 16384 |
