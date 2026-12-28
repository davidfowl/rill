# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 463.14 | 2/4 | 3.70 | 0.58 | 3.10 | 4.92 | 278.0 | 848.5 | 314.986 | 3914.0 |
| candidate | 444.98 | 2/4 | 3.85 | 0.60 | 3.25 | 5.09 | 285.0 | 1055.5 | 314.989 | 849.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 6.564 | 4.785 | 3.736 | 1.803 | 2.457 |
| baseline | 1024 | 6.811 | 5.031 | 3.982 | 2.049 | 2.457 |
| baseline | 4096 | 7.420 | 5.641 | 4.592 | 2.658 | 2.457 |
| candidate | 1 | 6.508 | 4.729 | 3.680 | 1.799 | 2.457 |
| candidate | 1024 | 6.746 | 4.967 | 3.918 | 2.037 | 2.457 |
| candidate | 4096 | 7.332 | 5.553 | 4.504 | 2.623 | 2.457 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.727 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.727 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.5 | 7.355 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.5 | 7.367 |
| baseline | verified | 7212352 | 0 | 0.0000 | 0/0/0 | 0 | 902.5 | 7.367 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.699 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.699 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.5 | 7.293 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.5 | 7.297 |
| candidate | verified | 6886532 | 0 | 0.0000 | 0/0/0 | 0 | 869.5 | 7.299 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 56.37 | 54.78 | -2.8% | 4/6 | 0 | 0 |
| jit | ping0 | 64.69 | 60.54 | -6.4% | 4/6 | 0 | 0 |
| jit | ping8 | 62.87 | 61.99 | -1.4% | 3/6 | 0 | 0 |
| jit | ping | 65.13 | 61.14 | -6.1% | 4/6 | 0 | 0 |
| jit | ping125 | 73.14 | 63.92 | -12.6% | 6/6 | 0 | 0 |
| jit | binary16 | 72.51 | 68.86 | -5.0% | 5/6 | 0 | 0 |
| jit | text16 | 80.81 | 73.45 | -9.1% | 4/6 | 0 | 0 |
| jit | binary125 | 78.15 | 72.88 | -6.7% | 6/6 | 0 | 0 |
| jit | text125 | 147.07 | 82.25 | -44.1% | 6/6 | 0 | 0 |
| jit | binary4096 | 282.65 | 286.72 | 1.4% | 4/6 | 0 | 0 |
| jit | ascii4096 | 2728.15 | 395.32 | -85.5% | 6/6 | 0 | 0 |
| jit | utf8 | 4997.64 | 2039.29 | -59.2% | 6/6 | 0 | 0 |
| jit | fragmented | 5568.78 | 2121.21 | -61.9% | 6/6 | 0 | 0 |
| jit | deflate | 3218.19 | 795.93 | -75.3% | 6/6 | 0 | 0 |
| aot | state | 50.49 | 56.07 | 11.1% | 2/6 | 0 | 0 |
| aot | ping0 | 52.80 | 57.32 | 8.6% | 2/6 | 0 | 0 |
| aot | ping8 | 54.64 | 60.35 | 10.5% | 1/6 | 0 | 0 |
| aot | ping | 53.59 | 59.10 | 10.3% | 2/6 | 0 | 0 |
| aot | ping125 | 60.07 | 64.20 | 6.9% | 2/6 | 0 | 0 |
| aot | binary16 | 62.84 | 66.18 | 5.3% | 3/6 | 0 | 0 |
| aot | text16 | 71.40 | 67.52 | -5.4% | 4/6 | 0 | 0 |
| aot | binary125 | 67.39 | 70.36 | 4.4% | 2/6 | 0 | 0 |
| aot | text125 | 175.22 | 77.36 | -55.8% | 6/6 | 0 | 0 |
| aot | binary4096 | 358.98 | 297.08 | -17.2% | 6/6 | 0 | 0 |
| aot | ascii4096 | 3879.87 | 427.74 | -89.0% | 6/6 | 0 | 0 |
| aot | utf8 | 5037.64 | 2005.24 | -60.2% | 6/6 | 0 | 0 |
| aot | fragmented | 5362.86 | 2069.49 | -61.4% | 6/6 | 0 | 0 |
| aot | deflate | 4083.65 | 692.88 | -83.0% | 6/6 | 0 | 0 |

## TCP echo

Four alternating pairs. One sender and one server worker on separate CPU pairs, 16 persistent connections and a single outstanding request per connection. All replies are verified. Latency starts before frame encoding. CPU and RSS are process measurements. Message, allocation and GC counts sum four runs. Setup includes admission and warm-up. The last three columns cover steady traffic only.

