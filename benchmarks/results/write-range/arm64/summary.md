# Borrowing an array range

Medians of ten paired trials in nanoseconds per write. Both paths use the same executable for each compilation mode. The first path alternates each trial. Each trial performs 32 warm-up passes and 1,024 measured passes across 4,096 slots on one logical CPU. JIT tiering is off.

Each submission validates a range, queues it, reads the first and last bytes of the pending span and marks it fully sent. Every measured loop must allocate zero managed bytes and match the expected checksum. There is no socket I/O here.

| Mode | Bytes | Memory slice ns | Array range ns | Median paired saving ns | Faster pairs |
|---|---:|---:|---:|---:|---:|
| JIT | 18 | 19.69 | 8.13 | 11.55 | 10/10 |
| JIT | 1136 | 19.57 | 8.17 | 11.38 | 10/10 |
| Native AOT | 18 | 14.23 | 6.57 | 7.42 | 10/10 |
| Native AOT | 1136 | 13.32 | 6.67 | 6.67 | 10/10 |
