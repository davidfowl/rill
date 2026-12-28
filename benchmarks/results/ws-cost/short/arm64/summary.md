# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 257.23 | 3/4 | 6.05 | 0.67 | 5.40 | 9.43 | 283.5 | 430.0 | 269.660 | 671600.0 |
| candidate | 253.13 | 1/4 | 6.11 | 0.65 | 5.46 | 9.61 | 298.5 | 509.5 | 267.311 | 721050.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 8.041 | 3.813 | 3.443 | 1.760 | 3.527 |
| baseline | 1024 | 8.283 | 4.055 | 3.686 | 2.002 | 3.527 |
| baseline | 4096 | 8.893 | 4.664 | 4.295 | 2.611 | 3.527 |
| candidate | 1 | 8.031 | 3.813 | 3.445 | 1.762 | 3.527 |
| candidate | 1024 | 8.266 | 4.048 | 3.680 | 1.996 | 3.527 |
| candidate | 4096 | 8.852 | 4.634 | 4.266 | 2.582 | 3.527 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.320 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.320 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.8 | 8.887 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.8 | 8.887 |
| baseline | verified | 4016802 | 0 | 0.0000 | 0/0/0 | 0 | 902.8 | 8.887 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.3 | 4.320 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.3 | 4.320 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.8 | 8.852 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.8 | 8.852 |
| candidate | verified | 4025622 | 0 | 0.0000 | 0/0/0 | 0 | 869.8 | 8.852 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 83.88 | 81.95 | -2.3% | 6/6 | 0 | 0 |
| jit | ping0 | 90.15 | 89.01 | -1.3% | 6/6 | 0 | 0 |
| jit | ping8 | 91.63 | 89.98 | -1.8% | 6/6 | 0 | 0 |
| jit | ping | 91.12 | 90.79 | -0.4% | 5/6 | 0 | 0 |
| jit | ping125 | 103.30 | 100.84 | -2.4% | 6/6 | 0 | 0 |
| jit | binary16 | 102.31 | 102.14 | -0.2% | 4/6 | 0 | 0 |
| jit | text16 | 115.41 | 111.09 | -3.7% | 6/6 | 0 | 0 |
| jit | binary125 | 114.42 | 111.18 | -2.8% | 6/6 | 0 | 0 |
| jit | text125 | 194.54 | 128.99 | -33.7% | 6/6 | 0 | 0 |
| jit | binary4096 | 364.73 | 381.42 | 4.6% | 0/6 | 0 | 0 |
| jit | ascii4096 | 2799.14 | 572.33 | -79.6% | 6/6 | 0 | 0 |
| jit | utf8 | 4865.43 | 2435.07 | -50.0% | 6/6 | 0 | 0 |
| jit | fragmented | 4912.37 | 2615.75 | -46.8% | 6/6 | 0 | 0 |
| jit | deflate | 3416.54 | 1152.69 | -66.3% | 6/6 | 0 | 0 |
| aot | state | 65.72 | 63.48 | -3.4% | 6/6 | 0 | 0 |
| aot | ping0 | 67.64 | 67.58 | -0.1% | 4/6 | 0 | 0 |
| aot | ping8 | 69.38 | 68.45 | -1.3% | 6/6 | 0 | 0 |
| aot | ping | 68.58 | 68.18 | -0.6% | 4/6 | 0 | 0 |
| aot | ping125 | 77.42 | 78.59 | 1.5% | 0/6 | 0 | 0 |
| aot | binary16 | 81.95 | 79.47 | -3.0% | 6/6 | 0 | 0 |
| aot | text16 | 93.51 | 91.11 | -2.6% | 6/6 | 0 | 0 |
| aot | binary125 | 89.84 | 91.48 | 1.8% | 0/6 | 0 | 0 |
| aot | text125 | 167.33 | 107.21 | -35.9% | 6/6 | 0 | 0 |
| aot | binary4096 | 324.72 | 343.99 | 5.9% | 0/6 | 0 | 0 |
| aot | ascii4096 | 2756.85 | 534.34 | -80.6% | 6/6 | 0 | 0 |
| aot | utf8 | 4640.36 | 2447.29 | -47.3% | 6/6 | 0 | 0 |
| aot | fragmented | 4748.45 | 2593.42 | -45.4% | 6/6 | 0 | 0 |
| aot | deflate | 3232.93 | 990.26 | -69.4% | 6/6 | 0 | 0 |
