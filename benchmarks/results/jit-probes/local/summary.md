# .NET 11 JIT worker allocation checks

Each mode starts four fresh processes. Each runs HTTP, Redis and WebSocket in that order with eight active connections and Server GC. Timer reads the counter from a scheduled callback. Worker reads between turns. The digit gives the DOTNET_TieredCompilation setting.

Counts below are intervals with a nonzero reading on either worker. Each mode has 12 full intervals, 12 empty controls and 96 shorter intervals. The last column counts successful deliberate allocations on individual workers.

| Mode | Full | Empty | Short | Intervals with GC | Positive controls |
|---|---:|---:|---:|---:|---:|
| timer1 | 0 | 0 | 1 | 0 | 24/24 |
| worker1 | 0 | 0 | 0 | 0 | 24/24 |
| timer0 | 0 | 0 | 0 | 0 | 24/24 |
| worker0 | 0 | 0 | 0 | 0 | 24/24 |

## Nonzero intervals

| Run | Mode | Sample | Interval | Rounds | Worker 0 bytes | Worker 1 bytes |
|---:|---|---|---|---:|---:|---:|
| 1 | timer1 | ws | 1 | 1024 | 0 | 40 |
