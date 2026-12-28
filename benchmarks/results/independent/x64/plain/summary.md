# Client CPU reserve on four shared CPUs

Revision `e68a6abbe2cad847faea2d3257b95a4eda26f381`. Each row summarizes three separate processes. All 4,092 live sessions progressed and four expired per trial.
Rate counts verified updates by the four-second cutoff. Latency starts at the intended arrival and includes the drain.
The p99 range covers all three runs. Other measurements are medians. The last column counts trials meeting all three WebSocket rate, CPU and p99 thresholds.

Loaded rows add at least 1 µs of measured sender CPU per update. The same direct client drives all three servers.

Full waits for 16 FIFO positions. FIFO and ready wait for eight in send or epoll order. Ready-all also finishes the returned epoll batch.
Thresholds are over 300K verified/s, under 4.5 µs server CPU per update and under 500 µs scheduled p99 in the same trial.

| Server | Offer/s | Condition | Client | Verified K/s | Server µs | Client µs | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 315000 | base | full | 231.024 | 7.54 | 9.69 | 1424200 | 1424400 | 1252400–1544900 | 100.00 | 0 |
| Rill | 315000 | base | ready-all | 224.688 | 8.00 | 10.06 | 1698000 | 1698200 | 1617800–1851000 | 100.00 | 0 |
| Rill | 315000 | loaded | full | 213.380 | 7.67 | 10.97 | 1873900 | 1874200 | 1710600–1959600 | 100.00 | 0 |
| Rill | 315000 | loaded | ready-all | 206.887 | 8.00 | 11.24 | 2077100 | 2077300 | 2015900–2103100 | 100.00 | 0 |
| Tokio | 315000 | base | full | 223.298 | 8.01 | 9.83 | 1619300 | 1619500 | 1491900–1729300 | 100.00 | 0 |
| Tokio | 315000 | base | ready-all | 209.425 | 8.52 | 10.33 | 1959800 | 1960100 | 1814000–2020900 | 100.00 | 0 |
| Tokio | 315000 | loaded | full | 206.366 | 8.21 | 11.16 | 2106200 | 2106400 | 1991100–2113700 | 100.00 | 0 |
| Tokio | 315000 | loaded | ready-all | 197.938 | 8.57 | 11.38 | 2322000 | 2322200 | 2222700–2324100 | 100.00 | 0 |
| C++ epoll | 315000 | base | full | 236.601 | 7.32 | 9.48 | 1294000 | 1294200 | 1227100–1492500 | 100.00 | 0 |
| C++ epoll | 315000 | base | ready-all | 219.895 | 7.84 | 10.13 | 1661600 | 1661900 | 1435100–1802700 | 100.00 | 0 |
| C++ epoll | 315000 | loaded | full | 213.911 | 7.60 | 11.02 | 1862400 | 1862600 | 1782100–1981500 | 100.00 | 0 |
| C++ epoll | 315000 | loaded | ready-all | 210.374 | 7.83 | 11.12 | 1964800 | 1965000 | 1920000–2083800 | 100.00 | 0 |

Kernel CPU is process CPU less user time. Busy is the busiest sender thread as a fraction of elapsed time.
RSS is the active server after the drain. Progress compares the least and most updated live sessions.
The miss columns split all arrivals by whether their deadline had already elapsed at dispatch.

| Server | Offer/s | Condition | Client | Server kernel µs | Busy % | Extra CPU µs | RSS MiB | Progress | Late at send % | Late after send % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 315000 | base | full | 6.95 | 56.2 | 0.00 | 6.24 | 0.984 | 100.00 | 0.00 |
| Rill | 315000 | base | ready-all | 7.40 | 55.6 | 0.00 | 6.15 | 0.971 | 99.99 | 0.00 |
| Rill | 315000 | loaded | full | 6.99 | 58.6 | 1.03 | 6.12 | 0.977 | 100.00 | 0.00 |
| Rill | 315000 | loaded | ready-all | 7.37 | 58.2 | 1.03 | 6.28 | 0.990 | 100.00 | 0.00 |
| Tokio | 315000 | base | full | 6.83 | 55.0 | 0.00 | 9.68 | 0.981 | 100.00 | 0.00 |
| Tokio | 315000 | base | ready-all | 7.37 | 54.5 | 0.00 | 9.67 | 0.984 | 100.00 | 0.00 |
| Tokio | 315000 | loaded | full | 7.02 | 57.5 | 1.03 | 9.68 | 0.987 | 99.99 | 0.01 |
| Tokio | 315000 | loaded | ready-all | 7.41 | 56.8 | 1.03 | 9.62 | 0.981 | 99.99 | 0.01 |
| C++ epoll | 315000 | base | full | 6.86 | 56.7 | 0.00 | 7.25 | 0.981 | 100.00 | 0.00 |
| C++ epoll | 315000 | base | ready-all | 7.39 | 56.3 | 0.00 | 7.26 | 0.987 | 99.99 | 0.01 |
| C++ epoll | 315000 | loaded | full | 7.11 | 59.0 | 1.03 | 7.29 | 0.981 | 100.00 | 0.00 |
| C++ epoll | 315000 | loaded | ready-all | 7.36 | 58.4 | 1.03 | 7.25 | 0.984 | 100.00 | 0.00 |

## CPU budget at the offered rate

Four logical CPUs supply 12.698 µs per arrival at 315K/s before other work.
The combined cost is calculated per trial before taking medians. Kernel time is process CPU minus user time.
Staying within budget alone cannot establish headroom. Scheduling delays and uneven load can still cause misses.

| Server | Condition | Client | Server user µs | Server kernel µs | Client user µs | Client kernel µs | Combined µs | Within budget /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | base | full | 0.603 | 6.952 | 0.669 | 9.065 | 17.233 | 0 |
| Rill | base | ready-all | 0.595 | 7.405 | 0.702 | 9.359 | 18.061 | 0 |
| Rill | loaded | full | 0.643 | 6.992 | 1.135 | 9.854 | 18.640 | 0 |
| Rill | loaded | ready-all | 0.635 | 7.365 | 1.096 | 10.145 | 19.241 | 0 |
| Tokio | base | full | 1.143 | 6.833 | 0.637 | 9.192 | 17.837 | 0 |
| Tokio | base | ready-all | 1.167 | 7.373 | 0.756 | 9.539 | 18.850 | 0 |
| Tokio | loaded | full | 1.151 | 7.024 | 1.088 | 9.971 | 19.365 | 0 |
| Tokio | loaded | ready-all | 1.159 | 7.413 | 1.088 | 10.290 | 19.954 | 0 |
| C++ epoll | base | full | 0.460 | 6.857 | 0.627 | 8.857 | 16.797 | 0 |
| C++ epoll | base | ready-all | 0.452 | 7.389 | 0.696 | 9.436 | 17.973 | 0 |
| C++ epoll | loaded | full | 0.484 | 7.111 | 1.118 | 9.920 | 18.616 | 0 |
| C++ epoll | loaded | ready-all | 0.437 | 7.357 | 1.118 | 9.988 | 18.948 | 0 |
