# Linux epoll wait in Native AOT

Six process pairs with alternating order on one pinned CPU. Each process reports nine timed blocks for each cell. The table uses the median block per process, then the median across processes. Every wait has a zero timeout and the same 64 registered TCP sockets. The readable sockets keep their byte pending.

| Capacity | Ready | Before ns/wait | After ns/wait | Change | Faster pairs |
|---:|---:|---:|---:|---:|---:|
| 8 | 0 | 162.9 | 174.1 | 6.8% | 3/6 |
| 8 | 1 | 248.7 | 248.2 | -0.2% | 6/6 |
| 8 | 8 | 561.3 | 562.2 | 0.2% | 3/6 |
| 64 | 0 | 179.1 | 162.0 | -9.5% | 6/6 |
| 64 | 1 | 266.0 | 249.7 | -6.1% | 6/6 |
| 64 | 8 | 577.5 | 561.9 | -2.7% | 6/6 |
| 64 | 64 | 3353.8 | 3363.4 | 0.3% | 2/6 |
| 128 | 0 | 199.2 | 161.8 | -18.8% | 6/6 |
| 128 | 1 | 285.7 | 248.3 | -13.1% | 6/6 |
| 128 | 8 | 597.4 | 562.6 | -5.8% | 6/6 |
| 128 | 64 | 3371.0 | 3353.6 | -0.5% | 4/6 |
