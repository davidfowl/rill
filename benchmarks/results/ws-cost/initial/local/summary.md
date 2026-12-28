# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 461.08 | 3/4 | 3.66 | 0.53 | 3.11 | 4.91 | 288.5 | 1132.5 | 314.986 | 5566.5 |
| candidate | 451.99 | 1/4 | 3.70 | 0.57 | 3.14 | 5.12 | 291.0 | 1088.0 | 314.988 | 2710.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 6.549 | 4.770 | 3.721 | 1.801 | 2.457 |
| baseline | 1024 | 6.795 | 5.016 | 3.967 | 2.047 | 2.457 |
| baseline | 4096 | 7.404 | 5.625 | 4.576 | 2.656 | 2.457 |
| candidate | 1 | 6.502 | 4.723 | 3.674 | 1.801 | 2.457 |
| candidate | 1024 | 6.740 | 4.961 | 3.912 | 2.039 | 2.457 |
| candidate | 4096 | 7.326 | 5.547 | 4.498 | 2.625 | 2.457 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.789 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.789 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.5 | 7.418 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.5 | 7.420 |
| baseline | verified | 7106153 | 0 | 0.0000 | 0/0/0 | 0 | 902.5 | 7.420 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.717 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.0 | 3.717 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.4 | 7.311 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.4 | 7.314 |
| candidate | verified | 7042694 | 0 | 0.0000 | 0/0/0 | 0 | 869.4 | 7.314 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 56.48 | 54.72 | -3.1% | 5/6 | 0 | 0 |
| jit | ping | 64.24 | 69.07 | 7.5% | 1/6 | 0 | 0 |
| jit | binary125 | 76.39 | 75.17 | -1.6% | 3/6 | 0 | 0 |
| jit | text125 | 144.49 | 87.01 | -39.8% | 6/6 | 0 | 0 |
| jit | binary4096 | 266.14 | 270.24 | 1.5% | 2/6 | 0 | 0 |
| jit | ascii4096 | 2643.25 | 384.02 | -85.5% | 6/6 | 0 | 0 |
| jit | utf8 | 4379.05 | 1953.41 | -55.4% | 6/6 | 0 | 0 |
| jit | fragmented | 4718.82 | 2062.92 | -56.3% | 6/6 | 0 | 0 |
| jit | deflate | 3044.08 | 755.68 | -75.2% | 6/6 | 0 | 0 |
| aot | state | 49.47 | 48.05 | -2.9% | 5/6 | 0 | 0 |
| aot | ping | 54.30 | 59.16 | 9.0% | 2/6 | 0 | 0 |
| aot | binary125 | 70.68 | 67.66 | -4.3% | 6/6 | 0 | 0 |
| aot | text125 | 179.08 | 76.27 | -57.4% | 6/6 | 0 | 0 |
| aot | binary4096 | 360.28 | 287.44 | -20.2% | 6/6 | 0 | 0 |
| aot | ascii4096 | 4050.23 | 403.94 | -90.0% | 6/6 | 0 | 0 |
| aot | utf8 | 5054.64 | 1956.68 | -61.3% | 6/6 | 0 | 0 |
| aot | fragmented | 5082.20 | 2061.70 | -59.4% | 6/6 | 0 | 0 |
| aot | deflate | 4140.66 | 658.12 | -84.1% | 6/6 | 0 | 0 |
