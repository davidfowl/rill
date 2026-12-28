# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 540.65 | 3/4 | 3.39 | 0.46 | 2.93 | 3.95 | 147.0 | 190.5 | 314.988 | 182.0 |
| candidate | 532.86 | 1/4 | 3.42 | 0.46 | 2.97 | 4.07 | 149.5 | 185.5 | 314.988 | 188.5 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 9.859 | 4.244 | 3.816 | 1.949 | 4.484 |
| baseline | 1024 | 10.105 | 4.490 | 4.063 | 2.195 | 4.484 |
| baseline | 4096 | 10.715 | 5.100 | 4.672 | 2.805 | 4.484 |
| candidate | 1 | 9.898 | 4.265 | 3.836 | 1.953 | 4.410 |
| candidate | 1024 | 10.137 | 4.503 | 4.074 | 2.191 | 4.410 |
| candidate | 4096 | 10.723 | 5.089 | 4.660 | 2.777 | 4.410 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.1 | 5.043 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.1 | 5.043 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.7 | 10.871 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.7 | 10.879 |
| baseline | verified | 8474018 | 0 | 0.0000 | 0/0/0 | 0 | 902.7 | 10.879 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.1 | 5.082 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.1 | 5.082 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.7 | 10.875 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.7 | 10.885 |
| candidate | verified | 8510578 | 0 | 0.0000 | 0/0/0 | 0 | 869.7 | 10.885 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 52.87 | 51.36 | -2.9% | 6/6 | 0 | 0 |
| jit | ping0 | 54.60 | 53.01 | -2.9% | 5/6 | 0 | 0 |
| jit | ping8 | 55.11 | 54.41 | -1.3% | 6/6 | 0 | 0 |
| jit | ping | 56.94 | 53.95 | -5.3% | 6/6 | 0 | 0 |
| jit | ping125 | 61.40 | 60.09 | -2.1% | 5/6 | 0 | 0 |
| jit | binary16 | 60.34 | 58.59 | -2.9% | 6/6 | 0 | 0 |
| jit | text16 | 68.19 | 63.06 | -7.5% | 6/6 | 0 | 0 |
| jit | binary125 | 66.07 | 64.24 | -2.8% | 5/6 | 0 | 0 |
| jit | text125 | 126.50 | 69.49 | -45.1% | 6/6 | 0 | 0 |
| jit | binary4096 | 258.52 | 233.66 | -9.6% | 6/6 | 0 | 0 |
| jit | ascii4096 | 1870.66 | 314.12 | -83.2% | 6/6 | 0 | 0 |
| jit | utf8 | 4068.93 | 1895.45 | -53.4% | 6/6 | 0 | 0 |
| jit | fragmented | 4190.58 | 2022.68 | -51.7% | 6/6 | 0 | 0 |
| jit | deflate | 2204.55 | 662.45 | -70.0% | 6/6 | 0 | 0 |
| aot | state | 46.75 | 45.13 | -3.5% | 6/6 | 0 | 0 |
| aot | ping0 | 50.09 | 48.52 | -3.1% | 6/6 | 0 | 0 |
| aot | ping8 | 50.89 | 49.08 | -3.6% | 6/6 | 0 | 0 |
| aot | ping | 51.06 | 49.76 | -2.5% | 6/6 | 0 | 0 |
| aot | ping125 | 56.90 | 54.46 | -4.3% | 6/6 | 0 | 0 |
| aot | binary16 | 55.93 | 54.72 | -2.2% | 6/6 | 0 | 0 |
| aot | text16 | 63.30 | 59.14 | -6.6% | 6/6 | 0 | 0 |
| aot | binary125 | 61.92 | 59.54 | -3.8% | 6/6 | 0 | 0 |
| aot | text125 | 121.78 | 65.97 | -45.8% | 6/6 | 0 | 0 |
| aot | binary4096 | 308.32 | 252.69 | -18.0% | 6/6 | 0 | 0 |
| aot | ascii4096 | 1922.83 | 326.28 | -83.0% | 6/6 | 0 | 0 |
| aot | utf8 | 4955.37 | 1897.87 | -61.7% | 6/6 | 0 | 0 |
| aot | fragmented | 5011.32 | 1984.99 | -60.4% | 6/6 | 0 | 0 |
| aot | deflate | 2135.02 | 585.41 | -72.6% | 6/6 | 0 | 0 |
