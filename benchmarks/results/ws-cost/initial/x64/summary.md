# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 215.17 | 1/4 | 8.30 | 0.75 | 7.54 | 10.14 | 352.5 | 906.0 | 225.945 | 1503800.0 |
| candidate | 216.14 | 3/4 | 8.29 | 0.73 | 7.54 | 10.17 | 337.0 | 569.5 | 228.329 | 1474550.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 9.896 | 4.299 | 3.877 | 1.951 | 4.422 |
| baseline | 1024 | 10.143 | 4.545 | 4.123 | 2.197 | 4.422 |
| baseline | 4096 | 10.752 | 5.154 | 4.732 | 2.807 | 4.422 |
| candidate | 1 | 9.877 | 4.325 | 3.906 | 1.949 | 4.422 |
| candidate | 1024 | 10.115 | 4.563 | 4.145 | 2.188 | 4.422 |
| candidate | 4096 | 10.701 | 5.149 | 4.730 | 2.773 | 4.422 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.1 | 4.979 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.1 | 4.979 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.7 | 10.744 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.7 | 10.746 |
| baseline | verified | 3522498 | 0 | 0.0000 | 0/0/0 | 0 | 902.7 | 10.746 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.1 | 4.961 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.1 | 4.961 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.7 | 10.650 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.7 | 10.656 |
| candidate | verified | 3498222 | 0 | 0.0000 | 0/0/0 | 0 | 869.7 | 10.656 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 54.06 | 51.17 | -5.3% | 6/6 | 0 | 0 |
| jit | ping | 60.04 | 65.84 | 9.7% | 0/6 | 0 | 0 |
| jit | binary125 | 72.98 | 71.54 | -2.0% | 5/6 | 0 | 0 |
| jit | text125 | 137.02 | 79.70 | -41.8% | 6/6 | 0 | 0 |
| jit | binary4096 | 252.09 | 252.83 | 0.3% | 3/6 | 0 | 0 |
| jit | ascii4096 | 2493.58 | 361.85 | -85.5% | 6/6 | 0 | 0 |
| jit | utf8 | 4142.29 | 1815.29 | -56.2% | 6/6 | 0 | 0 |
| jit | fragmented | 4203.57 | 1905.13 | -54.7% | 6/6 | 0 | 0 |
| jit | deflate | 2905.29 | 740.64 | -74.5% | 6/6 | 0 | 0 |
| aot | state | 46.98 | 45.07 | -4.1% | 6/6 | 0 | 0 |
| aot | ping | 52.45 | 56.00 | 6.8% | 0/6 | 0 | 0 |
| aot | binary125 | 64.45 | 64.29 | -0.2% | 4/6 | 0 | 0 |
| aot | text125 | 163.96 | 72.26 | -55.9% | 6/6 | 0 | 0 |
| aot | binary4096 | 335.66 | 272.07 | -18.9% | 6/6 | 0 | 0 |
| aot | ascii4096 | 3700.24 | 383.10 | -89.6% | 6/6 | 0 | 0 |
| aot | utf8 | 4684.43 | 1830.37 | -60.9% | 6/6 | 0 | 0 |
| aot | fragmented | 4747.79 | 1910.96 | -59.8% | 6/6 | 0 | 0 |
| aot | deflate | 3874.28 | 630.77 | -83.7% | 6/6 | 0 | 0 |
