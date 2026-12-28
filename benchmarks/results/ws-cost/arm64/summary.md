# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 260.90 | 4/4 | 5.81 | 0.67 | 5.14 | 9.47 | 279.5 | 381.5 | 278.720 | 531350.0 |
| candidate | 257.23 | 0/4 | 5.85 | 0.67 | 5.17 | 9.62 | 282.0 | 373.0 | 276.520 | 547250.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 8.043 | 3.753 | 3.445 | 1.762 | 3.527 |
| baseline | 1024 | 8.285 | 3.995 | 3.688 | 2.004 | 3.527 |
| baseline | 4096 | 8.895 | 4.604 | 4.297 | 2.613 | 3.527 |
| candidate | 1 | 8.043 | 3.753 | 3.445 | 1.762 | 3.527 |
| candidate | 1024 | 8.277 | 3.987 | 3.680 | 1.996 | 3.527 |
| candidate | 4096 | 8.863 | 4.573 | 4.266 | 2.582 | 3.527 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.324 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.324 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.8 | 8.891 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.8 | 8.891 |
| baseline | verified | 4027526 | 0 | 0.0000 | 0/0/0 | 0 | 902.8 | 8.891 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.318 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.2 | 4.318 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.8 | 8.850 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.8 | 8.850 |
| candidate | verified | 4074838 | 0 | 0.0000 | 0/0/0 | 0 | 869.8 | 8.850 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 84.00 | 82.08 | -2.3% | 6/6 | 0 | 0 |
| jit | ping0 | 90.03 | 88.90 | -1.3% | 6/6 | 0 | 0 |
| jit | ping8 | 91.39 | 90.43 | -1.1% | 6/6 | 0 | 0 |
| jit | ping | 90.96 | 90.72 | -0.3% | 5/6 | 0 | 0 |
| jit | ping125 | 103.12 | 102.07 | -1.0% | 6/6 | 0 | 0 |
| jit | binary16 | 102.63 | 101.72 | -0.9% | 6/6 | 0 | 0 |
| jit | text16 | 115.62 | 110.52 | -4.4% | 6/6 | 0 | 0 |
| jit | binary125 | 114.43 | 113.41 | -0.9% | 6/6 | 0 | 0 |
| jit | text125 | 194.46 | 130.27 | -33.0% | 6/6 | 0 | 0 |
| jit | binary4096 | 365.30 | 349.81 | -4.2% | 6/6 | 0 | 0 |
| jit | ascii4096 | 2798.36 | 538.54 | -80.8% | 6/6 | 0 | 0 |
| jit | utf8 | 4754.97 | 2401.57 | -49.5% | 6/6 | 0 | 0 |
| jit | fragmented | 4826.36 | 2582.57 | -46.5% | 6/6 | 0 | 0 |
| jit | deflate | 3424.94 | 1179.28 | -65.6% | 6/6 | 0 | 0 |
| aot | state | 65.71 | 63.67 | -3.1% | 6/6 | 0 | 0 |
| aot | ping0 | 67.64 | 64.59 | -4.5% | 6/6 | 0 | 0 |
| aot | ping8 | 69.38 | 66.01 | -4.9% | 6/6 | 0 | 0 |
| aot | ping | 68.39 | 66.23 | -3.2% | 6/6 | 0 | 0 |
| aot | ping125 | 77.30 | 76.23 | -1.4% | 6/6 | 0 | 0 |
| aot | binary16 | 81.92 | 76.77 | -6.3% | 6/6 | 0 | 0 |
| aot | text16 | 93.59 | 86.73 | -7.3% | 6/6 | 0 | 0 |
| aot | binary125 | 89.77 | 88.77 | -1.1% | 6/6 | 0 | 0 |
| aot | text125 | 167.22 | 107.79 | -35.5% | 6/6 | 0 | 0 |
| aot | binary4096 | 324.71 | 305.69 | -5.9% | 6/6 | 0 | 0 |
| aot | ascii4096 | 2749.00 | 500.09 | -81.8% | 6/6 | 0 | 0 |
| aot | utf8 | 4560.28 | 2412.09 | -47.1% | 6/6 | 0 | 0 |
| aot | fragmented | 4671.87 | 2554.28 | -45.3% | 6/6 | 0 | 0 |
| aot | deflate | 3232.95 | 996.22 | -69.2% | 6/6 | 0 | 0 |

## Connection churn

One process per row. Four cohorts of 4,096 new echo connections, each upgraded, sent one 4 KiB text message, verified and closed. Server CPU and managed allocations per connection include close. RSS and managed heap estimates are in MiB. No forced GC.

| Case | Build | CPU µs | Allocated B | First RSS | Fourth RSS | Closed RSS | Closed heap | Gen 0/1/2 | Pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ascii | baseline | 93.4 | 173.9 | 8.89 | 10.85 | 10.85 | 0.84 | 1/0/0 | 0.787 |
| ascii | candidate | 90.3 | 166.0 | 8.91 | 10.83 | 10.83 | 0.81 | 1/0/0 | 0.79 |
| deflate | baseline | 105.0 | 9660.0 | 96.76 | 163.61 | 145.15 | 38.22 | 9/3/1 | 20.065 |
| deflate | candidate | 102.5 | 8500.1 | 92.07 | 193.34 | 174.96 | 33.73 | 6/3/1 | 18.803 |

## Compressed connection churn

This separate comparison isolates the input buffer change. Private uses one staging buffer per stream. Shared uses one per thread. Each stream has a private inflater in both versions. Three alternating pairs, each with 16 cohorts of 4,096 connections. See [churn host and binaries](churn.txt) for the hardware used in this run. Medians across processes. CPU and allocation per lifetime. RSS at the four live checkpoints, RSS after close and the highest reported peak working set are in MiB. Collections and pause time cover each run.

| Buffer | CPU µs | Allocated B | 1 | 4 | 8 | 16 | Closed | Peak | Gen 0/1/2 | Pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| private | 89.7 | 9610.4 | 96.75 | 163.58 | 229.69 | 350.60 | 350.61 | 350.61 | 26/8/3 | 64.84 |
| shared | 85.1 | 8458.4 | 92.08 | 193.35 | 279.64 | 207.88 | 188.39 | 323.73 | 35/8/2 | 59.47 |
