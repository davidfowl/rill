# WebSocket backlog recovery

Source `41d6f611a88c620da1329864c803f02cfb811075`. In the [identical-binary control](blind/summary.md), 1/8 pairs passed all variation limits and 3/16 trials met the delivery floor.
**The control failed. These measurements cannot establish a performance win.**
Full drains 16 positions. Wide drains 32. Catchup drains 16 unless at least 128 unclaimed arrivals are due, then it can drain 32.

## Optimized client, 315K/s

Each row shows medians of three runs. Rate counts replies verified in four seconds. CPU and latency include every reply through drain.
Loaded trials add at least 1 µs of sender CPU per update. Expanded is the share of updates served in larger catch-up groups.
Met counts trials above 300K verified/s with server CPU below 4.5 µs and scheduled p99 below 500 µs.

| Server | Load | Client | K/s | Server µs | Kernel µs | Client µs | RSS MiB | Min/max progress | Expanded % | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | base | full | 303.659 | 5.84 | 5.16 | 7.14 | 5.66 | 0.959 | 0.00 | 176000 | 176200 | 21411–382300 | 100.00 | 0 |
| Rill | base | catchup | 314.975 | 5.78 | 5.06 | 6.66 | 5.66 | 0.971 | 5.46 | 856 | 1151 | 1133–12797 | 13.72 | 0 |
| Rill | base | wide | 314.972 | 5.06 | 4.46 | 6.20 | 5.66 | 0.974 | 0.00 | 833 | 1136 | 970–23191 | 4.63 | 0 |
| Rill | loaded | full | 264.260 | 5.91 | 5.21 | 9.14 | 5.66 | 0.962 | 0.00 | 753000 | 753200 | 381500–1053900 | 100.00 | 0 |
| Rill | loaded | catchup | 314.945 | 5.33 | 4.71 | 7.31 | 5.66 | 0.962 | 71.31 | 7883 | 8168 | 5896–265000 | 98.23 | 0 |
| Rill | loaded | wide | 314.964 | 5.08 | 4.44 | 7.06 | 5.66 | 0.971 | 0.00 | 7754 | 8022 | 3766–45003 | 23.29 | 0 |
| Tokio | base | full | 306.053 | 6.14 | 5.11 | 6.88 | 9.14 | 0.959 | 0.00 | 116500 | 116700 | 116300–587200 | 100.00 | 0 |
| Tokio | base | catchup | 314.952 | 5.90 | 4.87 | 6.64 | 9.14 | 0.959 | 18.80 | 11918 | 12207 | 3571–55414 | 54.28 | 0 |
| Tokio | base | wide | 314.964 | 5.66 | 4.57 | 6.86 | 9.13 | 0.974 | 0.00 | 22201 | 22495 | 16282–467600 | 62.09 | 0 |
| Tokio | loaded | full | 280.509 | 6.17 | 5.07 | 7.98 | 9.14 | 0.968 | 0.00 | 478500 | 478700 | 405600–536500 | 100.00 | 0 |
| Tokio | loaded | catchup | 314.940 | 5.51 | 4.56 | 7.11 | 9.14 | 0.959 | 83.55 | 32607 | 32879 | 11570–410600 | 99.67 | 0 |
| Tokio | loaded | wide | 314.940 | 5.26 | 4.31 | 6.96 | 9.14 | 0.974 | 0.00 | 37242 | 37528 | 4796–242100 | 28.07 | 0 |
| C++ epoll | base | full | 314.984 | 5.55 | 5.24 | 6.69 | 6.78 | 0.974 | 0.00 | 16804 | 16952 | 8885–334100 | 34.08 | 0 |
| C++ epoll | base | catchup | 314.980 | 5.51 | 5.17 | 6.71 | 6.78 | 0.977 | 7.94 | 3994 | 4286 | 833–269300 | 8.64 | 0 |
| C++ epoll | base | wide | 314.972 | 4.82 | 4.52 | 6.05 | 6.78 | 0.974 | 0.00 | 2746 | 3040 | 919–406100 | 4.71 | 0 |
| C++ epoll | loaded | full | 274.392 | 5.57 | 5.25 | 8.76 | 6.78 | 0.959 | 0.00 | 574600 | 574700 | 224300–627900 | 100.00 | 0 |
| C++ epoll | loaded | catchup | 314.952 | 5.31 | 4.96 | 7.34 | 6.78 | 0.952 | 36.05 | 4233 | 4511 | 2534–237800 | 92.89 | 0 |
| C++ epoll | loaded | wide | 307.180 | 4.88 | 4.58 | 7.95 | 6.77 | 0.965 | 0.00 | 100200 | 100500 | 25595–145100 | 100.00 | 0 |

