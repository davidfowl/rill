# Client CPU reserve on four shared CPUs

Revision `252ba78349a92ff06f9cd571dda02333107db284`. Each row summarizes three separate processes. All 4,092 live sessions progressed and four expired per trial.
Rate counts verified updates by the four-second cutoff. Latency starts at the intended arrival and includes the drain.
The p99 range covers all three runs. Other measurements are medians. The last column counts trials meeting all three WebSocket rate, CPU and p99 thresholds.

Loaded rows add at least 1 µs of measured sender CPU per update. The same direct client drives all three servers.

Full waits for 16 FIFO positions. FIFO and ready wait for eight in send or epoll order. Ready-all also finishes the returned epoll batch.
Thresholds are over 300K verified/s, under 4.5 µs server CPU per update and under 500 µs scheduled p99 in the same trial.

| Server | Offer/s | Condition | Client | Verified K/s | Server µs | Client µs | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 315000 | base | full | 314.984 | 3.92 | 6.54 | 16680 | 16828 | 450–70991 | 6.52 | 1 |
| Rill | 315000 | base | ready-all | 314.987 | 4.09 | 6.45 | 14256 | 14420 | 13960–49131 | 11.19 | 0 |
| Rill | 315000 | loaded | full | 314.984 | 3.90 | 7.42 | 7232 | 7368 | 1521–31986 | 15.75 | 0 |
| Rill | 315000 | loaded | ready-all | 314.985 | 3.94 | 7.39 | 14342 | 14480 | 7157–47565 | 14.82 | 0 |
| Tokio | 315000 | base | full | 314.984 | 4.15 | 6.10 | 16418 | 16551 | 7683–22651 | 6.22 | 0 |
| Tokio | 315000 | base | ready-all | 314.988 | 4.68 | 6.37 | 29106 | 29281 | 494–32720 | 9.50 | 1 |
| Tokio | 315000 | loaded | full | 314.984 | 4.20 | 6.94 | 33738 | 33878 | 3899–55975 | 11.90 | 0 |
| Tokio | 315000 | loaded | ready-all | 314.983 | 4.33 | 7.00 | 36433 | 36570 | 16015–54080 | 25.71 | 0 |
| C++ epoll | 315000 | base | full | 314.984 | 3.85 | 6.44 | 4212 | 4356 | 4172–28727 | 2.23 | 0 |
| C++ epoll | 315000 | base | ready-all | 314.986 | 4.27 | 6.73 | 14252 | 14397 | 897–43569 | 7.28 | 0 |
| C++ epoll | 315000 | loaded | full | 314.984 | 3.71 | 7.42 | 14206 | 14326 | 14194–15133 | 10.80 | 0 |
| C++ epoll | 315000 | loaded | ready-all | 314.981 | 3.73 | 7.22 | 14271 | 14402 | 1810–23741 | 12.60 | 0 |

Kernel CPU is process CPU less user time. Busy is the busiest sender thread as a fraction of elapsed time.
RSS is the active server after the drain. Progress compares the least and most updated live sessions.
The miss columns split all arrivals by whether their deadline had already elapsed at dispatch.

| Server | Offer/s | Condition | Client | Server kernel µs | Busy % | Extra CPU µs | RSS MiB | Progress | Late at send % | Late after send % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 315000 | base | full | 3.27 | 51.6 | 0.00 | 4.73 | 0.934 | 5.57 | 0.52 |
| Rill | 315000 | base | ready-all | 3.44 | 50.9 | 0.00 | 4.73 | 0.925 | 10.11 | 0.89 |
| Rill | 315000 | loaded | full | 3.32 | 58.8 | 1.05 | 4.75 | 0.955 | 14.48 | 1.20 |
| Rill | 315000 | loaded | ready-all | 3.36 | 58.2 | 1.06 | 4.75 | 0.952 | 13.95 | 0.87 |
| Tokio | 315000 | base | full | 3.10 | 48.3 | 0.00 | 8.40 | 0.971 | 5.81 | 0.58 |
| Tokio | 315000 | base | ready-all | 3.48 | 50.1 | 0.00 | 8.29 | 0.925 | 8.03 | 0.93 |
| Tokio | 315000 | loaded | full | 3.03 | 54.8 | 1.05 | 8.30 | 0.925 | 11.51 | 0.59 |
| Tokio | 315000 | loaded | ready-all | 3.27 | 55.0 | 1.06 | 8.41 | 0.935 | 25.16 | 0.91 |
| C++ epoll | 315000 | base | full | 3.37 | 50.9 | 0.00 | 5.19 | 0.959 | 1.78 | 0.45 |
| C++ epoll | 315000 | base | ready-all | 3.77 | 53.3 | 0.00 | 5.19 | 0.918 | 6.18 | 0.69 |
| C++ epoll | 315000 | loaded | full | 3.26 | 58.5 | 1.06 | 5.19 | 0.959 | 9.98 | 0.82 |
| C++ epoll | 315000 | loaded | ready-all | 3.29 | 56.7 | 1.06 | 5.19 | 0.968 | 11.94 | 0.66 |

## CPU budget at the offered rate

Four logical CPUs supply 12.698 µs per arrival at 315K/s before other work.
The combined cost is calculated per trial before taking medians. Kernel time is process CPU minus user time.
Staying within budget alone cannot establish headroom. Scheduling delays and uneven load can still cause misses.

| Server | Condition | Client | Server user µs | Server kernel µs | Client user µs | Client kernel µs | Combined µs | Within budget /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | base | full | 0.643 | 3.270 | 0.957 | 5.454 | 10.457 | 3 |
| Rill | base | ready-all | 0.651 | 3.437 | 0.929 | 5.521 | 10.514 | 3 |
| Rill | loaded | full | 0.635 | 3.317 | 1.507 | 5.757 | 11.315 | 3 |
| Rill | loaded | ready-all | 0.698 | 3.357 | 1.490 | 5.900 | 11.318 | 3 |
| Tokio | base | full | 1.135 | 3.095 | 0.805 | 5.297 | 10.252 | 3 |
| Tokio | base | ready-all | 1.206 | 3.484 | 0.823 | 5.555 | 11.057 | 3 |
| Tokio | loaded | full | 1.167 | 3.032 | 1.517 | 5.425 | 11.141 | 3 |
| Tokio | loaded | ready-all | 1.119 | 3.270 | 1.526 | 5.441 | 11.325 | 3 |
| C++ epoll | base | full | 0.476 | 3.373 | 0.884 | 5.647 | 10.290 | 3 |
| C++ epoll | base | ready-all | 0.484 | 3.770 | 0.930 | 5.798 | 10.996 | 3 |
| C++ epoll | loaded | full | 0.444 | 3.262 | 1.578 | 5.873 | 11.131 | 3 |
| C++ epoll | loaded | ready-all | 0.484 | 3.286 | 1.459 | 5.758 | 10.947 | 3 |
