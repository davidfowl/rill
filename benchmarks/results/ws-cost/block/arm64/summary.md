# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 276.46 | 2/4 | 5.60 | 0.68 | 4.92 | 8.78 | 264.5 | 359.5 | 298.673 | 221400.0 |
| candidate | 275.95 | 2/4 | 5.63 | 0.69 | 4.94 | 8.77 | 265.5 | 370.0 | 285.960 | 407900.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 8.043 | 3.753 | 3.445 | 1.762 | 3.527 |
| baseline | 1024 | 8.285 | 3.995 | 3.688 | 2.004 | 3.527 |
| baseline | 4096 | 8.895 | 4.604 | 4.297 | 2.613 | 3.527 |
| candidate | 1 | 8.041 | 3.752 | 3.445 | 1.762 | 3.527 |
| candidate | 1024 | 8.275 | 3.987 | 3.680 | 1.996 | 3.527 |
| candidate | 4096 | 8.861 | 4.573 | 4.266 | 2.582 | 3.527 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.318 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.318 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.8 | 8.885 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.8 | 8.885 |
| baseline | verified | 4288615 | 0 | 0.0000 | 0/0/0 | 0 | 902.8 | 8.885 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.3 | 4.320 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.3 | 4.320 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.8 | 8.852 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.8 | 8.852 |
| candidate | verified | 4205096 | 0 | 0.0000 | 0/0/0 | 0 | 869.8 | 8.852 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 83.90 | 82.10 | -2.1% | 6/6 | 0 | 0 |
| jit | ping0 | 89.87 | 89.21 | -0.7% | 6/6 | 0 | 0 |
| jit | ping8 | 91.38 | 90.53 | -0.9% | 6/6 | 0 | 0 |
| jit | ping | 90.88 | 91.28 | 0.4% | 2/6 | 0 | 0 |
| jit | ping125 | 103.09 | 102.90 | -0.2% | 5/6 | 0 | 0 |
| jit | binary16 | 102.52 | 102.22 | -0.3% | 5/6 | 0 | 0 |
| jit | text16 | 115.67 | 110.24 | -4.7% | 6/6 | 0 | 0 |
| jit | binary125 | 114.51 | 113.66 | -0.7% | 6/6 | 0 | 0 |
| jit | text125 | 194.56 | 129.95 | -33.2% | 6/6 | 0 | 0 |
| jit | binary4096 | 365.35 | 348.40 | -4.6% | 6/6 | 0 | 0 |
| jit | ascii4096 | 2795.47 | 539.49 | -80.7% | 6/6 | 0 | 0 |
| jit | utf8 | 4754.93 | 2399.55 | -49.5% | 6/6 | 0 | 0 |
| jit | fragmented | 4899.64 | 2578.85 | -47.4% | 6/6 | 0 | 0 |
| jit | deflate | 3427.64 | 1142.97 | -66.7% | 6/6 | 0 | 0 |
| aot | state | 65.84 | 63.45 | -3.6% | 6/6 | 0 | 0 |
| aot | ping0 | 67.79 | 65.45 | -3.5% | 6/6 | 0 | 0 |
| aot | ping8 | 69.35 | 67.15 | -3.2% | 6/6 | 0 | 0 |
| aot | ping | 68.52 | 66.59 | -2.8% | 6/6 | 0 | 0 |
| aot | ping125 | 77.26 | 75.59 | -2.2% | 6/6 | 0 | 0 |
| aot | binary16 | 81.80 | 78.44 | -4.1% | 6/6 | 0 | 0 |
| aot | text16 | 93.49 | 89.58 | -4.2% | 6/6 | 0 | 0 |
| aot | binary125 | 89.54 | 88.40 | -1.3% | 6/6 | 0 | 0 |
| aot | text125 | 167.05 | 107.39 | -35.7% | 6/6 | 0 | 0 |
| aot | binary4096 | 324.43 | 307.47 | -5.2% | 6/6 | 0 | 0 |
| aot | ascii4096 | 2752.20 | 499.67 | -81.8% | 6/6 | 0 | 0 |
| aot | utf8 | 4710.52 | 2410.11 | -48.8% | 6/6 | 0 | 0 |
| aot | fragmented | 4820.03 | 2552.23 | -47.0% | 6/6 | 0 | 0 |
| aot | deflate | 3225.60 | 992.54 | -69.2% | 6/6 | 0 | 0 |
