# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 452.54 | 1/4 | 3.76 | 0.57 | 3.21 | 5.03 | 281.5 | 1230.5 | 314.988 | 6581.5 |
| candidate | 488.21 | 3/4 | 3.56 | 0.56 | 3.02 | 4.69 | 280.5 | 986.0 | 314.988 | 1926.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 6.568 | 4.789 | 3.740 | 1.803 | 2.457 |
| baseline | 1024 | 6.814 | 5.035 | 3.986 | 2.049 | 2.457 |
| baseline | 4096 | 7.424 | 5.645 | 4.596 | 2.658 | 2.457 |
| candidate | 1 | 6.408 | 4.629 | 3.580 | 1.799 | 2.457 |
| candidate | 1024 | 6.646 | 4.867 | 3.818 | 2.037 | 2.457 |
| candidate | 4096 | 7.232 | 5.453 | 4.404 | 2.623 | 2.457 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.674 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.674 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.5 | 7.303 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.5 | 7.307 |
| baseline | verified | 7178677 | 0 | 0.0000 | 0/0/0 | 0 | 902.5 | 7.307 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.725 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.725 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.4 | 7.318 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.4 | 7.326 |
| candidate | verified | 7443301 | 0 | 0.0000 | 0/0/0 | 0 | 869.4 | 7.326 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 57.46 | 55.87 | -2.8% | 5/6 | 0 | 0 |
| jit | ping0 | 61.65 | 61.82 | 0.3% | 3/6 | 0 | 0 |
| jit | ping8 | 62.12 | 61.09 | -1.7% | 5/6 | 0 | 0 |
| jit | ping | 65.50 | 61.15 | -6.6% | 5/6 | 0 | 0 |
| jit | ping125 | 71.60 | 67.56 | -5.6% | 4/6 | 0 | 0 |
| jit | binary16 | 73.86 | 68.13 | -7.8% | 5/6 | 0 | 0 |
| jit | text16 | 80.05 | 77.21 | -3.5% | 4/6 | 0 | 0 |
| jit | binary125 | 77.37 | 77.01 | -0.5% | 3/6 | 0 | 0 |
| jit | text125 | 166.50 | 81.94 | -50.8% | 6/6 | 0 | 0 |
| jit | binary4096 | 291.04 | 269.35 | -7.5% | 5/6 | 0 | 0 |
| jit | ascii4096 | 2729.00 | 379.17 | -86.1% | 6/6 | 0 | 0 |
| jit | utf8 | 4633.52 | 1992.33 | -57.0% | 6/6 | 0 | 0 |
| jit | fragmented | 4605.80 | 2062.72 | -55.2% | 6/6 | 0 | 0 |
| jit | deflate | 3061.33 | 781.23 | -74.5% | 6/6 | 0 | 0 |
| aot | state | 49.79 | 47.58 | -4.4% | 5/6 | 0 | 0 |
| aot | ping0 | 55.39 | 51.63 | -6.8% | 5/6 | 0 | 0 |
| aot | ping8 | 54.31 | 52.74 | -2.9% | 5/6 | 0 | 0 |
| aot | ping | 54.19 | 52.71 | -2.7% | 4/6 | 0 | 0 |
| aot | ping125 | 62.34 | 58.47 | -6.2% | 5/6 | 0 | 0 |
| aot | binary16 | 62.62 | 58.45 | -6.7% | 5/6 | 0 | 0 |
| aot | text16 | 71.36 | 63.62 | -10.8% | 6/6 | 0 | 0 |
| aot | binary125 | 68.84 | 65.46 | -4.9% | 5/6 | 0 | 0 |
| aot | text125 | 176.22 | 72.70 | -58.7% | 6/6 | 0 | 0 |
| aot | binary4096 | 352.11 | 283.02 | -19.6% | 6/6 | 0 | 0 |
| aot | ascii4096 | 3980.60 | 398.25 | -90.0% | 6/6 | 0 | 0 |
| aot | utf8 | 5048.39 | 1903.64 | -62.3% | 6/6 | 0 | 0 |
| aot | fragmented | 5017.27 | 2013.12 | -59.9% | 6/6 | 0 | 0 |
| aot | deflate | 4117.96 | 660.71 | -84.0% | 6/6 | 0 | 0 |

## TCP echo

Four alternating pairs. One sender and one server worker on separate CPU pairs, 16 persistent connections and a single outstanding request per connection. All replies are verified. Latency starts before frame encoding. CPU and RSS are process measurements. Message, allocation and GC counts sum four runs. Setup includes admission and warm-up. The last three columns cover steady traffic only.

