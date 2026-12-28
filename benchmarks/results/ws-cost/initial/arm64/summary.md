# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 280.93 | 1/4 | 5.54 | 0.66 | 4.87 | 8.66 | 265.5 | 360.5 | 305.573 | 121500.0 |
| candidate | 284.12 | 3/4 | 5.51 | 0.62 | 4.89 | 8.52 | 255.0 | 335.0 | 306.225 | 113300.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 8.035 | 3.817 | 3.447 | 1.764 | 3.527 |
| baseline | 1024 | 8.277 | 4.059 | 3.689 | 2.006 | 3.527 |
| baseline | 4096 | 8.887 | 4.668 | 4.299 | 2.615 | 3.527 |
| candidate | 1 | 8.043 | 3.816 | 3.445 | 1.762 | 3.527 |
| candidate | 1024 | 8.277 | 4.050 | 3.680 | 1.996 | 3.527 |
| candidate | 4096 | 8.863 | 4.636 | 4.266 | 2.582 | 3.527 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.322 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.322 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.8 | 8.889 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.8 | 8.889 |
| baseline | verified | 4539302 | 0 | 0.0000 | 0/0/0 | 0 | 902.8 | 8.889 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.3 | 4.322 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.3 | 4.322 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.8 | 8.854 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.8 | 8.854 |
| candidate | verified | 4495691 | 0 | 0.0000 | 0/0/0 | 0 | 869.8 | 8.854 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 84.03 | 81.71 | -2.8% | 6/6 | 0 | 0 |
| jit | ping | 88.56 | 90.39 | 2.1% | 0/6 | 0 | 0 |
| jit | binary125 | 112.28 | 113.14 | 0.8% | 1/6 | 0 | 0 |
| jit | text125 | 200.28 | 131.13 | -34.5% | 6/6 | 0 | 0 |
| jit | binary4096 | 361.94 | 378.87 | 4.7% | 0/6 | 0 | 0 |
| jit | ascii4096 | 2808.42 | 569.39 | -79.7% | 6/6 | 0 | 0 |
| jit | utf8 | 4747.03 | 2425.07 | -48.9% | 6/6 | 0 | 0 |
| jit | fragmented | 4896.41 | 2600.49 | -46.9% | 6/6 | 0 | 0 |
| jit | deflate | 3425.14 | 1156.55 | -66.2% | 6/6 | 0 | 0 |
| aot | state | 65.74 | 63.79 | -3.0% | 6/6 | 0 | 0 |
| aot | ping | 67.96 | 70.43 | 3.6% | 0/6 | 0 | 0 |
| aot | binary125 | 85.80 | 86.35 | 0.6% | 2/6 | 0 | 0 |
| aot | text125 | 170.82 | 110.79 | -35.1% | 6/6 | 0 | 0 |
| aot | binary4096 | 322.11 | 330.40 | 2.6% | 0/6 | 0 | 0 |
| aot | ascii4096 | 2756.33 | 534.24 | -80.6% | 6/6 | 0 | 0 |
| aot | utf8 | 4559.06 | 2430.88 | -46.7% | 6/6 | 0 | 0 |
| aot | fragmented | 4665.42 | 2570.76 | -44.9% | 6/6 | 0 | 0 |
| aot | deflate | 3239.53 | 986.57 | -69.5% | 6/6 | 0 | 0 |
