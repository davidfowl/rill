# Windows I/O measurements

Each runner compares both server modes in fresh .NET 11 processes with Server GC. Order 01 starts with a 64-byte receive and 10 starts with a zero-byte notification. The echo test changes the client transport only. These are diagnostic measurements.

| Order | IOCP read | Idle RSS MiB | Managed heap KiB | Process threads | Rill threads | Server CPU µs/update | Worker CPU µs/update |
|---|---:|---:|---:|---:|---:|---:|---:|
| 01 | 64 B | 40.99 | 1529.43 | 15 | 3 | 7.87 | 7.75 |
| 01 | 0 B | 39.40 | 1272.30 | 15 | 3 | 10.13 | 10.13 |
| 10 | 0 B | 40.21 | 1272.30 | 15 | 3 | 7.51 | 7.51 |
| 10 | 64 B | 40.86 | 1528.30 | 15 | 3 | 8.46 | 8.34 |

Each memory probe collects before the idle snapshot at 4,096 WebSockets. CPU covers 131,072 subsequent updates with no forced collections. The three separate workload runs below use 24 Redis clients, eight HTTP clients and 128 active WebSockets among 1,024 connected. WebSocket p99 starts at the scheduled tick. Allocation includes sampling.

| Order | IOCP read | Work | Ops/s | Payload Gbit/s | p99 µs | CPU µs/op | Process B/op | Gen 0 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 01 | 64 B | redis | 1034706 | 0.53 | 578 | 1.65 | 0.00158 | 0 |
| 01 | 64 B | http | 10146 | 85.11 | 1441 | 185.26 | 0.16159 | 0 |
| 01 | 64 B | ws | 2558 | 0.000327 | 21891 | 21.36 | 0.47969 | 0 |
| 01 | 0 B | redis | 1812256 | 0.93 | 356 | 0.95 | 0.00091 | 0 |
| 01 | 0 B | http | 10340 | 86.74 | 1245 | 181.28 | 0.15830 | 0 |
| 01 | 0 B | ws | 2552 | 0.000327 | 18461 | 45.78 | 0.47969 | 0 |
| 10 | 0 B | redis | 2044654 | 1.05 | 318 | 0.84 | 0.00080 | 0 |
| 10 | 0 B | http | 11468 | 96.20 | 1061 | 162.10 | 0.14298 | 0 |
| 10 | 0 B | ws | 2554 | 0.000327 | 17413 | 24.41 | 0.47500 | 0 |
| 10 | 64 B | redis | 1214163 | 0.62 | 504 | 1.40 | 0.00135 | 0 |
| 10 | 64 B | http | 11431 | 95.89 | 1126 | 165.77 | 0.14340 | 0 |
| 10 | 64 B | ws | 2559 | 0.000328 | 17057 | 32.04 | 0.47500 | 0 |

## Serial echo clients

Medians of four runs per client. One connection, 65,536 checked 64-byte round trips per run after 4,096 warm-up frames. Both clients await one IOCP packet per submission. The RIO client also dequeues its registered completion. CPU covers only the issuing thread.

| Runner | Client | Echoes/s | Client CPU µs/echo | p50 µs | p99 µs |
|---|---:|---:|---:|---:|---:|
| 01 | iocp | 54573 | 10.01 | 16 | 30.5 |
| 01 | rio | 58355 | 10.13 | 15 | 29.5 |
| 10 | iocp | 60540 | 8.70 | 15 | 28.5 |
| 10 | rio | 61696 | 8.58 | 14.5 | 29 |
