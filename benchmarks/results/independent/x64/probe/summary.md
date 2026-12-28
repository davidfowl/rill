# Injected reply delay on four shared CPUs

Revision `e68a6abbe2cad847faea2d3257b95a4eda26f381`. Each row summarizes three separate processes. All 4,092 live sessions progressed and four expired per trial.
Rate counts verified updates by the four-second cutoff. Latency starts at the intended arrival and includes the drain.
The p99 range covers all three runs. Other measurements are medians. The last column counts trials meeting all three WebSocket rate, CPU and p99 thresholds.

Delay rows hold every 2,048th measured reply for at least 2 ms. All holds were released.

Full waits for 16 FIFO positions. FIFO and ready wait for eight in send or epoll order. Ready-all also finishes the returned epoll batch.
Thresholds are over 300K verified/s, under 4.5 µs server CPU per update and under 500 µs scheduled p99 in the same trial.

| Server | Offer/s | Condition | Client | Verified K/s | Server µs | Client µs | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 150000 | base | full | 149.989 | 6.92 | 9.05 | 192 | 424 | 386–10519 | 0.75 | 0 |
| Rill | 150000 | base | fifo | 149.989 | 7.28 | 9.78 | 1933 | 2459 | 381–9944 | 3.56 | 0 |
| Rill | 150000 | base | ready | 149.990 | 7.58 | 9.92 | 106 | 401 | 367–509 | 0.70 | 0 |
| Rill | 150000 | base | ready-all | 149.989 | 7.30 | 9.30 | 3272 | 3596 | 466–7830 | 3.42 | 0 |
| Rill | 150000 | delay | full | 149.989 | 7.20 | 9.43 | 366 | 826 | 523–6969 | 1.83 | 0 |
| Rill | 150000 | delay | fifo | 149.988 | 7.43 | 9.96 | 352 | 1530 | 445–2571 | 2.15 | 0 |
| Rill | 150000 | delay | ready | 149.990 | 7.82 | 10.28 | 2218 | 2630 | 1205–3709 | 2.74 | 0 |
| Rill | 150000 | delay | ready-all | 149.988 | 7.60 | 9.75 | 170 | 420 | 356–2880 | 0.59 | 0 |
| Rill | 315000 | base | full | 239.526 | 7.24 | 9.42 | 1267300 | 1267500 | 1079000–1363400 | 100.00 | 0 |
| Rill | 315000 | base | fifo | 236.115 | 7.36 | 9.51 | 1326900 | 1327100 | 1313300–1550700 | 100.00 | 0 |
| Rill | 315000 | base | ready | 226.700 | 7.74 | 9.86 | 1561000 | 1561300 | 1136500–1623100 | 100.00 | 0 |
| Rill | 315000 | base | ready-all | 224.187 | 7.73 | 9.84 | 1579200 | 1579400 | 1058300–1928300 | 100.00 | 0 |
| Rill | 315000 | delay | full | 222.055 | 7.36 | 9.46 | 1617500 | 1617700 | 1528700–1819800 | 100.00 | 0 |
| Rill | 315000 | delay | fifo | 219.951 | 7.37 | 9.68 | 1688900 | 1689100 | 1536900–1889500 | 100.00 | 0 |
| Rill | 315000 | delay | ready | 227.188 | 7.73 | 9.90 | 1563400 | 1563600 | 1563600–1619200 | 100.00 | 0 |
| Rill | 315000 | delay | ready-all | 218.210 | 7.84 | 10.05 | 1658300 | 1658500 | 1541100–1790600 | 100.00 | 0 |

Kernel CPU is process CPU less user time. Busy is the busiest sender thread as a fraction of elapsed time.
RSS is the active server after the drain. Progress compares the least and most updated live sessions.
The miss columns split all arrivals by whether their deadline had already elapsed at dispatch.

