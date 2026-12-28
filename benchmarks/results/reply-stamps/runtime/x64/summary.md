# WebSocket load generator runtime

Source `5f768eac2cda991c1b79e812c6ae97e402aa4390`. Four rounds per row. The Native AOT Rill server stays fixed. Tiering applies to the JIT client. Throughput counts checks by cutoff. Costs, pauses and scheduled p99 include the drain. JIT time includes background compilation and can overlap other work. Sender JIT counts only compilation on those threads.

Throughput, CPU per update and p99 are medians. All other columns sum four runs. Collections sums the three generation counter changes.

| Placement | Tiering | K/s | Client µs | Scheduled p99 µs | JIT methods | JIT ms | Sender methods | Sender JIT ms | Sender bytes | Collections | GC pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | on | 215.020 | 10.29 | 1821550 | 309 | 428.8422 | 8 | 0.9810 | 128 | 0 | 0.0000 |
| shared | off | 217.413 | 10.25 | 1763850 | 12 | 15.1392 | 4 | 1.1402 | 256 | 0 | 0.0000 |
| split | on | 194.845 | 10.05 | 2377200 | 283 | 263.2293 | 2 | 0.2346 | 32 | 0 | 0.0000 |
| split | off | 197.184 | 10.10 | 2416000 | 8 | 9.8511 | 0 | 0.0000 | 0 | 0 | 0.0000 |