| Case | Build | k/s | Server µs | Client µs | p99 µs | RSS MiB | Messages | Blank B | Setup B | Timed B | Gen 0/1/2 | Pause µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ping | baseline | 212.59 | 3.79 | 3.32 | 111.0 | 6.406 | 1691488 | 0 | 57056 | 0 | 0/0/0 | 0 |
| ping | candidate | 186.71 | 4.36 | 3.77 | 129.5 | 6.375 | 1484352 | 0 | 55008 | 0 | 0/0/0 | 0 |
| binary | baseline | 108.95 | 7.76 | 6.36 | 217.5 | 6.344 | 895792 | 0 | 75904 | 0 | 0/0/0 | 0 |
| binary | candidate | 106.25 | 7.86 | 6.46 | 223.0 | 6.379 | 854224 | 0 | 73856 | 0 | 0/0/0 | 0 |
| ascii | baseline | 76.84 | 11.78 | 6.27 | 304.0 | 6.377 | 609152 | 0 | 75904 | 0 | 0/0/0 | 0 |
| ascii | candidate | 113.99 | 7.61 | 6.15 | 192.0 | 6.348 | 884384 | 0 | 73856 | 0 | 0/0/0 | 0 |
| utf8 | baseline | 71.63 | 12.73 | 6.04 | 321.5 | 6.410 | 558928 | 0 | 75904 | 0 | 0/0/0 | 0 |
| utf8 | candidate | 88.39 | 10.10 | 6.51 | 262.5 | 6.408 | 699824 | 0 | 73856 | 0 | 0/0/0 | 0 |
| deflate | baseline | 82.18 | 10.83 | 4.83 | 229.0 | 7.074 | 642464 | 0 | 675104 | 0 | 0/0/0 | 0 |
| deflate | candidate | 151.27 | 5.68 | 3.82 | 149.0 | 7.115 | 1170208 | 0 | 673056 | 0 | 0/0/0 | 0 |

## TCP echo with CPU pairs swapped

Four alternating pairs. One sender and one server worker on separate CPU pairs, 16 persistent connections and a single outstanding request per connection. All replies are verified. Latency starts before frame encoding. CPU and RSS are process measurements. Message, allocation and GC counts sum four runs. Setup includes admission and warm-up. The last three columns cover steady traffic only.

| Case | Build | k/s | Server µs | Client µs | p99 µs | RSS MiB | Messages | Blank B | Setup B | Timed B | Gen 0/1/2 | Pause µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ping | baseline | 212.67 | 3.76 | 3.58 | 107.0 | 6.340 | 1712208 | 0 | 57056 | 0 | 0/0/0 | 0 |
| ping | candidate | 218.30 | 3.57 | 3.48 | 109.0 | 6.336 | 1762400 | 0 | 55008 | 0 | 0/0/0 | 0 |
| binary | baseline | 119.35 | 6.96 | 5.99 | 208.5 | 6.410 | 965376 | 0 | 75904 | 0 | 0/0/0 | 0 |
| binary | candidate | 121.35 | 7.15 | 5.46 | 196.5 | 6.354 | 957104 | 0 | 73856 | 0 | 0/0/0 | 0 |
| ascii | baseline | 82.55 | 10.74 | 5.82 | 267.0 | 6.363 | 683264 | 0 | 75904 | 0 | 0/0/0 | 0 |
| ascii | candidate | 108.57 | 8.08 | 5.77 | 202.0 | 6.350 | 855504 | 0 | 73856 | 0 | 0/0/0 | 0 |
| utf8 | baseline | 66.87 | 13.34 | 7.45 | 324.5 | 6.285 | 529232 | 0 | 75904 | 0 | 0/0/0 | 0 |
| utf8 | candidate | 97.74 | 8.73 | 6.20 | 254.0 | 6.379 | 775504 | 0 | 73856 | 0 | 0/0/0 | 0 |
| deflate | baseline | 83.49 | 10.74 | 4.55 | 232.0 | 7.123 | 678576 | 0 | 675104 | 0 | 0/0/0 | 0 |
| deflate | candidate | 150.56 | 5.45 | 4.12 | 144.0 | 7.063 | 1185872 | 0 | 673056 | 0 | 0/0/0 | 0 |

## Connection churn

One process per row. Four cohorts of 4,096 new echo connections, each upgraded, sent one 4 KiB text message, verified and closed. Server CPU and managed allocations per connection include close. RSS and managed heap estimates are in MiB. No forced GC.

| Case | Build | CPU µs | Allocated B | First RSS | Fourth RSS | Closed RSS | Closed heap | Gen 0/1/2 | Pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ascii | baseline | 68.4 | 173.9 | 7.46 | 9.33 | 9.33 | 0.84 | 1/0/0 | 0.73 |
| ascii | candidate | 58.0 | 166.0 | 7.45 | 9.33 | 9.33 | 0.81 | 1/0/0 | 2.632 |
| deflate | baseline | 98.9 | 9660.0 | 95.22 | 120.80 | 120.80 | 38.22 | 9/3/1 | 36.791 |
| deflate | candidate | 79.3 | 9652.1 | 95.22 | 120.79 | 120.79 | 38.19 | 9/3/1 | 42.472 |
