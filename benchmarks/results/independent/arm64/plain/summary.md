# Client CPU reserve on four shared CPUs

Revision `e68a6abbe2cad847faea2d3257b95a4eda26f381`. Each row summarizes three separate processes. All 4,092 live sessions progressed and four expired per trial.
Rate counts verified updates by the four-second cutoff. Latency starts at the intended arrival and includes the drain.
The p99 range covers all three runs. Other measurements are medians. The last column counts trials meeting all three WebSocket rate, CPU and p99 thresholds.

Loaded rows add at least 1 µs of measured sender CPU per update. The same direct client drives all three servers.

Full waits for 16 FIFO positions. FIFO and ready wait for eight in send or epoll order. Ready-all also finishes the returned epoll batch.
Thresholds are over 300K verified/s, under 4.5 µs server CPU per update and under 500 µs scheduled p99 in the same trial.

| Server | Offer/s | Condition | Client | Verified K/s | Server µs | Client µs | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 315000 | base | full | 287.391 | 6.10 | 7.77 | 394100 | 394200 | 204100–502100 | 100.00 | 0 |
| Rill | 315000 | base | ready-all | 274.371 | 6.27 | 8.16 | 585600 | 585800 | 297600–586700 | 100.00 | 0 |
| Rill | 315000 | loaded | full | 263.394 | 6.17 | 8.90 | 771300 | 771500 | 738800–807300 | 100.00 | 0 |
| Rill | 315000 | loaded | ready-all | 257.010 | 6.27 | 9.23 | 899600 | 899700 | 877600–1298500 | 100.00 | 0 |
| Tokio | 315000 | base | full | 276.051 | 6.48 | 7.79 | 560000 | 560200 | 313500–928400 | 100.00 | 0 |
| Tokio | 315000 | base | ready-all | 273.725 | 6.60 | 7.96 | 602000 | 602200 | 360600–773100 | 100.00 | 0 |
| Tokio | 315000 | loaded | full | 261.944 | 6.36 | 8.83 | 801200 | 801400 | 613800–861000 | 100.00 | 0 |
| Tokio | 315000 | loaded | ready-all | 242.202 | 6.63 | 9.53 | 1143900 | 1144000 | 1057900–1315800 | 100.00 | 0 |
| C++ epoll | 315000 | base | full | 294.049 | 5.88 | 7.66 | 292300 | 292500 | 58370–682900 | 100.00 | 0 |
| C++ epoll | 315000 | base | ready-all | 284.884 | 5.96 | 7.96 | 404600 | 404800 | 156600–469000 | 100.00 | 0 |
| C++ epoll | 315000 | loaded | full | 270.400 | 5.89 | 8.80 | 661000 | 661100 | 650400–1064100 | 100.00 | 0 |
| C++ epoll | 315000 | loaded | ready-all | 264.733 | 5.92 | 9.07 | 740400 | 740600 | 720800–789900 | 100.00 | 0 |

Kernel CPU is process CPU less user time. Busy is the busiest sender thread as a fraction of elapsed time.
RSS is the active server after the drain. Progress compares the least and most updated live sessions.
The miss columns split all arrivals by whether their deadline had already elapsed at dispatch.

| Server | Offer/s | Condition | Client | Server kernel µs | Busy % | Extra CPU µs | RSS MiB | Progress | Late at send % | Late after send % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 315000 | base | full | 5.42 | 55.3 | 0.00 | 5.66 | 0.965 | 99.99 | 0.00 |
| Rill | 315000 | base | ready-all | 5.58 | 56.1 | 0.00 | 5.66 | 0.971 | 99.99 | 0.01 |
| Rill | 315000 | loaded | full | 5.48 | 58.8 | 1.03 | 5.66 | 0.971 | 100.00 | 0.00 |
| Rill | 315000 | loaded | ready-all | 5.57 | 59.5 | 1.03 | 5.66 | 0.955 | 100.00 | 0.00 |
| Tokio | 315000 | base | full | 5.30 | 54.0 | 0.00 | 9.13 | 0.981 | 99.99 | 0.00 |
| Tokio | 315000 | base | ready-all | 5.48 | 54.8 | 0.00 | 9.13 | 0.968 | 100.00 | 0.00 |
| Tokio | 315000 | loaded | full | 5.22 | 57.3 | 1.03 | 9.14 | 0.977 | 99.99 | 0.00 |
| Tokio | 315000 | loaded | ready-all | 5.46 | 58.5 | 1.03 | 9.13 | 0.965 | 100.00 | 0.00 |
| C++ epoll | 315000 | base | full | 5.49 | 56.2 | 0.00 | 6.78 | 0.971 | 99.99 | 0.01 |
| C++ epoll | 315000 | base | ready-all | 5.60 | 57.0 | 0.00 | 6.78 | 0.981 | 100.00 | 0.00 |
| C++ epoll | 315000 | loaded | full | 5.56 | 59.7 | 1.03 | 6.78 | 0.981 | 99.99 | 0.00 |
| C++ epoll | 315000 | loaded | ready-all | 5.54 | 60.2 | 1.03 | 6.78 | 0.968 | 100.00 | 0.00 |

## CPU budget at the offered rate

Four logical CPUs supply 12.698 µs per arrival at 315K/s before other work.
The combined cost is calculated per trial before taking medians. Kernel time is process CPU minus user time.
Staying within budget alone cannot establish headroom. Scheduling delays and uneven load can still cause misses.

| Server | Condition | Client | Server user µs | Server kernel µs | Client user µs | Client kernel µs | Combined µs | Within budget /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | base | full | 0.683 | 5.421 | 0.779 | 6.992 | 13.874 | 0 |
| Rill | base | ready-all | 0.683 | 5.579 | 0.792 | 7.363 | 14.426 | 0 |
| Rill | loaded | full | 0.698 | 5.484 | 1.408 | 7.492 | 15.067 | 0 |
| Rill | loaded | ready-all | 0.698 | 5.571 | 1.476 | 7.755 | 15.477 | 0 |
| Tokio | base | full | 1.183 | 5.302 | 0.780 | 7.011 | 14.426 | 0 |
| Tokio | base | ready-all | 1.111 | 5.484 | 0.820 | 7.138 | 14.553 | 0 |
| Tokio | loaded | full | 1.103 | 5.222 | 1.418 | 7.372 | 15.188 | 0 |
| Tokio | loaded | ready-all | 1.143 | 5.460 | 1.565 | 7.963 | 16.249 | 0 |
| C++ epoll | base | full | 0.381 | 5.492 | 0.744 | 6.919 | 13.544 | 1 |
| C++ epoll | base | ready-all | 0.357 | 5.603 | 0.807 | 7.152 | 13.919 | 0 |
| C++ epoll | loaded | full | 0.357 | 5.563 | 1.477 | 7.321 | 14.684 | 0 |
| C++ epoll | loaded | ready-all | 0.373 | 5.540 | 1.476 | 7.632 | 14.994 | 0 |
