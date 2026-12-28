# Injected reply delay on four shared CPUs

Revision `e68a6abbe2cad847faea2d3257b95a4eda26f381`. Each row summarizes three separate processes. All 4,092 live sessions progressed and four expired per trial.
Rate counts verified updates by the four-second cutoff. Latency starts at the intended arrival and includes the drain.
The p99 range covers all three runs. Other measurements are medians. The last column counts trials meeting all three WebSocket rate, CPU and p99 thresholds.

Delay rows hold every 2,048th measured reply for at least 2 ms. All holds were released.

Full waits for 16 FIFO positions. FIFO and ready wait for eight in send or epoll order. Ready-all also finishes the returned epoll batch.
Thresholds are over 300K verified/s, under 4.5 µs server CPU per update and under 500 µs scheduled p99 in the same trial.

| Server | Offer/s | Condition | Client | Verified K/s | Server µs | Client µs | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 150000 | base | full | 149.989 | 6.43 | 9.29 | 185 | 406 | 397–428 | 0.58 | 0 |
| Rill | 150000 | base | fifo | 149.988 | 7.78 | 11.27 | 131 | 407 | 404–661 | 0.67 | 0 |
| Rill | 150000 | base | ready | 149.988 | 7.95 | 11.85 | 129 | 416 | 405–522 | 0.62 | 0 |
| Rill | 150000 | base | ready-all | 149.988 | 6.57 | 10.62 | 203 | 441 | 428–620 | 0.70 | 0 |
| Rill | 150000 | delay | full | 149.989 | 6.52 | 10.74 | 222 | 575 | 529–911 | 1.19 | 0 |
| Rill | 150000 | delay | fifo | 149.989 | 7.85 | 10.28 | 132 | 643 | 501–649 | 1.22 | 0 |
| Rill | 150000 | delay | ready | 149.988 | 8.07 | 12.25 | 150 | 515 | 421–630 | 1.07 | 0 |
| Rill | 150000 | delay | ready-all | 149.988 | 6.67 | 10.79 | 206 | 476 | 427–492 | 0.89 | 0 |
| Rill | 315000 | base | full | 252.961 | 6.31 | 9.30 | 937600 | 937700 | 680800–1057600 | 100.00 | 0 |
| Rill | 315000 | base | fifo | 243.548 | 6.30 | 10.04 | 1173600 | 1173800 | 1062900–1370400 | 100.00 | 0 |
| Rill | 315000 | base | ready | 236.468 | 6.51 | 10.29 | 1310900 | 1311200 | 798000–1350600 | 100.00 | 0 |
| Rill | 315000 | base | ready-all | 253.227 | 6.42 | 9.49 | 974300 | 974500 | 819000–1220100 | 100.00 | 0 |
| Rill | 315000 | delay | full | 236.001 | 6.34 | 9.56 | 1322800 | 1323000 | 1041300–1447800 | 100.00 | 0 |
| Rill | 315000 | delay | fifo | 225.859 | 6.39 | 10.35 | 1575500 | 1575700 | 1009800–1580700 | 100.00 | 0 |
| Rill | 315000 | delay | ready | 257.342 | 6.58 | 8.93 | 900300 | 900500 | 890800–1379000 | 100.00 | 0 |
| Rill | 315000 | delay | ready-all | 260.185 | 6.40 | 8.81 | 835800 | 836000 | 805700–1193300 | 100.00 | 0 |

Kernel CPU is process CPU less user time. Busy is the busiest sender thread as a fraction of elapsed time.
RSS is the active server after the drain. Progress compares the least and most updated live sessions.
The miss columns split all arrivals by whether their deadline had already elapsed at dispatch.

| Server | Offer/s | Condition | Client | Server kernel µs | Busy % | Extra CPU µs | RSS MiB | Progress | Late at send % | Late after send % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 150000 | base | full | 5.58 | 34.8 | 0.00 | 5.68 | 0.973 | 0.21 | 0.37 |
| Rill | 150000 | base | fifo | 6.77 | 42.4 | 0.00 | 5.69 | 0.980 | 0.28 | 0.38 |
| Rill | 150000 | base | ready | 6.90 | 44.8 | 0.00 | 5.68 | 0.973 | 0.10 | 0.49 |
| Rill | 150000 | base | ready-all | 5.73 | 39.9 | 0.00 | 5.68 | 0.980 | 0.14 | 0.50 |
| Rill | 150000 | delay | full | 5.68 | 40.8 | 0.00 | 6.09 | 0.980 | 0.31 | 0.89 |
| Rill | 150000 | delay | fifo | 6.83 | 38.5 | 0.00 | 6.09 | 0.966 | 0.09 | 1.09 |
| Rill | 150000 | delay | ready | 7.13 | 45.8 | 0.00 | 6.09 | 0.973 | 0.22 | 0.85 |
| Rill | 150000 | delay | ready-all | 5.82 | 40.3 | 0.00 | 6.09 | 0.973 | 0.29 | 0.40 |
| Rill | 315000 | base | full | 5.52 | 59.6 | 0.00 | 5.69 | 0.959 | 99.99 | 0.00 |
| Rill | 315000 | base | fifo | 5.58 | 61.2 | 0.00 | 5.69 | 0.952 | 99.99 | 0.01 |
| Rill | 315000 | base | ready | 5.70 | 60.9 | 0.00 | 5.69 | 0.978 | 100.00 | 0.00 |
| Rill | 315000 | base | ready-all | 5.69 | 60.1 | 0.00 | 5.69 | 0.971 | 99.99 | 0.00 |
| Rill | 315000 | delay | full | 5.59 | 56.6 | 0.00 | 6.14 | 0.990 | 99.99 | 0.00 |
| Rill | 315000 | delay | fifo | 5.57 | 58.4 | 0.00 | 6.13 | 0.981 | 99.99 | 0.00 |
| Rill | 315000 | delay | ready | 5.80 | 57.7 | 0.00 | 6.14 | 0.965 | 99.99 | 0.00 |
| Rill | 315000 | delay | ready-all | 5.66 | 57.5 | 0.00 | 6.14 | 0.974 | 100.00 | 0.00 |

## Misses outside the delayed replies

Subtract the known holds from the delayed trial. Exclude the same ordinals from its control, where their individual lateness is unknown.
Each interval bounds the difference in misses on the remaining updates in one round. Positive values mean more misses with holds.
These are counting bounds. They include run-to-run variation and give no statistical confidence level.

| Offer/s | Client | Holds per run | Other updates | Unmarked late with holds (median) | Difference 1 | Difference 2 | Difference 3 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 150000 | full | 292 | 599708 | 6863 | [5494, 5786] | [5824, 6116] | [2890, 3182] |
| 150000 | fifo | 292 | 599708 | 7025 | [1729, 2021] | [-1281, -989] | [4003, 4295] |
| 150000 | ready | 292 | 599708 | 6129 | [-24, 268] | [4398, 4690] | [-1059, -767] |
| 150000 | ready-all | 292 | 599708 | 5033 | [-5167, -4875] | [2332, 2624] | [846, 1138] |
| 315000 | full | 615 | 1259385 | 1259353 | [-32, 0] | [0, 16] | [-32, -11] |
| 315000 | fifo | 615 | 1259385 | 1259369 | [-24, 0] | [-8, 32] | [-16, 0] |
| 315000 | ready | 615 | 1259385 | 1259369 | [-16, -7] | [-16, 0] | [-16, -3] |
| 315000 | ready-all | 615 | 1259385 | 1259359 | [-16, 29] | [-32, -9] | [-26, -8] |
