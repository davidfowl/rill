# WebSocket load generator runtime

Source `5f768eac2cda991c1b79e812c6ae97e402aa4390`. Four rounds per row. The Native AOT Rill server stays fixed. Tiering applies to the JIT client. Throughput counts checks by cutoff. Costs, pauses and scheduled p99 include the drain. JIT time includes background compilation and can overlap other work. Sender JIT counts only compilation on those threads.

Throughput, CPU per update and p99 are medians. All other columns sum four runs. Collections sums the three generation counter changes.

| Placement | Tiering | K/s | Client µs | Scheduled p99 µs | JIT methods | JIT ms | Sender methods | Sender JIT ms | Sender bytes | Collections | GC pause ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared | on | 314.960 | 6.55 | 11781 | 297 | 316.4304 | 6 | 0.7348 | 160 | 0 | 0.0000 |
| shared | off | 285.273 | 8.14 | 414350 | 11 | 12.4077 | 3 | 0.8032 | 160 | 0 | 0.0000 |
| split | on | 243.850 | 7.39 | 1145050 | 259 | 277.8199 | 0 | 0.0000 | 0 | 0 | 0.0000 |
| split | off | 232.680 | 8.30 | 1324900 | 9 | 5.9379 | 1 | 0.1539 | 32 | 0 | 0.0000 |
