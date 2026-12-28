# Linux epoll wait in the .NET 11 JIT with tiering disabled

Six process pairs with alternating order on one pinned CPU. Each process reports nine timed blocks for each cell. The table uses the median block per process, then the median across processes. Every wait has a zero timeout and the same 64 registered TCP sockets. The readable sockets keep their byte pending.

| Capacity | Ready | Before ns/wait | After ns/wait | Change | Faster pairs |
|---:|---:|---:|---:|---:|---:|
| 8 | 0 | 88.6 | 91.4 | 3.1% | 3/6 |
| 8 | 1 | 159.4 | 149.9 | -6.0% | 5/6 |
| 8 | 8 | 561.1 | 506.9 | -9.7% | 6/6 |
| 64 | 0 | 98.6 | 86.6 | -12.2% | 5/6 |
| 64 | 1 | 164.3 | 152.9 | -6.9% | 4/6 |
| 64 | 8 | 553.2 | 526.9 | -4.8% | 5/6 |
| 64 | 64 | 4253.7 | 4320.7 | 1.6% | 2/6 |
| 128 | 0 | 92.3 | 86.1 | -6.6% | 4/6 |
| 128 | 1 | 157.0 | 147.0 | -6.4% | 5/6 |
| 128 | 8 | 542.1 | 525.5 | -3.1% | 4/6 |
| 128 | 64 | 4092.4 | 4221.0 | 3.1% | 3/6 |
