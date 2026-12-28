# Object monitor and explicit lock

[Host and binaries](manifest.txt) · [Reset and cancellation](reset.csv) · [TCP trials](socket.csv) · [Worker allocations](summary.md)

Each pair uses the same .NET 11 source. Stock locks a private object. Explicit locks a System.Threading.Lock. The checkpoint builds are excluded from these timing tables.

## Deadline index

Medians of six pairs with tiering disabled. One idle timer out of every 1,024 expires. The rest are extended and then cancelled. Drain covers all due timers in that run. Locked uses the shared wheel. Wheel uses the single-owner refresh path. The last column is the largest allocation delta during the refresh loop.

| Index | Sessions | Gate | Reset ns | Drain µs | Cancel ns | Max reset B |
|---|---:|---:|---:|---:|---:|---:|
| heap | 4096 | stock | 116.36 | 1.70 | 123.48 | 0 |
| heap | 4096 | explicit | 109.10 | 1.62 | 115.81 | 0 |
| heap | 65536 | stock | 122.22 | 28.02 | 167.43 | 0 |
| heap | 65536 | explicit | 116.05 | 25.27 | 159.29 | 0 |
| locked | 4096 | stock | 27.43 | 46.70 | 35.10 | 0 |
| locked | 4096 | explicit | 21.14 | 46.56 | 25.82 | 0 |
| locked | 65536 | stock | 27.77 | 736.49 | 35.53 | 0 |
| locked | 65536 | explicit | 21.86 | 742.35 | 25.62 | 0 |
| wheel | 4096 | stock | 3.71 | 46.77 | 34.62 | 0 |
| wheel | 4096 | explicit | 3.74 | 46.43 | 25.08 | 0 |
| wheel | 65536 | stock | 3.80 | 736.35 | 35.80 | 0 |
| wheel | 65536 | explicit | 3.83 | 742.61 | 26.04 | 0 |

## Deadline pairs

Each column counts how often the explicit gate took less time than the monitor in the same round at the same population. This includes both sizes, six pairs each.

| Index | Faster reset | Faster drain | Faster cancellation |
|---|---:|---:|---:|
| heap | 12/12 | 8/12 | 12/12 |
| locked | 12/12 | 8/12 | 12/12 |
| wheel | 2/12 | 6/12 | 12/12 |

## Timed WebSockets

Medians of four pairs on disjoint logical CPUs with normal JIT tiering. The sample protocol handles 4,096 connections. Each trial verifies every active connection and four expirations. Latency starts at encoding in this saturation test. Allocation is process-wide and includes measurement and connection expiry. No scheduled p99 or per-request allocation claim follows from it.

| Index | Gate | k/s | Server µs | User µs | Client µs | Reply p99 µs | End RSS MiB | Alloc B | Gen 0 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| heap | stock | 195.96 | 9.64 | 1.167 | 9.71 | 257.0 | 50.43 | 19480 | 0.0 |
| heap | explicit | 196.49 | 9.59 | 1.169 | 9.81 | 250.5 | 50.44 | 19472 | 0.0 |
| wheel | stock | 197.09 | 9.47 | 0.951 | 9.77 | 288.5 | 50.44 | 19416 | 0.0 |
| wheel | explicit | 199.41 | 9.47 | 0.970 | 9.73 | 247.5 | 50.46 | 19416 | 0.0 |

## Paired comparisons

Each column counts trials in which the explicit lock had a better reading than the object monitor in the same round. Equal values count for neither.

| Index | Higher rate | Lower server CPU | Lower user CPU | Lower p99 |
|---|---:|---:|---:|---:|
| heap | 2/4 | 2/4 | 1/4 | 3/4 |
| wheel | 4/4 | 2/4 | 0/4 | 3/4 |
