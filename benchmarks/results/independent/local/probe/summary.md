# Injected reply delay on four shared CPUs

Revision `e68a6abbe2cad847faea2d3257b95a4eda26f381`. Each row summarizes three separate processes. All 4,092 live sessions progressed and four expired per trial.
Rate counts verified updates by the four-second cutoff. Latency starts at the intended arrival and includes the drain.
The p99 range covers all three runs. Other measurements are medians. The last column counts trials meeting all three WebSocket rate, CPU and p99 thresholds.

Delay rows hold every 2,048th measured reply for at least 2 ms. All holds were released.

Full waits for 16 FIFO positions. FIFO and ready wait for eight in send or epoll order. Ready-all also finishes the returned epoll batch.
Thresholds are over 300K verified/s, under 4.5 µs server CPU per update and under 500 µs scheduled p99 in the same trial.

| Server | Offer/s | Condition | Client | Verified K/s | Server µs | Client µs | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 150000 | base | full | 149.993 | 3.58 | 6.43 | 305 | 547 | 454–1488 | 1.21 | 0 |
| Rill | 150000 | base | fifo | 149.992 | 4.22 | 8.09 | 124 | 432 | 423–638 | 0.68 | 0 |
| Rill | 150000 | base | ready | 149.991 | 4.25 | 8.21 | 141 | 455 | 419–471 | 0.74 | 0 |
| Rill | 150000 | base | ready-all | 149.991 | 3.85 | 6.87 | 409 | 698 | 578–1218 | 1.51 | 0 |
| Rill | 150000 | delay | full | 149.992 | 3.95 | 6.97 | 339 | 1152 | 813–1493 | 2.01 | 0 |
| Rill | 150000 | delay | fifo | 149.987 | 4.35 | 8.13 | 140 | 564 | 546–1399 | 1.14 | 0 |
| Rill | 150000 | delay | ready | 149.993 | 4.33 | 8.10 | 116 | 415 | 413–431 | 0.55 | 0 |
| Rill | 150000 | delay | ready-all | 149.989 | 4.40 | 7.59 | 430 | 783 | 747–1828 | 2.57 | 0 |
| Rill | 315000 | base | full | 314.984 | 3.87 | 6.41 | 1582 | 1724 | 760–2479 | 3.27 | 0 |
| Rill | 315000 | base | fifo | 314.988 | 4.56 | 6.69 | 7553 | 7769 | 1399–8892 | 4.33 | 0 |
| Rill | 315000 | base | ready | 314.984 | 4.75 | 7.02 | 2514 | 2724 | 1284–17092 | 6.85 | 0 |
| Rill | 315000 | base | ready-all | 314.987 | 3.96 | 6.43 | 709 | 878 | 804–899 | 2.05 | 0 |
| Rill | 315000 | delay | full | 314.983 | 3.90 | 6.02 | 1149 | 1751 | 1513–8614 | 5.01 | 0 |
| Rill | 315000 | delay | fifo | 314.983 | 4.38 | 6.51 | 15521 | 15662 | 2248–20456 | 15.18 | 0 |
| Rill | 315000 | delay | ready | 314.984 | 4.81 | 6.81 | 3967 | 4209 | 3715–32543 | 7.26 | 0 |
| Rill | 315000 | delay | ready-all | 314.986 | 4.06 | 6.36 | 774 | 997 | 496–1946 | 1.97 | 1 |

Kernel CPU is process CPU less user time. Busy is the busiest sender thread as a fraction of elapsed time.
RSS is the active server after the drain. Progress compares the least and most updated live sessions.
The miss columns split all arrivals by whether their deadline had already elapsed at dispatch.

| Server | Offer/s | Condition | Client | Server kernel µs | Busy % | Extra CPU µs | RSS MiB | Progress | Late at send % | Late after send % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 150000 | base | full | 2.83 | 24.6 | 0.00 | 4.78 | 0.980 | 0.55 | 0.66 |
| Rill | 150000 | base | fifo | 3.48 | 30.4 | 0.00 | 4.78 | 0.980 | 0.23 | 0.45 |
| Rill | 150000 | base | ready | 3.53 | 31.2 | 0.00 | 4.78 | 0.980 | 0.19 | 0.55 |
| Rill | 150000 | base | ready-all | 3.15 | 25.6 | 0.00 | 4.78 | 0.966 | 0.88 | 0.86 |
| Rill | 150000 | delay | full | 3.15 | 26.3 | 0.00 | 5.17 | 0.973 | 0.60 | 1.41 |
| Rill | 150000 | delay | fifo | 3.65 | 30.7 | 0.00 | 5.19 | 0.966 | 0.12 | 1.03 |
| Rill | 150000 | delay | ready | 3.47 | 30.6 | 0.00 | 5.19 | 0.973 | 0.10 | 0.44 |
| Rill | 150000 | delay | ready-all | 3.58 | 28.6 | 0.00 | 5.19 | 0.960 | 0.90 | 1.95 |
| Rill | 315000 | base | full | 3.18 | 50.5 | 0.00 | 4.78 | 0.955 | 2.94 | 0.51 |
| Rill | 315000 | base | fifo | 3.74 | 53.4 | 0.00 | 4.78 | 0.935 | 3.48 | 0.85 |
| Rill | 315000 | base | ready | 4.02 | 55.2 | 0.00 | 4.78 | 0.943 | 5.45 | 0.88 |
| Rill | 315000 | base | ready-all | 3.37 | 50.7 | 0.00 | 4.78 | 0.952 | 1.55 | 0.50 |
| Rill | 315000 | delay | full | 3.25 | 47.5 | 0.00 | 5.22 | 0.958 | 3.62 | 1.39 |
| Rill | 315000 | delay | fifo | 3.66 | 51.3 | 0.00 | 5.23 | 0.968 | 13.48 | 1.86 |
| Rill | 315000 | delay | ready | 4.02 | 53.7 | 0.00 | 5.23 | 0.923 | 6.13 | 1.13 |
| Rill | 315000 | delay | ready-all | 3.40 | 50.9 | 0.00 | 5.23 | 0.946 | 1.48 | 0.48 |

## Misses outside the delayed replies

Subtract the known holds from the delayed trial. Exclude the same ordinals from its control, where their individual lateness is unknown.
Each interval bounds the difference in misses on the remaining updates in one round. Positive values mean more misses with holds.
These are counting bounds. They include run-to-run variation and give no statistical confidence level.

| Offer/s | Client | Holds per run | Other updates | Unmarked late with holds (median) | Difference 1 | Difference 2 | Difference 3 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 150000 | full | 292 | 599708 | 11785 | [-8529, -8237] | [12404, 12696] | [7090, 7382] |
| 150000 | fifo | 292 | 599708 | 6568 | [2494, 2786] | [3340, 3632] | [-895, -603] |
| 150000 | ready | 292 | 599708 | 3000 | [-866, -574] | [-2202, -1910] | [-367, -75] |
| 150000 | ready-all | 292 | 599708 | 15108 | [-3367, -3075] | [10965, 11257] | [6356, 6648] |
| 315000 | full | 615 | 1259385 | 62566 | [18352, 18967] | [120065, 120680] | [21409, 22024] |
| 315000 | fifo | 615 | 1259385 | 190618 | [166136, 166751] | [276245, 276860] | [23544, 24159] |
| 315000 | ready | 615 | 1259385 | 90888 | [-833, -218] | [43062, 43677] | [-50151, -49536] |
| 315000 | ready-all | 615 | 1259385 | 24149 | [12912, 13527] | [-13970, -13355] | [1698, 2313] |
