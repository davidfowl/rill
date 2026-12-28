# Object monitor and explicit lock

[Host and binaries](manifest.txt) · [Reset and cancellation](reset.csv) · [TCP trials](socket.csv) · [Worker allocations](summary.md)

Each pair uses the same .NET 11 source. Stock locks a private object. Explicit locks a System.Threading.Lock. The checkpoint builds are excluded from these timing tables.

## Deadline index

Medians of six pairs with tiering disabled. One idle timer out of every 1,024 expires. The rest are extended and then cancelled. Drain covers all due timers in that run. Locked uses the shared wheel. Wheel uses the single-owner refresh path. The last column is the largest allocation delta during the refresh loop.

| Index | Sessions | Gate | Reset ns | Drain µs | Cancel ns | Max reset B |
|---|---:|---:|---:|---:|---:|---:|
| heap | 4096 | stock | 128.19 | 1.50 | 145.37 | 0 |
| heap | 4096 | explicit | 117.37 | 1.36 | 126.37 | 0 |
| heap | 65536 | stock | 112.51 | 19.59 | 177.19 | 0 |
| heap | 65536 | explicit | 102.53 | 18.37 | 164.45 | 0 |
| locked | 4096 | stock | 25.35 | 53.65 | 33.25 | 0 |
| locked | 4096 | explicit | 15.94 | 54.76 | 24.88 | 0 |
| locked | 65536 | stock | 26.03 | 854.03 | 32.61 | 0 |
| locked | 65536 | explicit | 16.13 | 898.23 | 24.26 | 0 |
| wheel | 4096 | stock | 4.06 | 52.27 | 32.26 | 0 |
| wheel | 4096 | explicit | 4.15 | 56.24 | 23.97 | 0 |
| wheel | 65536 | stock | 4.18 | 870.57 | 32.99 | 0 |
| wheel | 65536 | explicit | 4.15 | 901.03 | 24.68 | 0 |

## Deadline pairs

Each column counts how often the explicit gate took less time than the monitor in the same round at the same population. This includes both sizes, six pairs each.

| Index | Faster reset | Faster drain | Faster cancellation |
|---|---:|---:|---:|
| heap | 12/12 | 10/12 | 12/12 |
| locked | 12/12 | 1/12 | 12/12 |
| wheel | 5/12 | 0/12 | 12/12 |

## Timed WebSockets

Medians of four pairs on disjoint logical CPUs with normal JIT tiering. The sample protocol handles 4,096 connections. Each trial verifies every active connection and four expirations. Latency starts at encoding in this saturation test. Allocation is process-wide and includes measurement and connection expiry. No scheduled p99 or per-request allocation claim follows from it.

| Index | Gate | k/s | Server µs | User µs | Client µs | Reply p99 µs | End RSS MiB | Alloc B | Gen 0 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| heap | stock | 163.42 | 11.50 | 1.315 | 11.90 | 333.0 | 51.88 | 20000 | 0.0 |
| heap | explicit | 144.76 | 11.64 | 1.323 | 12.69 | 610.5 | 51.85 | 19956 | 0.0 |
| wheel | stock | 164.16 | 11.29 | 1.064 | 11.89 | 350.5 | 51.98 | 19936 | 0.0 |
| wheel | explicit | 165.50 | 11.24 | 1.040 | 11.87 | 335.0 | 51.95 | 19936 | 0.0 |

## Paired comparisons

Each column counts trials in which the explicit lock had a better reading than the object monitor in the same round. Equal values count for neither.

| Index | Higher rate | Lower server CPU | Lower user CPU | Lower p99 |
|---|---:|---:|---:|---:|
| heap | 2/4 | 0/4 | 1/4 | 1/4 |
| wheel | 3/4 | 4/4 | 2/4 | 3/4 |
