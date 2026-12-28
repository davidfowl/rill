# Linux epoll wait in Native AOT

Six process pairs with alternating order on one pinned CPU. Each process reports nine timed blocks for each cell. The table uses the median block per process, then the median across processes. Every wait has a zero timeout and the same 64 registered TCP sockets. The readable sockets keep their byte pending.

| Capacity | Ready | Before ns/wait | After ns/wait | Change | Faster pairs |
|---:|---:|---:|---:|---:|---:|
| 8 | 0 | 306.8 | 305.5 | -0.4% | 5/6 |
| 8 | 1 | 494.6 | 493.6 | -0.2% | 4/6 |
| 8 | 8 | 1021.4 | 1018.0 | -0.3% | 6/6 |
| 64 | 0 | 323.2 | 305.1 | -5.6% | 6/6 |
| 64 | 1 | 511.8 | 493.5 | -3.6% | 6/6 |
| 64 | 8 | 1039.3 | 1018.4 | -2.0% | 6/6 |
| 64 | 64 | 5811.1 | 5797.9 | -0.2% | 5/6 |
| 128 | 0 | 341.1 | 305.6 | -10.4% | 6/6 |
| 128 | 1 | 529.6 | 493.5 | -6.8% | 6/6 |
| 128 | 8 | 1058.1 | 1020.4 | -3.6% | 5/6 |
| 128 | 64 | 5825.8 | 5790.2 | -0.6% | 6/6 |
