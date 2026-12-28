# Windows registered I/O comparison

[Source](https://github.com/davidfowl/rill/commit/73b1ed8fe676c9f47257617a69bbc94e7528d27b) · [Host and binary hashes](manifest.txt) · [Raw echo samples](echo.csv)

Each row summarizes six trials. All 9,437,184 measured 64-byte echoes were verified. CPU is µs per echo on the issuing threads. Latency is the median of each run’s p99 in µs. RSS is the child process working set at the end. Registered KiB counts ranges passed to Winsock.

| Sockets | Batch | Server | Client | K/s | Worker CPU | Client CPU | p99 | Server MiB | Server reg KiB | Client reg KiB |
|---:|---:|---|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | 16 | iocp | iocp | 20.8 | 25.75 | 25.75 | 80.5 | 35.70 | 0 | 0 |
| 1 | 16 | posted | iocp | 21.0 | 24.32 | 27.78 | 80.0 | 35.65 | 0 | 0 |
| 1 | 16 | rio | iocp | 21.6 | 24.56 | 24.32 | 79.0 | 35.80 | 8 | 0 |
| 1 | 16 | iocp | rio | 23.8 | 23.96 | 22.65 | 74.0 | 35.64 | 0 | 8 |
| 1 | 16 | posted | rio | 23.7 | 23.84 | 22.29 | 72.0 | 35.64 | 0 | 8 |
| 1 | 16 | rio | rio | 24.7 | 22.77 | 19.67 | 70.5 | 35.82 | 8 | 8 |
| 16 | 16 | iocp | iocp | 114.0 | 8.70 | 8.58 | 256.5 | 35.67 | 0 | 0 |
| 16 | 16 | posted | iocp | 114.9 | 8.34 | 8.11 | 265.5 | 35.62 | 0 | 0 |
| 16 | 16 | rio | iocp | 125.1 | 7.63 | 7.87 | 260.5 | 35.90 | 36 | 0 |
| 16 | 16 | iocp | rio | 106.5 | 9.42 | 7.99 | 285.0 | 35.63 | 0 | 68 |
| 16 | 16 | posted | rio | 100.9 | 9.78 | 6.56 | 291.5 | 35.65 | 0 | 68 |
| 16 | 16 | rio | rio | 112.9 | 8.82 | 7.39 | 263.5 | 35.96 | 36 | 68 |
| 64 | 1 | iocp | iocp | 109.8 | 8.82 | 8.82 | 1106.5 | 35.69 | 0 | 0 |
| 64 | 1 | posted | iocp | 98.2 | 9.78 | 9.18 | 1066.0 | 35.69 | 0 | 0 |
| 64 | 1 | rio | iocp | 90.6 | 9.42 | 10.73 | 1074.0 | 36.40 | 260 | 0 |
| 64 | 1 | iocp | rio | 99.9 | 9.89 | 7.39 | 1148.5 | 35.70 | 0 | 260 |
| 64 | 1 | posted | rio | 92.5 | 10.73 | 7.39 | 1207.5 | 35.69 | 0 | 260 |
| 64 | 1 | rio | rio | 103.4 | 9.66 | 6.79 | 1049.0 | 36.42 | 260 | 260 |
| 64 | 16 | iocp | iocp | 116.5 | 8.46 | 8.46 | 944.5 | 35.72 | 0 | 0 |
| 64 | 16 | posted | iocp | 120.3 | 7.87 | 7.87 | 1017.5 | 35.69 | 0 | 0 |
| 64 | 16 | rio | iocp | 124.3 | 7.51 | 7.99 | 972.0 | 35.97 | 42 | 0 |
| 64 | 16 | iocp | rio | 107.3 | 9.18 | 7.51 | 1033.5 | 35.69 | 0 | 260 |
| 64 | 16 | posted | rio | 100.8 | 9.89 | 7.51 | 993.0 | 35.71 | 0 | 260 |
| 64 | 16 | rio | rio | 108.9 | 9.06 | 7.03 | 972.0 | 35.96 | 36 | 260 |

## Matched changes

Each row changes only the indicated endpoint. Positive rate changes and negative CPU or latency changes favor RIO. CPU combines the two measured threads. Each percentage is the median of six within-round ratios.

| Sockets | Batch | Change | Other endpoint | Rate Δ % | Higher rate /6 | CPU Δ % | p99 Δ % |
|---:|---:|---|---|---:|---:|---:|---:|
| 1 | 16 | server iocp → rio | iocp | 3.4 | 6 | -5.5 | -0.6 |
| 1 | 16 | server posted → rio | iocp | 2.9 | 5 | -8.0 | -1.2 |
| 1 | 16 | server iocp → rio | rio | 3.7 | 6 | -9.4 | -5.3 |
| 1 | 16 | server posted → rio | rio | 3.4 | 5 | -10.5 | -2.8 |
| 1 | 16 | client iocp → rio | iocp | 13.8 | 6 | -8.0 | -7.5 |
| 1 | 16 | client iocp → rio | posted | 13.4 | 6 | -10.7 | -10.0 |
| 1 | 16 | client iocp → rio | rio | 14.6 | 6 | -12.3 | -10.2 |
| 16 | 16 | server iocp → rio | iocp | 10.8 | 6 | -12.5 | -1.6 |
| 16 | 16 | server posted → rio | iocp | 8.2 | 6 | -5.2 | 0.0 |
| 16 | 16 | server iocp → rio | rio | 7.9 | 6 | -5.7 | -14.2 |
| 16 | 16 | server posted → rio | rio | 10.3 | 5 | -1.5 | -8.3 |
| 16 | 16 | client iocp → rio | iocp | -6.1 | 1 | -2.8 | 9.9 |
| 16 | 16 | client iocp → rio | posted | -12.6 | 1 | -0.7 | 8.2 |
| 16 | 16 | client iocp → rio | rio | -7.4 | 1 | 3.9 | -4.5 |
| 64 | 1 | server iocp → rio | iocp | -18.3 | 0 | 13.3 | -6.1 |
| 64 | 1 | server posted → rio | iocp | -9.1 | 1 | 8.0 | -0.8 |
| 64 | 1 | server iocp → rio | rio | 2.9 | 6 | -4.2 | -11.3 |
| 64 | 1 | server posted → rio | rio | 11.9 | 6 | -9.0 | -11.2 |
| 64 | 1 | client iocp → rio | iocp | -9.4 | 0 | -0.7 | 2.9 |
| 64 | 1 | client iocp → rio | posted | -5.8 | 0 | -3.1 | 16.4 |
| 64 | 1 | client iocp → rio | rio | 14.4 | 6 | -18.3 | -4.9 |
| 64 | 16 | server iocp → rio | iocp | 6.8 | 6 | -8.6 | 1.5 |
| 64 | 16 | server posted → rio | iocp | 0.1 | 4 | -3.2 | -2.8 |
| 64 | 16 | server iocp → rio | rio | 1.9 | 5 | -2.6 | -7.5 |
| 64 | 16 | server posted → rio | rio | 11.0 | 6 | -8.2 | -8.3 |
| 64 | 16 | client iocp → rio | iocp | -6.8 | 1 | -5.0 | 5.8 |
| 64 | 16 | client iocp → rio | posted | -15.4 | 0 | 10.6 | -8.0 |
| 64 | 16 | client iocp → rio | rio | -10.4 | 1 | 1.5 | -6.5 |

## Completion behavior

Medians at 64 sockets with a batch limit of 16. A wait is a port call, including immediate returns. Completions/batch excludes empty polls. Allocation totals cover six measured intervals on each issuing thread.

| Server | Client | Server completions/batch | Client completions/batch | Server waits | Client waits | Server notify | Client notify | Worker alloc B | Client alloc B |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| posted | rio | 6.81 | 1.58 | 19276.5 | 26752.5 | 0.0 | 26752.5 | 0 | 0 |
| rio | iocp | 2.81 | 10.85 | 4670.5 | 12099.5 | 4669.5 | 0.0 | 91744 | 0 |
| posted | iocp | 7.28 | 2.76 | 18008.0 | 47504.0 | 0.0 | 0.0 | 0 | 0 |
| rio | rio | 6.73 | 1.55 | 1174.5 | 26103.0 | 1173.0 | 26103.0 | 33056 | 0 |
| iocp | rio | 6.20 | 2.00 | 10586.5 | 10788.0 | 0.0 | 10788.0 | 0 | 0 |
| iocp | iocp | 6.68 | 6.83 | 9818.5 | 19313.5 | 0.0 | 0.0 | 0 | 0 |

## Idle TCP

One sample per server. All 4,096 receive requests were pending at the snapshot. Working set includes runtime startup.

| Server | Initial MiB | 4,096 idle MiB | Registered KiB |
|---|---:|---:|---:|
| [iocp](idle-iocp.csv) | 35.34 | 38.13 | 0 |
| [rio](idle-rio.csv) | 35.65 | 41.39 | 256 |

## Applications

Four runs per row with a fixed client. CPU and allocation are for the server process per operation. Redis p99 covers a pipeline of 16 GETs, HTTP one 1 MiB body and WebSocket one update from its scheduled tick. HTTP reports body goodput. Gen 0 is the sum of collections in measured intervals.

| Work | Server | Ops/s | Gbit/s | CPU µs | p99 µs | Alloc B | Gen 0 | End MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| redis | iocp | 443238 | 0.2269 | 3.744 | 1296.5 | 0.0033 | 0 | 40.55 |
| redis | rio | 152241 | 0.0779 | 12.097 | 3064.0 | 0.0098 | 0 | 41.14 |
| http | iocp | 5690 | 47.7279 | 329.808 | 2027.0 | 0.2600 | 0 | 41.12 |
| http | rio | 207 | 1.7370 | 9098.076 | 45499.0 | 7.1154 | 0 | 41.74 |
| ws | iocp | 2554 | 0.0003 | 19.073 | 19924.5 | 0.4336 | 0 | 41.43 |
| ws | rio | 2557 | 0.0003 | 17.548 | 20443.5 | 104.8461 | 0 | 43.74 |

## Receive and send sizes

Medians of four rounds with a fixed client. The server order rotates and reverses between rounds. A shape names the bytes each socket's receive holds, the size of registrations rented for output above one page and the send pages each worker registers at startup. Turns, CPU and allocation are per operation. Registered KiB is the high-water total across both workers after the measured interval.

| Work | Server | Receive B | Bulk send B | Warm sends | Ops/s | Gbit/s | CPU µs | p99 µs | Turns | Alloc B | Gen 0 | Registered KiB | End MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| redis | iocp | — | — | — | 436683 | 0.2236 | 3.810 | 1289.0 | 0.06 | 0.0034 | 0 | 0 | 40.40 |
| redis | rio | 64 | 0 | 0 | 152258 | 0.0780 | 11.906 | 3124.0 | 0.75 | 0.0097 | 0 | 72 | 41.27 |
| redis | rio | 512 | 0 | 0 | 762408 | 0.3904 | 2.162 | 763.5 | 0.12 | 0.0019 | 0 | 80 | 41.03 |
| redis | rio | 64 | 65536 | 0 | 149561 | 0.0766 | 12.296 | 3085.5 | 0.75 | 0.0099 | 0 | 72 | 41.26 |
| redis | rio | 512 | 65536 | 0 | 767370 | 0.3929 | 2.065 | 766.0 | 0.12 | 0.0019 | 0 | 80 | 41.07 |
| redis | rio | 512 | 65536 | 128 | 763736 | 0.3910 | 2.135 | 769.0 | 0.12 | 0.0019 | 0 | 1040 | 42.96 |
| http | iocp | — | — | — | 5662 | 47.4955 | 329.702 | 2015.0 | 5.00 | 0.2613 | 0 | 0 | 41.08 |
| http | rio | 64 | 0 | 0 | 208 | 1.7425 | 8969.414 | 45086.5 | 258.00 | 7.0704 | 0 | 40 | 41.71 |
| http | rio | 512 | 0 | 0 | 197 | 1.6555 | 9274.455 | 54205.5 | 258.00 | 7.4445 | 0 | 40 | 41.71 |
| http | rio | 64 | 65536 | 0 | 2413 | 20.2397 | 784.163 | 4156.0 | 18.00 | 0.6141 | 0 | 552 | 42.22 |
| http | rio | 512 | 65536 | 0 | 2406 | 20.1872 | 780.657 | 4121.5 | 18.00 | 0.6156 | 0 | 552 | 42.35 |
| http | rio | 512 | 65536 | 128 | 2392 | 20.0622 | 783.608 | 4406.5 | 18.00 | 0.6196 | 0 | 1544 | 44.68 |
| ws | iocp | — | — | — | 2553 | 0.0003 | 22.888 | 19982.0 | 1.00 | 0.4336 | 0 | 0 | 41.44 |
| ws | rio | 64 | 0 | 0 | 2559 | 0.0003 | 25.177 | 20483.5 | 2.00 | 104.8461 | 0 | 576 | 43.81 |
| ws | rio | 512 | 0 | 0 | 2555 | 0.0003 | 25.177 | 20379.0 | 2.00 | 104.4820 | 0 | 1024 | 44.62 |
| ws | rio | 64 | 65536 | 0 | 2554 | 0.0003 | 20.599 | 20446.5 | 2.00 | 104.8461 | 0 | 576 | 43.82 |
| ws | rio | 512 | 65536 | 0 | 2552 | 0.0003 | 19.836 | 20381.0 | 2.00 | 104.4820 | 0 | 1024 | 44.66 |
| ws | rio | 512 | 65536 | 128 | 2555 | 0.0003 | 22.125 | 20353.5 | 2.00 | 2.4023 | 0 | 1536 | 46.26 |

### Idle TCP by receive size

One sample per size with all 4,096 receives pending.

| Receive B | Initial MiB | 4,096 idle MiB | Registered KiB |
|---:|---:|---:|---:|
| [512](idle-rio-512.csv) | 35.77 | 45.79 | 2048 |
| [4096](idle-rio-4096.csv) | 35.71 | 73.82 | 16384 |
