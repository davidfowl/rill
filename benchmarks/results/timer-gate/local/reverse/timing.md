# Object monitor and explicit lock

[Host and binaries](manifest.txt) · [Reset and cancellation](reset.csv) · [TCP trials](socket.csv) · [Worker allocations](../summary.md)

Each pair uses the same .NET 11 source. Stock locks a private object. Explicit locks a System.Threading.Lock. The checkpoint builds are excluded from these timing tables.

## Deadline index

Medians of six pairs with tiering disabled. One idle timer out of every 1,024 expires. The rest are extended and then cancelled. Drain covers all due timers in that run. Locked uses the shared wheel. Wheel uses the single-owner refresh path. The last column is the largest allocation delta during the refresh loop.

This repeat uses the original binaries and reverses the order within each pair. Allocation intervals are from the first rotation only.

| Index | Sessions | Gate | Reset ns | Drain µs | Cancel ns | Max reset B |
|---|---:|---:|---:|---:|---:|---:|
| heap | 4096 | stock | 120.04 | 1.93 | 125.71 | 0 |
| heap | 4096 | explicit | 108.66 | 1.65 | 118.78 | 0 |
| heap | 65536 | stock | 107.50 | 23.91 | 173.92 | 0 |
| heap | 65536 | explicit | 98.88 | 20.15 | 164.05 | 0 |
| locked | 4096 | stock | 23.73 | 39.15 | 25.96 | 0 |
| locked | 4096 | explicit | 16.44 | 38.90 | 19.60 | 0 |
| locked | 65536 | stock | 23.48 | 730.19 | 29.76 | 0 |
| locked | 65536 | explicit | 17.84 | 682.65 | 22.37 | 0 |
| wheel | 4096 | stock | 4.00 | 38.38 | 25.85 | 0 |
| wheel | 4096 | explicit | 4.20 | 39.10 | 19.55 | 0 |
| wheel | 65536 | stock | 4.42 | 637.65 | 29.78 | 0 |
| wheel | 65536 | explicit | 4.03 | 679.98 | 21.79 | 0 |

## Deadline pairs

Each column counts how often the explicit gate took less time than the monitor in the same round at the same population. This includes both sizes, six pairs each.

| Index | Faster reset | Faster drain | Faster cancellation |
|---|---:|---:|---:|
| heap | 10/12 | 10/12 | 8/12 |
| locked | 12/12 | 6/12 | 11/12 |
| wheel | 5/12 | 5/12 | 12/12 |

## Timed WebSockets

Medians of four pairs on disjoint logical CPUs with normal JIT tiering. The sample protocol handles 4,096 connections. Each trial verifies every active connection and four expirations. Latency starts at encoding in this saturation test. Allocation is process-wide and includes measurement and connection expiry. No scheduled p99 or per-request allocation claim follows from it.

| Index | Gate | k/s | Server µs | User µs | Client µs | Reply p99 µs | End RSS MiB | Alloc B | Gen 0 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| heap | stock | 273.58 | 5.45 | 0.887 | 6.61 | 291.0 | 46.87 | 19848 | 0.0 |
| heap | explicit | 278.78 | 5.63 | 0.871 | 6.45 | 287.0 | 46.86 | 19864 | 0.0 |
| wheel | stock | 270.92 | 5.65 | 0.688 | 6.25 | 310.0 | 46.94 | 19800 | 0.0 |
| wheel | explicit | 276.56 | 5.25 | 0.701 | 6.52 | 296.0 | 46.81 | 19800 | 0.0 |

## Paired comparisons

Each column counts trials in which the explicit lock had a better reading than the object monitor in the same round. Equal values count for neither.

| Index | Higher rate | Lower server CPU | Lower user CPU | Lower p99 |
|---|---:|---:|---:|---:|
| heap | 3/4 | 1/4 | 3/4 | 2/4 |
| wheel | 2/4 | 3/4 | 2/4 | 2/4 |
