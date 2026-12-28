# C# WebSocket costs

Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.

| Build | k/s | Throughput wins | Server µs | User µs | System µs | Client µs | p99 µs | p99.9 µs | Paced k/s | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | 530.13 | 2/4 | 3.42 | 0.46 | 2.95 | 4.10 | 147.0 | 179.5 | 314.988 | 190.0 |
| candidate | 532.70 | 2/4 | 3.40 | 0.47 | 2.94 | 4.01 | 148.5 | 209.0 | 314.988 | 188.0 |

## Idle process memory

Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.

| Build | Sessions | RSS | PSS | Private | Anonymous | Crypto |
|---|---:|---:|---:|---:|---:|---:|
| baseline | 1 | 9.854 | 4.193 | 3.762 | 1.953 | 4.484 |
| baseline | 1024 | 10.100 | 4.439 | 4.008 | 2.199 | 4.484 |
| baseline | 4096 | 10.709 | 5.049 | 4.617 | 2.809 | 4.484 |
| candidate | 1 | 9.873 | 4.201 | 3.771 | 1.953 | 4.484 |
| candidate | 1024 | 10.111 | 4.439 | 4.010 | 2.191 | 4.484 |
| candidate | 4096 | 10.697 | 5.025 | 4.596 | 2.777 | 4.484 |

## Server GC diagnostics

The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.

| Build | End | Count | Allocated B | B/count | Gen 0/1/2 | Pause µs | Heap KiB | RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| baseline | blank | – | 0 | – | 0/0/0 | 0 | 128.1 | 4.934 |
| baseline | ready | – | 0 | – | 0/0/0 | 0 | 128.1 | 4.934 |
| baseline | admitted | 16384 | 3226688 | 196.9414 | 0/0/0 | 0 | 902.7 | 10.748 |
| baseline | warm | – | 0 | – | 0/0/0 | 0 | 902.7 | 10.752 |
| baseline | verified | 8558416 | 0 | 0.0000 | 0/0/0 | 0 | 902.7 | 10.752 |
| candidate | blank | – | 0 | – | 0/0/0 | 0 | 128.1 | 4.973 |
| candidate | ready | – | 0 | – | 0/0/0 | 0 | 128.1 | 4.973 |
| candidate | admitted | 16384 | 3095616 | 188.9414 | 0/0/0 | 0 | 869.7 | 10.705 |
| candidate | warm | – | 0 | – | 0/0/0 | 0 | 869.7 | 10.707 |
| candidate | verified | 8458007 | 0 | 0.0000 | 0/0/0 | 0 | 869.7 | 10.709 |

The first two intervals have no traffic. After the final reading a 4 KiB array registered 4120 to 4120 allocated bytes.

## Isolated callback cost

Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.