| Case | Build | k/s | Server µs | Client µs | p99 µs | RSS MiB | Messages | Blank B | Setup B | Timed B | Gen 0/1/2 | Pause µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ping | baseline | 189.96 | 4.18 | 3.75 | 112.5 | 6.387 | 1523664 | 0 | 57056 | 0 | 0/0/0 | 0 |
| ping | candidate | 192.29 | 4.26 | 3.70 | 116.0 | 6.350 | 1578704 | 0 | 55008 | 0 | 0/0/0 | 0 |
| binary | baseline | 104.23 | 8.32 | 6.38 | 226.5 | 6.377 | 812880 | 0 | 75904 | 0 | 0/0/0 | 0 |
| binary | candidate | 105.98 | 8.28 | 6.28 | 204.0 | 6.350 | 840208 | 0 | 73856 | 0 | 0/0/0 | 0 |
| ascii | baseline | 79.62 | 11.22 | 6.52 | 294.0 | 6.379 | 614048 | 0 | 75904 | 0 | 0/0/0 | 0 |
| ascii | candidate | 101.21 | 8.62 | 6.69 | 214.0 | 6.383 | 800672 | 0 | 73856 | 0 | 0/0/0 | 0 |
| utf8 | baseline | 67.70 | 13.51 | 6.47 | 316.0 | 6.346 | 537264 | 0 | 75904 | 0 | 0/0/0 | 0 |
| utf8 | candidate | 89.33 | 9.89 | 6.20 | 256.0 | 6.350 | 722912 | 0 | 73856 | 0 | 0/0/0 | 0 |
| deflate | baseline | 84.18 | 10.70 | 4.45 | 229.5 | 7.092 | 676560 | 0 | 675104 | 0 | 0/0/0 | 0 |
| deflate | candidate | 124.03 | 6.84 | 4.60 | 159.0 | 7.068 | 1024048 | 0 | 603808 | 0 | 0/0/0 | 0 |

## TCP echo with CPU pairs swapped

Four alternating pairs. One sender and one server worker on separate CPU pairs, 16 persistent connections and a single outstanding request per connection. All replies are verified. Latency starts before frame encoding. CPU and RSS are process measurements. Message, allocation and GC counts sum four runs. Setup includes admission and warm-up. The last three columns cover steady traffic only.

| Case | Build | k/s | Server µs | Client µs | p99 µs | RSS MiB | Messages | Blank B | Setup B | Timed B | Gen 0/1/2 | Pause µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ping | baseline | 218.04 | 3.67 | 3.47 | 106.0 | 6.316 | 1730384 | 0 | 57056 | 0 | 0/0/0 | 0 |
| ping | candidate | 215.81 | 3.61 | 3.54 | 109.0 | 6.375 | 1712992 | 0 | 55008 | 0 | 0/0/0 | 0 |
| binary | baseline | 109.52 | 7.78 | 5.62 | 209.5 | 6.375 | 861072 | 0 | 75904 | 0 | 0/0/0 | 0 |
| binary | candidate | 104.95 | 8.08 | 6.18 | 219.5 | 6.379 | 829184 | 0 | 73856 | 0 | 0/0/0 | 0 |
| ascii | baseline | 81.20 | 10.63 | 6.44 | 293.0 | 6.379 | 662192 | 0 | 75904 | 0 | 0/0/0 | 0 |
| ascii | candidate | 107.63 | 7.73 | 6.46 | 211.0 | 6.406 | 861344 | 0 | 73856 | 0 | 0/0/0 | 0 |
| utf8 | baseline | 67.67 | 12.93 | 6.67 | 369.0 | 6.381 | 547712 | 0 | 75904 | 0 | 0/0/0 | 0 |
| utf8 | candidate | 90.30 | 9.58 | 6.10 | 263.0 | 6.389 | 726320 | 0 | 73856 | 0 | 0/0/0 | 0 |
| deflate | baseline | 81.61 | 10.85 | 4.99 | 263.0 | 7.066 | 637904 | 0 | 675104 | 0 | 0/0/0 | 0 |
| deflate | candidate | 140.08 | 5.84 | 4.21 | 155.5 | 7.049 | 1093056 | 0 | 603808 | 0 | 0/0/0 | 0 |

## Connection churn

One process per row. Four cohorts of 4,096 new echo connections, each upgraded, sent one 4 KiB text message, verified and closed. Server CPU and managed allocations per connection include close. RSS and managed heap estimates are in MiB. No forced GC.

| Case | Build | CPU µs | Allocated B | First RSS | Fourth RSS | Closed RSS | Closed heap | Gen 0/1/2 | Pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ascii | baseline | 77.5 | 173.9 | 7.35 | 9.32 | 9.32 | 0.84 | 1/0/0 | 4.513 |
| ascii | candidate | 64.7 | 166.0 | 7.45 | 9.32 | 9.32 | 0.81 | 1/0/0 | 2.326 |
| deflate | baseline | 98.9 | 9660.0 | 95.23 | 120.83 | 120.83 | 38.22 | 9/3/1 | 27.184 |
| deflate | candidate | 92.2 | 8500.1 | 90.57 | 166.42 | 166.43 | 33.73 | 6/3/1 | 25.862 |

## Compressed connection churn

This separate comparison isolates the input buffer change. Private uses one staging buffer per stream. Shared uses one per thread. Each stream has a private inflater in both versions. Three alternating pairs, each with 16 cohorts of 4,096 connections. See [churn host and binaries](churn.txt) for the hardware used in this run. Medians across processes. CPU and allocation per lifetime. RSS at the four live checkpoints, RSS after close and the highest reported peak working set are in MiB. Collections and pause time cover each run.

| Buffer | CPU µs | Allocated B | 1 | 4 | 8 | 16 | Closed | Peak | Gen 0/1/2 | Pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| private | 88.0 | 9610.5 | 95.20 | 123.50 | 187.45 | 338.49 | 338.50 | 338.50 | 26/8/3 | 118.34 |
| shared | 86.2 | 8458.4 | 90.56 | 170.31 | 235.48 | 168.17 | 168.17 | 281.00 | 42/11/4 | 155.50 |
