# WebSocket backlog recovery

Source `41d6f611a88c620da1329864c803f02cfb811075`. In the [identical-binary control](blind/summary.md), 4/8 pairs passed all variation limits and 0/16 trials met the delivery floor.
**The control failed. These measurements cannot establish a performance win.**
Full drains 16 positions. Wide drains 32. Catchup drains 16 unless at least 128 unclaimed arrivals are due, then it can drain 32.

## Optimized client, 315K/s

Each row shows medians of three runs. Rate counts replies verified in four seconds. CPU and latency include every reply through drain.
Loaded trials add at least 1 µs of sender CPU per update. Expanded is the share of updates served in larger catch-up groups.
Met counts trials above 300K verified/s with server CPU below 4.5 µs and scheduled p99 below 500 µs.

| Server | Load | Client | K/s | Server µs | Kernel µs | Client µs | RSS MiB | Min/max progress | Expanded % | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | base | full | 228.964 | 8.13 | 7.44 | 9.28 | 6.18 | 0.974 | 0.00 | 1483300 | 1483500 | 1461400–1570700 | 100.00 | 0 |
| Rill | base | catchup | 230.741 | 8.04 | 7.33 | 9.21 | 6.16 | 0.977 | 99.76 | 1445300 | 1445700 | 1429200–1459300 | 100.00 | 0 |
| Rill | base | wide | 230.385 | 8.13 | 7.40 | 9.17 | 6.16 | 0.981 | 0.00 | 1451300 | 1451700 | 1440900–1535400 | 100.00 | 0 |
| Rill | loaded | full | 215.066 | 8.10 | 7.39 | 10.40 | 6.12 | 0.987 | 0.00 | 1830600 | 1830800 | 1753500–1855700 | 100.00 | 0 |
| Rill | loaded | catchup | 218.243 | 7.98 | 7.31 | 10.21 | 6.16 | 0.984 | 99.74 | 1752500 | 1752900 | 1744100–1785600 | 100.00 | 0 |
| Rill | loaded | wide | 217.060 | 8.10 | 7.41 | 10.28 | 6.14 | 0.990 | 0.00 | 1786000 | 1786400 | 1781200–1817000 | 100.00 | 0 |
| Tokio | base | full | 223.509 | 8.55 | 7.42 | 9.17 | 9.67 | 0.987 | 0.00 | 1580700 | 1580900 | 1562500–1655000 | 100.00 | 0 |
| Tokio | base | catchup | 225.368 | 8.52 | 7.37 | 9.24 | 9.70 | 0.984 | 99.80 | 1599200 | 1599700 | 1559500–1629300 | 100.00 | 0 |
| Tokio | base | wide | 224.453 | 8.54 | 7.44 | 9.22 | 9.67 | 0.984 | 0.00 | 1591100 | 1591500 | 1584600–1633100 | 100.00 | 0 |
| Tokio | loaded | full | 209.323 | 8.56 | 7.39 | 10.49 | 9.71 | 0.987 | 0.00 | 1999600 | 1999800 | 1976300–2047700 | 100.00 | 0 |
| Tokio | loaded | catchup | 209.476 | 8.52 | 7.42 | 10.42 | 9.67 | 0.984 | 99.81 | 1976000 | 1976400 | 1860400–1984700 | 100.00 | 0 |
| Tokio | loaded | wide | 211.209 | 8.56 | 7.44 | 10.33 | 9.67 | 0.987 | 0.00 | 1952600 | 1953000 | 1944100–2028900 | 100.00 | 0 |
| C++ epoll | base | full | 233.172 | 7.79 | 7.31 | 9.35 | 7.28 | 0.987 | 0.00 | 1407300 | 1407500 | 1347800–1425000 | 100.00 | 0 |
| C++ epoll | base | catchup | 232.943 | 7.79 | 7.30 | 9.23 | 7.23 | 0.981 | 99.74 | 1386900 | 1387300 | 1284500–1427800 | 100.00 | 0 |
| C++ epoll | base | wide | 235.977 | 7.77 | 7.29 | 9.14 | 7.29 | 0.987 | 0.00 | 1326700 | 1327100 | 1284500–1329200 | 100.00 | 0 |
| C++ epoll | loaded | full | 219.474 | 7.71 | 7.20 | 10.39 | 7.24 | 0.956 | 0.00 | 1724500 | 1724700 | 1579000–1802600 | 100.00 | 0 |
| C++ epoll | loaded | catchup | 216.948 | 7.78 | 7.27 | 10.32 | 7.25 | 0.987 | 99.76 | 1722500 | 1722900 | 1630700–1761600 | 100.00 | 0 |
| C++ epoll | loaded | wide | 220.880 | 7.75 | 7.28 | 10.27 | 7.24 | 0.987 | 0.00 | 1675100 | 1675600 | 1651900–1711700 | 100.00 | 0 |

