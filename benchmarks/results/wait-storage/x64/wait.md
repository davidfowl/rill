# Linux epoll wait in Native AOT

Six process pairs with alternating order on one pinned CPU. Each process reports nine timed blocks for each cell. The table uses the median block per process, then the median across processes. Every wait has a zero timeout and the same 64 registered TCP sockets. The readable sockets keep their byte pending.

| Capacity | Ready | Before ns/wait | After ns/wait | Change | Faster pairs |
|---:|---:|---:|---:|---:|---:|
| 8 | 0 | 305.4 | 303.2 | -0.7% | 5/6 |
| 8 | 1 | 493.1 | 491.5 | -0.3% | 5/6 |
| 8 | 8 | 1018.2 | 1017.9 | -0.0% | 3/6 |
| 64 | 0 | 303.4 | 302.8 | -0.2% | 4/6 |
| 64 | 1 | 492.8 | 491.8 | -0.2% | 4/6 |
| 64 | 8 | 1018.7 | 1018.1 | -0.1% | 4/6 |
| 64 | 64 | 5758.5 | 5757.6 | -0.0% | 4/6 |
| 128 | 0 | 303.7 | 303.5 | -0.1% | 4/6 |
| 128 | 1 | 492.3 | 491.7 | -0.1% | 5/6 |
| 128 | 8 | 1020.4 | 1018.6 | -0.2% | 5/6 |
| 128 | 64 | 5762.9 | 5755.5 | -0.1% | 5/6 |
