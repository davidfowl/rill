# Who sends an update to each worker?

Each of four CPUs hosts one pinned sender and one pinned worker under Linux SCHED_BATCH. In paired order each sender talks to its local worker. In shuffled order it visits connections across the four workers. Both use 16 slots per sender, single refills and a fixed arrival schedule with a paced primer. Each cell is the median of three runs.

Verified rates count replies checked before four seconds. The latency clock starts when each arrival is due. CPU includes the drain. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in the same run.

| Offer k/s and order | Server | Verified k/s | Client µs | Server µs | User µs | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Worst run p99 µs | Min/max progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 300 paired | Rill | 299.984 | 9.58 | 3.73 | 0.60 | 13365 | 335 | 13579 | 17590 | 99.7% | 0/3 |
| 300 paired | C++ epoll | 299.959 | 9.79 | 3.52 | 0.36 | 9881 | 379 | 10093 | 27939 | 99.7% | 0/3 |
| 300 paired | Tokio | 299.982 | 9.33 | 3.98 | 0.94 | 10197 | 360 | 10410 | 49571 | 99.7% | 0/3 |
| 300 shuffle | Rill | 290.659 | 7.51 | 5.15 | 0.63 | 286500 | 597 | 286700 | 429200 | 99.7% | 0/3 |
| 300 shuffle | C++ epoll | 299.066 | 7.77 | 4.30 | 0.51 | 58251 | 499 | 58464 | 267400 | 99.7% | 0/3 |
| 300 shuffle | Tokio | 299.248 | 7.03 | 5.10 | 1.27 | 150000 | 533 | 150200 | 215300 | 99.7% | 0/3 |
| 315 paired | Rill | 314.981 | 8.98 | 3.67 | 0.60 | 26141 | 331 | 26344 | 30763 | 99.7% | 0/3 |
| 315 paired | C++ epoll | 314.986 | 9.14 | 3.47 | 0.37 | 32557 | 354 | 32760 | 162400 | 99.7% | 0/3 |
| 315 paired | Tokio | 314.984 | 8.38 | 4.29 | 0.95 | 15522 | 332 | 15725 | 37932 | 99.7% | 0/3 |
| 315 shuffle | Rill | 297.338 | 7.30 | 5.00 | 0.71 | 326500 | 588 | 326700 | 691300 | 99.7% | 0/3 |
| 315 shuffle | C++ epoll | 297.442 | 7.02 | 4.79 | 0.42 | 566600 | 557 | 566800 | 591000 | 99.7% | 0/3 |
| 315 shuffle | Tokio | 312.532 | 6.91 | 4.86 | 1.13 | 201400 | 568 | 201600 | 776600 | 99.7% | 0/3 |
| 360 paired | Rill | 359.842 | 7.33 | 3.53 | 0.61 | 28380 | 309 | 28558 | 65750 | 99.7% | 0/3 |
| 360 paired | C++ epoll | 359.983 | 7.66 | 3.42 | 0.40 | 19003 | 293 | 19180 | 21563 | 99.7% | 0/3 |
| 360 paired | Tokio | 359.755 | 7.09 | 4.02 | 1.01 | 19715 | 324 | 19891 | 120300 | 99.7% | 0/3 |
| 360 shuffle | Rill | 323.680 | 6.63 | 4.87 | 0.63 | 808800 | 546 | 808900 | 815000 | 99.7% | 0/3 |
| 360 shuffle | C++ epoll | 320.527 | 6.62 | 4.56 | 0.51 | 729700 | 552 | 729900 | 1014900 | 99.7% | 0/3 |
| 360 shuffle | Tokio | 314.896 | 6.51 | 5.26 | 1.19 | 679300 | 569 | 679500 | 846800 | 99.7% | 0/3 |