## Rill diagnostic client

Trace uses the original schedule. Pause holds groups due during each of 16 two-millisecond intervals.
Before and after count misses among arrivals in the adjacent 20 ms on each side. They exclude the pauses themselves.
The last column lists after counts in trial order. Other values are medians.

| Rate | Mode | Client | Expanded % | P99 µs | Updates each side | Before | After | Already late at dispatch after | After by run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 150000 | low-trace | full | 0.00 | 417 | 48000 | 0 | 25 | 0 | 113, 0, 25 |
| 150000 | low-trace | catchup | 0.01 | 724 | 48000 | 393 | 366 | 38 | 16, 376, 366 |
| 150000 | low-pause | full | 0.00 | 1500 | 48000 | 332 | 8287 | 6663 | 8287, 8640, 8080 |
| 150000 | low-pause | catchup | 1.11 | 1601 | 48000 | 116 | 8108 | 6429 | 8163, 8007, 8108 |
| 315000 | high-trace | full | 0.00 | 1718300 | 100800 | 100800 | 100800 | 100800 | 100800, 100800, 100800 |
| 315000 | high-trace | catchup | 99.68 | 1663800 | 100800 | 100800 | 100800 | 100800 | 100800, 100800, 100800 |
| 315000 | high-pause | full | 0.00 | 1766800 | 100800 | 100800 | 100800 | 100800 | 100800, 100800, 100800 |
| 315000 | high-pause | catchup | 99.67 | 1744200 | 100800 | 100800 | 100800 | 100800 | 100800, 100800, 100800 |

## Long intervals in the unpaused full FIFO control

Totals across all four sender threads and all three runs at each rate. Phase duration is at least 500 µs.
The counter brackets include surrounding work. Runnable time is Linux run queue delay. Switch counts are numbers of intervals containing that switch type.
Late starts count dispatches in streaks classified by the longest interval preceding the first miss. Accumulated means no single interval exceeded the threshold.

| Rate | Phase | Long intervals | Gap ms | Bracket ms | CPU ms | Runnable ms | Voluntary | Involuntary | Late starts |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 150000 | Start | 1 | 0.66 | — | — | — | — | — | 0 |
| 150000 | Pace | 181 | 305.97 | 315.55 | 11.08 | 289.34 | 181 | 0 | 2493 |
| 150000 | Send | 6 | 9.52 | 9.80 | 1.35 | 8.43 | 0 | 5 | 65 |
| 150000 | Verify | 45 | 64.08 | 65.71 | 1.81 | 53.19 | 44 | 2 | 1391 |
| 150000 | Other | 0 | 0.00 | 0.00 | 0.00 | 0.00 | 0 | 0 | 0 |
| 150000 | Accumulated | 0 | 0.00 | — | — | — | — | — | 6961 |
| 315000 | Start | 1 | 1.30 | — | — | — | — | — | 312958 |
| 315000 | Pace | 0 | 0.00 | 0.00 | 0.00 | 0.00 | 0 | 0 | 0 |
| 315000 | Send | 30 | 40.07 | 41.59 | 4.22 | 37.23 | 0 | 27 | 0 |
| 315000 | Verify | 179 | 300.65 | 311.71 | 11.27 | 211.61 | 177 | 4 | 0 |
| 315000 | Other | 4 | 6.44 | 6.49 | 0.08 | 2.45 | 0 | 3 | 0 |
| 315000 | Accumulated | 0 | 0.00 | — | — | — | — | — | 3466817 |
