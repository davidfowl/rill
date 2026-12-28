# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 170.45 | 1/4 | 10.94 | 1.02 | 9.90 | 12.41 | 445.0 | 1585.0 | 175.714 | 3133800.0 |
| candidate | 170.50 | 3/4 | 10.90 | 1.05 | 9.86 | 12.35 | 448.0 | 1566.5 | 171.854 | 3275550.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 10.014 | 4.332 | 3.906 | 1.949 | 4.422 |
| baseline | 1024 | 10.260 | 4.578 | 4.152 | 2.195 | 4.422 |
| baseline | 4096 | 10.869 | 5.187 | 4.762 | 2.805 | 4.422 |
| candidate | 1 | 10.041 | 4.356 | 3.932 | 1.949 | 4.422 |
| candidate | 1024 | 10.279 | 4.595 | 4.170 | 2.188 | 4.422 |
| candidate | 4096 | 10.865 | 5.181 | 4.756 | 2.773 | 4.422 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.1 | 5.121 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.1 | 5.121 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.7 | 10.887 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.7 | 10.889 |
| baseline | verified | 2588449 | 0 | 0.0000 | 0/0/0 | 0 | 902.7 | 10.889 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.1 | 5.016 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.1 | 5.016 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.7 | 10.734 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.7 | 10.736 |
| candidate | verified | 2609507 | 0 | 0.0000 | 0/0/0 | 0 | 869.7 | 10.740 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 67.30 | 64.05 | -4.8% | 5/6 | 0 | 0 |
| jit | ping0 | 73.44 | 71.77 | -2.3% | 6/6 | 0 | 0 |
| jit | ping8 | 73.66 | 71.89 | -2.4% | 6/6 | 0 | 0 |
| jit | ping | 75.64 | 72.92 | -3.6% | 6/6 | 0 | 0 |
| jit | ping125 | 84.59 | 78.64 | -7.0% | 6/6 | 0 | 0 |
| jit | binary16 | 86.36 | 81.33 | -5.8% | 6/6 | 0 | 0 |
| jit | text16 | 98.91 | 88.72 | -10.3% | 6/6 | 0 | 0 |
| jit | binary125 | 95.14 | 86.97 | -8.6% | 6/6 | 0 | 0 |
| jit | text125 | 212.58 | 97.64 | -54.1% | 6/6 | 0 | 0 |
| jit | binary4096 | 350.24 | 320.51 | -8.5% | 6/6 | 0 | 0 |
| jit | ascii4096 | 4185.49 | 446.44 | -89.3% | 6/6 | 0 | 0 |
| jit | utf8 | 5320.39 | 2721.05 | -48.9% | 6/6 | 0 | 0 |
| jit | fragmented | 5431.00 | 2854.68 | -47.4% | 6/6 | 0 | 0 |
| jit | deflate | 4696.10 | 1008.81 | -78.5% | 6/6 | 0 | 0 |
| aot | state | 58.54 | 55.43 | -5.3% | 5/6 | 0 | 0 |
| aot | ping0 | 66.25 | 64.28 | -3.0% | 6/6 | 0 | 0 |
| aot | ping8 | 66.39 | 65.09 | -2.0% | 5/6 | 0 | 0 |
| aot | ping | 66.58 | 64.45 | -3.2% | 6/6 | 0 | 0 |
| aot | ping125 | 74.52 | 72.72 | -2.4% | 6/6 | 0 | 0 |
| aot | binary16 | 74.98 | 78.13 | 4.2% | 0/6 | 0 | 0 |
| aot | text16 | 89.40 | 83.47 | -6.6% | 6/6 | 0 | 0 |
| aot | binary125 | 83.47 | 87.06 | 4.3% | 0/6 | 0 | 0 |
| aot | text125 | 206.41 | 96.89 | -53.1% | 6/6 | 0 | 0 |
| aot | binary4096 | 415.26 | 348.43 | -16.1% | 6/6 | 0 | 0 |
| aot | ascii4096 | 4252.10 | 486.16 | -88.6% | 6/6 | 0 | 0 |
| aot | utf8 | 5382.90 | 2462.62 | -54.3% | 6/6 | 0 | 0 |
| aot | fragmented | 5511.10 | 2661.95 | -51.7% | 6/6 | 0 | 0 |
| aot | deflate | 4532.49 | 838.15 | -81.5% | 6/6 | 0 | 0 |
