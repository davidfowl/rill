# Who sends an update to each worker?

Each of four CPUs hosts one pinned sender and one pinned worker under Linux SCHED_BATCH. In paired order each sender talks to its local worker. In shuffled order it visits connections across the four workers. Both use 16 slots per sender, single refills and a fixed arrival schedule with a paced primer. Each cell is the median of three runs.

Verified rates count replies checked before four seconds. The latency clock starts when each arrival is due. CPU includes the drain. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in the same run.

| Offer k/s and order | Server | Verified k/s | Client µs | Server µs | User µs | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Worst run p99 µs | Min/max progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 300 paired | Rill | 261.214 | 9.45 | 5.79 | 0.68 | 606500 | 276 | 606700 | 614200 | 99.7% | 0/3 |
| 300 paired | C++ epoll | 269.134 | 9.24 | 5.53 | 0.34 | 462200 | 271 | 462500 | 624500 | 99.7% | 0/3 |
| 300 paired | Tokio | 253.606 | 9.55 | 6.08 | 1.05 | 748400 | 282 | 748700 | 772600 | 99.7% | 0/3 |
| 300 shuffle | Rill | 233.571 | 10.19 | 6.82 | 0.68 | 1180700 | 399 | 1181000 | 1286100 | 99.7% | 0/3 |
| 300 shuffle | C++ epoll | 235.917 | 10.23 | 6.58 | 0.39 | 1108600 | 382 | 1109000 | 1247400 | 99.7% | 0/3 |
| 300 shuffle | Tokio | 226.276 | 10.29 | 7.22 | 1.04 | 1322900 | 408 | 1323200 | 1368400 | 99.7% | 0/3 |
| 315 paired | Rill | 266.701 | 9.23 | 5.71 | 0.71 | 749300 | 270 | 749500 | 855600 | 99.7% | 0/3 |
| 315 paired | C++ epoll | 274.582 | 9.06 | 5.45 | 0.33 | 598000 | 281 | 598200 | 697000 | 99.7% | 0/3 |
| 315 paired | Tokio | 258.954 | 9.40 | 5.98 | 0.98 | 867200 | 288 | 867400 | 1046500 | 99.7% | 0/3 |
| 315 shuffle | Rill | 226.673 | 10.40 | 7.03 | 0.75 | 1587600 | 413 | 1587900 | 1732000 | 99.7% | 0/3 |
| 315 shuffle | C++ epoll | 231.013 | 10.31 | 6.64 | 0.40 | 1433300 | 394 | 1433700 | 1508400 | 99.7% | 0/3 |
| 315 shuffle | Tokio | 220.423 | 10.50 | 7.32 | 1.07 | 1707100 | 420 | 1707400 | 1751000 | 99.7% | 0/3 |
| 360 paired | Rill | 266.476 | 9.26 | 5.70 | 0.65 | 1403700 | 275 | 1403900 | 1509800 | 99.7% | 0/3 |
| 360 paired | C++ epoll | 263.693 | 9.44 | 5.62 | 0.34 | 1459900 | 273 | 1460100 | 1476700 | 99.7% | 0/3 |
| 360 paired | Tokio | 256.438 | 9.58 | 6.08 | 1.09 | 1639400 | 282 | 1639600 | 1670100 | 99.7% | 0/3 |
| 360 shuffle | Rill | 228.679 | 10.38 | 6.90 | 0.68 | 2285800 | 398 | 2286100 | 2297800 | 99.7% | 0/3 |
| 360 shuffle | C++ epoll | 234.396 | 10.21 | 6.60 | 0.39 | 2138400 | 385 | 2138600 | 2155000 | 99.7% | 0/3 |
| 360 shuffle | Tokio | 223.380 | 10.44 | 7.28 | 1.10 | 2426000 | 411 | 2426200 | 2547900 | 99.7% | 0/3 |
