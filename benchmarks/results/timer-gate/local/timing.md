# Object monitor and explicit lock

[Host and binaries](manifest.txt) · [Reset and cancellation](reset.csv) · [TCP trials](socket.csv) · [Worker allocations](summary.md)

Each pair uses the same .NET 11 source. Stock locks a private object. Explicit locks a System.Threading.Lock. The checkpoint builds are excluded from these timing tables.

## Deadline index

Medians of six pairs with tiering disabled. One idle timer out of every 1,024 expires. The rest are extended and then cancelled. Drain covers all due timers in that run. Locked uses the shared wheel. Wheel uses the single-owner refresh path. The last column is the largest allocation delta during the refresh loop.

| Index | Sessions | Gate | Reset ns | Drain µs | Cancel ns | Max reset B |
|---|---:|---:|---:|---:|---:|---:|
| heap | 4096 | stock | 105.61 | 1.91 | 127.45 | 0 |
| heap | 4096 | explicit | 103.55 | 1.78 | 119.32 | 0 |
| heap | 65536 | stock | 106.88 | 22.88 | 184.21 | 0 |
| heap | 65536 | explicit | 116.43 | 24.43 | 161.35 | 0 |
| locked | 4096 | stock | 23.24 | 38.74 | 26.13 | 0 |
| locked | 4096 | explicit | 16.66 | 39.58 | 19.84 | 0 |
| locked | 65536 | stock | 23.39 | 605.38 | 27.96 | 0 |
| locked | 65536 | explicit | 17.51 | 657.24 | 26.91 | 0 |
| wheel | 4096 | stock | 4.00 | 38.91 | 25.81 | 0 |
| wheel | 4096 | explicit | 4.18 | 39.37 | 20.48 | 0 |
| wheel | 65536 | stock | 3.91 | 651.96 | 29.40 | 0 |
| wheel | 65536 | explicit | 3.92 | 656.30 | 21.34 | 0 |

## Deadline pairs

Each column counts how often the explicit gate took less time than the monitor in the same round at the same population. This includes both sizes, six pairs each.

| Index | Faster reset | Faster drain | Faster cancellation |
|---|---:|---:|---:|
| heap | 7/12 | 6/12 | 10/12 |
| locked | 12/12 | 2/12 | 8/12 |
| wheel | 3/12 | 5/12 | 10/12 |

## Timed WebSockets

Medians of four pairs on disjoint logical CPUs with normal JIT tiering. The sample protocol handles 4,096 connections. Each trial verifies every active connection and four expirations. Latency starts at encoding in this saturation test. Allocation is process-wide and includes measurement and connection expiry. No scheduled p99 or per-request allocation claim follows from it.

| Index | Gate | k/s | Server µs | User µs | Client µs | Reply p99 µs | End RSS MiB | Alloc B | Gen 0 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| heap | stock | 276.72 | 5.33 | 0.879 | 6.61 | 289.0 | 46.89 | 19864 | 0.0 |
| heap | explicit | 275.41 | 5.16 | 0.856 | 6.80 | 272.5 | 46.82 | 19864 | 0.0 |
| wheel | stock | 293.68 | 4.74 | 0.701 | 6.17 | 271.5 | 46.72 | 19800 | 0.0 |
| wheel | explicit | 271.58 | 5.47 | 0.750 | 6.61 | 281.0 | 46.86 | 19800 | 0.0 |

## Paired comparisons

Each column counts trials in which the explicit lock had a better reading than the object monitor in the same round. Equal values count for neither.

| Index | Higher rate | Lower server CPU | Lower user CPU | Lower p99 |
|---|---:|---:|---:|---:|
| heap | 2/4 | 3/4 | 2/4 | 4/4 |
| wheel | 2/4 | 0/4 | 2/4 | 1/4 |

## Native AOT idle memory

Separate matched servers with four workers and five-minute deadlines. The table shows medians over four fresh processes at 4,096 verified sessions. [Builds](memory/manifest.txt) · [Page counts](memory/resident.csv)

| Gate | Executable bytes | RSS MiB | PSS MiB | Private MiB | Under 7 MiB RSS |
|---|---:|---:|---:|---:|---:|
| stock | 2218520 | 4.719 | 3.891 | 3.809 | 4/4 |
| explicit | 2218520 | 4.707 | 3.879 | 3.797 | 4/4 |
