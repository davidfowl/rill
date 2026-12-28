# Linux epoll wait in Native AOT

Six process pairs with alternating order on one pinned CPU. Each process reports nine timed blocks for each cell. The table uses the median block per process, then the median across processes. Every wait has a zero timeout and the same 64 registered TCP sockets. The readable sockets keep their byte pending.

| Capacity | Ready | Before ns/wait | After ns/wait | Change | Faster pairs |
|---:|---:|---:|---:|---:|---:|
| 8 | 0 | 91.9 | 94.3 | 2.6% | 3/6 |
| 8 | 1 | 175.5 | 163.8 | -6.7% | 4/6 |
| 8 | 8 | 559.0 | 556.8 | -0.4% | 3/6 |
| 64 | 0 | 101.2 | 93.5 | -7.6% | 4/6 |
| 64 | 1 | 163.0 | 180.4 | 10.6% | 1/6 |
| 64 | 8 | 554.8 | 565.8 | 2.0% | 3/6 |
| 64 | 64 | 4782.4 | 4665.9 | -2.4% | 4/6 |
| 128 | 0 | 93.8 | 92.5 | -1.4% | 3/6 |
| 128 | 1 | 170.0 | 178.3 | 4.9% | 1/6 |
| 128 | 8 | 559.1 | 527.8 | -5.6% | 3/6 |
| 128 | 64 | 4439.0 | 4524.3 | 1.9% | 2/6 |