| Compiler | Case | Baseline ns | Candidate ns | Change | Candidate wins | Baseline B | Candidate B |
|---|---:|---:|---:|---:|---:|---:|---:|
| jit | state | 53.18 | 51.17 | -3.8% | 6/6 | 0 | 0 |
| jit | ping0 | 54.97 | 53.51 | -2.7% | 4/6 | 0 | 0 |
| jit | ping8 | 55.48 | 54.67 | -1.5% | 4/6 | 0 | 0 |
| jit | ping | 57.13 | 54.35 | -4.9% | 5/6 | 0 | 0 |
| jit | ping125 | 61.82 | 60.52 | -2.1% | 5/6 | 0 | 0 |
| jit | binary16 | 60.74 | 58.84 | -3.1% | 5/6 | 0 | 0 |
| jit | text16 | 70.08 | 63.38 | -9.6% | 6/6 | 0 | 0 |
| jit | binary125 | 66.51 | 64.35 | -3.2% | 5/6 | 0 | 0 |
| jit | text125 | 127.10 | 69.87 | -45.0% | 6/6 | 0 | 0 |
| jit | binary4096 | 261.07 | 235.16 | -9.9% | 6/6 | 0 | 0 |
| jit | ascii4096 | 1886.84 | 316.19 | -83.2% | 6/6 | 0 | 0 |
| jit | utf8 | 4097.43 | 1909.99 | -53.4% | 6/6 | 0 | 0 |
| jit | fragmented | 4217.55 | 2037.92 | -51.7% | 6/6 | 0 | 0 |
| jit | deflate | 2228.07 | 670.74 | -69.9% | 6/6 | 0 | 0 |
| aot | state | 46.79 | 45.00 | -3.8% | 6/6 | 0 | 0 |
| aot | ping0 | 50.25 | 48.72 | -3.0% | 5/6 | 0 | 0 |
| aot | ping8 | 50.85 | 49.18 | -3.3% | 5/6 | 0 | 0 |
| aot | ping | 51.25 | 50.87 | -0.7% | 5/6 | 0 | 0 |
| aot | ping125 | 57.13 | 54.15 | -5.2% | 5/6 | 0 | 0 |
| aot | binary16 | 56.06 | 55.47 | -1.1% | 4/6 | 0 | 0 |
| aot | text16 | 63.58 | 59.36 | -6.6% | 5/6 | 0 | 0 |
| aot | binary125 | 62.07 | 59.57 | -4.0% | 5/6 | 0 | 0 |
| aot | text125 | 122.09 | 65.32 | -46.5% | 6/6 | 0 | 0 |
| aot | binary4096 | 309.31 | 252.81 | -18.3% | 6/6 | 0 | 0 |
| aot | ascii4096 | 1927.69 | 327.08 | -83.0% | 6/6 | 0 | 0 |
| aot | utf8 | 4934.46 | 1963.04 | -60.2% | 6/6 | 0 | 0 |
| aot | fragmented | 4943.71 | 2062.29 | -58.3% | 6/6 | 0 | 0 |
| aot | deflate | 2142.14 | 594.45 | -72.2% | 6/6 | 0 | 0 |

## Connection churn

One process per row. Four cohorts of 4,096 new echo connections, each upgraded, sent one 4 KiB text message, verified and closed. Server CPU and managed allocations per connection include close. RSS and managed heap estimates are in MiB. No forced GC.

| Case | Build | CPU µs | Allocated B | First RSS | Fourth RSS | Closed RSS | Closed heap | Gen 0/1/2 | Pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ascii | baseline | 48.8 | 173.9 | 10.95 | 12.78 | 12.78 | 0.84 | 1/0/0 | 0.647 |
| ascii | candidate | 51.3 | 166.0 | 10.94 | 12.74 | 12.74 | 0.81 | 1/0/0 | 0.595 |
| deflate | baseline | 58.6 | 9660.0 | 98.66 | 107.44 | 58.58 | 38.22 | 9/3/1 | 22.811 |
| deflate | candidate | 58.6 | 8500.1 | 93.99 | 156.97 | 108.12 | 33.73 | 6/3/1 | 23.955 |

## Compressed connection churn

This separate comparison isolates the input buffer change. Private uses one staging buffer per stream. Shared uses one per thread. Each stream has a private inflater in both versions. Three alternating pairs, each with 16 cohorts of 4,096 connections. See [churn host and binaries](churn.txt) for the hardware used in this run. Medians across processes. CPU and allocation per lifetime. RSS at the four live checkpoints, RSS after close and the highest reported peak working set are in MiB. Collections and pause time cover each run.

| Buffer | CPU µs | Allocated B | 1 | 4 | 8 | 16 | Closed | Peak | Gen 0/1/2 | Pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| private | 92.2 | 9610.4 | 98.55 | 107.32 | 171.28 | 275.83 | 226.98 | 275.83 | 26/8/3 | 64.14 |
| shared | 92.0 | 8458.5 | 93.92 | 156.92 | 212.26 | 134.02 | 85.16 | 236.77 | 35/8/2 | 63.29 |
