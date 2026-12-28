# Linux epoll wait in Native AOT

Six process pairs with alternating order on one pinned CPU. Each process reports nine timed blocks for each cell. The table uses the median block per process, then the median across processes. Every wait has a zero timeout and the same 64 registered TCP sockets. The readable sockets keep their byte pending.

| Capacity | Ready | Before ns/wait | After ns/wait | Change | Faster pairs |
|---:|---:|---:|---:|---:|---:|
| 8 | 0 | 239.5 | 237.5 | -0.8% | 5/6 |
| 8 | 1 | 321.0 | 319.4 | -0.5% | 6/6 |
| 8 | 8 | 626.1 | 629.5 | 0.5% | 1/6 |
| 64 | 0 | 238.6 | 236.6 | -0.8% | 6/6 |
| 64 | 1 | 321.1 | 319.2 | -0.6% | 6/6 |
| 64 | 8 | 626.2 | 625.5 | -0.1% | 3/6 |
| 64 | 64 | 3502.8 | 3492.5 | -0.3% | 3/6 |
| 128 | 0 | 238.7 | 236.4 | -1.0% | 6/6 |
| 128 | 1 | 321.1 | 319.0 | -0.6% | 6/6 |
| 128 | 8 | 626.4 | 624.4 | -0.3% | 4/6 |
| 128 | 64 | 3504.5 | 3494.7 | -0.3% | 3/6 |