## Rill diagnostic client

Trace uses the original schedule. Pause holds groups due during each of 16 two-millisecond intervals.
Before and after count misses among arrivals in the adjacent 20 ms on each side. They exclude the pauses themselves.
The last column lists after counts in trial order. Other values are medians.

| Rate | Mode | Client | Expanded % | P99 µs | Updates each side | Before | After | Already late at dispatch after | After by run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 150000 | low-trace | full | 0.00 | 372 | 48000 | 7 | 23 | 0 | 114, 16, 23 |
| 150000 | low-trace | catchup | 0.00 | 352 | 48000 | 0 | 0 | 0 | 236, 0, 0 |
| 150000 | low-pause | full | 0.00 | 1167 | 48000 | 186 | 4190 | 3061 | 4190, 3645, 4488 |
| 150000 | low-pause | catchup | 0.71 | 1019 | 48000 | 96 | 3029 | 2263 | 2905, 3029, 3408 |
| 315000 | high-trace | full | 0.00 | 34730 | 100800 | 100800 | 100800 | 100800 | 100800, 100800, 94500 |
| 315000 | high-trace | catchup | 14.54 | 2628 | 100800 | 48405 | 40556 | 4859 | 20765, 77260, 40556 |
| 315000 | high-pause | full | 0.00 | 236800 | 100800 | 100800 | 100800 | 100800 | 100800, 100800, 100800 |
| 315000 | high-pause | catchup | 34.26 | 16498 | 100800 | 57937 | 95053 | 72112 | 77978, 97860, 95053 |

## Long intervals in the unpaused full FIFO control

Totals across all four sender threads and all three runs at each rate. Phase duration is at least 500 µs.
The counter brackets include surrounding work. Runnable time is Linux run queue delay. Switch counts are numbers of intervals containing that switch type.
Late starts count dispatches in streaks classified by the longest interval preceding the first miss. Accumulated means no single interval exceeded the threshold.

| Rate | Phase | Long intervals | Gap ms | Bracket ms | CPU ms | Runnable ms | Voluntary | Involuntary | Late starts |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 150000 | Start | 3 | 5.31 | — | — | — | — | — | 64 |
| 150000 | Pace | 157 | 299.86 | 307.61 | 9.06 | 278.03 | 157 | 0 | 2062 |
| 150000 | Send | 3 | 5.60 | 5.79 | 0.23 | 5.54 | 0 | 3 | 32 |
| 150000 | Verify | 11 | 17.00 | 17.41 | 0.55 | 16.13 | 11 | 0 | 224 |
| 150000 | Other | 0 | 0.00 | 0.00 | 0.00 | 0.00 | 0 | 0 | 0 |
| 150000 | Accumulated | 0 | 0.00 | — | — | — | — | — | 340 |
| 315000 | Start | 2 | 1.13 | — | — | — | — | — | 0 |
| 315000 | Pace | 2 | 2.30 | 2.33 | 0.06 | 0.89 | 2 | 0 | 637744 |
| 315000 | Send | 17 | 19.59 | 20.58 | 3.35 | 17.09 | 0 | 15 | 8 |
| 315000 | Verify | 175 | 324.57 | 332.72 | 9.83 | 221.67 | 174 | 2 | 9766 |
| 315000 | Other | 1 | 0.99 | 1.00 | 0.02 | 0.98 | 0 | 1 | 0 |
| 315000 | Accumulated | 0 | 0.00 | — | — | — | — | — | 3055342 |