| Server | Offer/s | Condition | Client | Server kernel µs | Busy % | Extra CPU µs | RSS MiB | Progress | Late at send % | Late after send % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 150000 | base | full | 6.28 | 33.9 | 0.00 | 6.21 | 0.973 | 0.35 | 0.40 |
| Rill | 150000 | base | fifo | 6.75 | 36.8 | 0.00 | 6.21 | 0.960 | 2.23 | 0.45 |
| Rill | 150000 | base | ready | 6.98 | 37.6 | 0.00 | 6.16 | 0.973 | 0.12 | 0.43 |
| Rill | 150000 | base | ready-all | 6.70 | 35.8 | 0.00 | 6.20 | 0.973 | 2.93 | 0.49 |
| Rill | 150000 | delay | full | 6.52 | 35.4 | 0.00 | 6.61 | 0.973 | 0.69 | 0.88 |
| Rill | 150000 | delay | fifo | 6.83 | 37.9 | 0.00 | 6.57 | 0.980 | 0.78 | 1.27 |
| Rill | 150000 | delay | ready | 7.05 | 38.6 | 0.00 | 6.61 | 0.980 | 1.94 | 0.81 |
| Rill | 150000 | delay | ready-all | 6.98 | 37.1 | 0.00 | 6.59 | 0.973 | 0.20 | 0.40 |
| Rill | 315000 | base | full | 6.69 | 56.0 | 0.00 | 6.23 | 0.968 | 99.99 | 0.01 |
| Rill | 315000 | base | fifo | 6.79 | 56.3 | 0.00 | 6.19 | 0.977 | 99.99 | 0.01 |
| Rill | 315000 | base | ready | 7.19 | 55.7 | 0.00 | 6.19 | 0.974 | 99.99 | 0.01 |
| Rill | 315000 | base | ready-all | 7.14 | 55.9 | 0.00 | 6.08 | 0.955 | 99.99 | 0.01 |
| Rill | 315000 | delay | full | 6.78 | 53.5 | 0.00 | 6.63 | 0.981 | 99.99 | 0.01 |
| Rill | 315000 | delay | fifo | 6.72 | 53.7 | 0.00 | 6.64 | 0.981 | 99.99 | 0.01 |
| Rill | 315000 | delay | ready | 7.13 | 56.0 | 0.00 | 6.61 | 0.974 | 99.99 | 0.01 |
| Rill | 315000 | delay | ready-all | 7.15 | 56.0 | 0.00 | 6.68 | 0.971 | 99.99 | 0.01 |

## Misses outside the delayed replies

Subtract the known holds from the delayed trial. Exclude the same ordinals from its control, where their individual lateness is unknown.
Each interval bounds the difference in misses on the remaining updates in one round. Positive values mean more misses with holds.
These are counting bounds. They include run-to-run variation and give no statistical confidence level.

| Offer/s | Client | Holds per run | Other updates | Unmarked late with holds (median) | Difference 1 | Difference 2 | Difference 3 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 150000 | full | 292 | 599708 | 10678 | [14653, 14945] | [-26791, -26499] | [2636, 2928] |
| 150000 | fifo | 292 | 599708 | 12582 | [-16586, -16294] | [-16035, -15743] | [18984, 19276] |
| 150000 | ready | 292 | 599708 | 16171 | [10973, 11265] | [12464, 12756] | [11965, 12257] |
| 150000 | ready-all | 292 | 599708 | 3252 | [-19333, -19041] | [-23409, -23117] | [10667, 10959] |
| 315000 | full | 615 | 1259385 | 1259385 | [0, 16] | 0 | 0 |
| 315000 | fifo | 615 | 1259385 | 1259385 | [0, 16] | -16 | 0 |
| 315000 | ready | 615 | 1259385 | 1259385 | [0, 16] | 0 | [0, 16] |
| 315000 | ready-all | 615 | 1259385 | 1259385 | -48 | [0, 15] | [0, 16] |
