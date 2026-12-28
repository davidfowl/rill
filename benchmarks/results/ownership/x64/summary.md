# Who sends an update to each worker?

Each of four CPUs hosts one pinned sender and one pinned worker under Linux SCHED_BATCH. In paired order each sender talks to its local worker. In shuffled order it visits connections across the four workers. Both use 16 slots per sender, single refills and a fixed arrival schedule with a paced primer. Each cell is the median of three runs.

Verified rates count replies checked before four seconds. The latency clock starts when each arrival is due. CPU includes the drain. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in the same run.

| Offer k/s and order | Server | Verified k/s | Client µs | Server µs | User µs | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Worst run p99 µs | Min/max progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 300 paired | Rill | 235.417 | 9.65 | 7.42 | 0.63 | 1127900 | 321 | 1128200 | 1167100 | 99.7% | 0/3 |
| 300 paired | C++ epoll | 240.144 | 9.51 | 7.17 | 0.42 | 1029200 | 307 | 1029500 | 1179100 | 99.7% | 0/3 |
| 300 paired | Tokio | 232.912 | 9.50 | 7.60 | 1.08 | 1150400 | 310 | 1150600 | 1298000 | 99.7% | 0/3 |
| 300 shuffle | Rill | 228.358 | 9.69 | 7.52 | 0.65 | 1219000 | 448 | 1219200 | 1350900 | 99.7% | 0/3 |
| 300 shuffle | C++ epoll | 222.643 | 10.04 | 7.54 | 0.50 | 1331300 | 451 | 1331600 | 1361600 | 99.7% | 0/3 |
| 300 shuffle | Tokio | 219.964 | 9.82 | 7.99 | 1.21 | 1391300 | 481 | 1391500 | 1521900 | 99.7% | 0/3 |
| 315 paired | Rill | 238.372 | 9.47 | 7.22 | 0.63 | 1260600 | 296 | 1260800 | 1299500 | 99.7% | 0/3 |
| 315 paired | C++ epoll | 247.531 | 9.11 | 7.03 | 0.41 | 1085300 | 331 | 1085600 | 1224900 | 99.7% | 0/3 |
| 315 paired | Tokio | 231.492 | 9.56 | 7.63 | 1.10 | 1442300 | 308 | 1442500 | 1660000 | 99.7% | 0/3 |
| 315 shuffle | Rill | 230.600 | 9.63 | 7.52 | 0.67 | 1466300 | 447 | 1466500 | 1726700 | 99.7% | 0/3 |
| 315 shuffle | C++ epoll | 240.774 | 9.29 | 7.21 | 0.49 | 1228400 | 460 | 1228700 | 1348800 | 99.7% | 0/3 |
| 315 shuffle | Tokio | 226.936 | 9.55 | 7.88 | 1.14 | 1522600 | 452 | 1522800 | 1626200 | 99.7% | 0/3 |
| 360 paired | Rill | 238.169 | 9.41 | 7.15 | 0.63 | 1958000 | 316 | 1958300 | 2372300 | 99.7% | 0/3 |
| 360 paired | C++ epoll | 242.841 | 9.30 | 6.95 | 0.42 | 1893300 | 309 | 1893500 | 2416800 | 99.7% | 0/3 |
| 360 paired | Tokio | 226.511 | 9.72 | 7.74 | 1.08 | 2385100 | 316 | 2385400 | 2427000 | 99.7% | 0/3 |
| 360 shuffle | Rill | 244.058 | 8.97 | 7.22 | 0.60 | 1922800 | 432 | 1923200 | 2446300 | 99.7% | 0/3 |
| 360 shuffle | C++ epoll | 241.489 | 9.30 | 7.21 | 0.52 | 1973200 | 426 | 1973500 | 2494200 | 99.7% | 0/3 |
| 360 shuffle | Tokio | 212.803 | 9.26 | 7.95 | 1.20 | 2392900 | 487 | 2393100 | 2701700 | 99.7% | 0/3 |
