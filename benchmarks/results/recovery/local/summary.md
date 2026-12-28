# WebSocket backlog recovery

Source `41d6f611a88c620da1329864c803f02cfb811075`. In the [identical-binary control](blind/summary.md), 0/8 pairs passed all variation limits and 16/16 trials met the delivery floor.
**The control failed. These measurements cannot establish a performance win.**
Full drains 16 positions. Wide drains 32. Catchup drains 16 unless at least 128 unclaimed arrivals are due, then it can drain 32.

## Optimized client, 315K/s

Each row shows medians of three runs. Rate counts replies verified in four seconds. CPU and latency include every reply through drain.
Loaded trials add at least 1 µs of sender CPU per update. Expanded is the share of updates served in larger catch-up groups.
Met counts trials above 300K verified/s with server CPU below 4.5 µs and scheduled p99 below 500 µs.

| Server | Load | Client | K/s | Server µs | Kernel µs | Client µs | RSS MiB | Min/max progress | Expanded % | Dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | base | full | 314.984 | 3.74 | 3.11 | 6.48 | 4.74 | 0.956 | 0.00 | 8353 | 8481 | 4562–35798 | 5.65 | 0 |
| Rill | base | catchup | 314.984 | 4.11 | 3.42 | 7.00 | 4.75 | 0.953 | 7.45 | 4993 | 5293 | 763–27909 | 7.95 | 0 |
| Rill | base | wide | 314.972 | 3.68 | 3.08 | 5.85 | 4.71 | 0.965 | 0.00 | 13903 | 14205 | 765–40555 | 5.04 | 0 |
| Rill | loaded | full | 314.984 | 3.86 | 3.28 | 7.72 | 4.75 | 0.934 | 0.00 | 7130 | 7291 | 4823–8748 | 11.34 | 0 |
| Rill | loaded | catchup | 314.984 | 4.13 | 3.44 | 7.70 | 4.75 | 0.943 | 7.98 | 2645 | 2902 | 2737–10122 | 9.00 | 0 |
| Rill | loaded | wide | 314.964 | 4.06 | 3.43 | 7.00 | 4.75 | 0.953 | 0.00 | 5538 | 6019 | 2251–9341 | 14.35 | 0 |
| Tokio | base | full | 314.988 | 4.27 | 3.09 | 6.32 | 8.48 | 0.950 | 0.00 | 3780 | 4004 | 1680–4146 | 5.10 | 0 |
| Tokio | base | catchup | 314.984 | 4.58 | 3.36 | 6.55 | 8.39 | 0.924 | 10.75 | 3818 | 4240 | 1711–5349 | 11.79 | 0 |
| Tokio | base | wide | 314.964 | 4.67 | 3.45 | 6.38 | 8.39 | 0.946 | 0.00 | 16124 | 16417 | 6720–27837 | 18.63 | 0 |
| Tokio | loaded | full | 314.984 | 4.69 | 3.35 | 7.64 | 8.39 | 0.931 | 0.00 | 43902 | 44037 | 27226–52333 | 38.14 | 0 |
| Tokio | loaded | catchup | 314.796 | 4.60 | 3.40 | 7.42 | 8.29 | 0.956 | 29.14 | 38098 | 38394 | 16848–158900 | 30.18 | 0 |
| Tokio | loaded | wide | 314.972 | 4.68 | 3.50 | 7.38 | 8.39 | 0.940 | 0.00 | 56053 | 56385 | 15729–59048 | 64.28 | 0 |
| C++ epoll | base | full | 314.984 | 3.83 | 3.35 | 6.66 | 5.19 | 0.962 | 0.00 | 943 | 1105 | 372–5020 | 3.50 | 1 |
| C++ epoll | base | catchup | 314.984 | 3.63 | 3.20 | 6.33 | 5.19 | 0.940 | 2.00 | 2232 | 2524 | 992–46177 | 2.30 | 0 |
| C++ epoll | base | wide | 314.964 | 3.96 | 3.47 | 6.35 | 5.19 | 0.962 | 0.00 | 2845 | 3134 | 743–29994 | 6.87 | 0 |
| C++ epoll | loaded | full | 314.984 | 3.98 | 3.51 | 7.94 | 5.19 | 0.968 | 0.00 | 2014 | 2172 | 2154–36374 | 4.19 | 0 |
| C++ epoll | loaded | catchup | 314.984 | 3.99 | 3.55 | 7.89 | 5.19 | 0.962 | 7.28 | 2987 | 3266 | 2838–11518 | 7.91 | 0 |
| C++ epoll | loaded | wide | 314.972 | 3.95 | 3.56 | 7.39 | 5.19 | 0.981 | 0.00 | 4717 | 4976 | 1278–11587 | 13.41 | 0 |

## Rill diagnostic client

Trace uses the original schedule. Pause holds groups due during each of 16 two-millisecond intervals.
Before and after count misses among arrivals in the adjacent 20 ms on each side. They exclude the pauses themselves.
The last column lists after counts in trial order. Other values are medians.

| Rate | Mode | Client | Expanded % | P99 µs | Updates each side | Before | After | Already late at dispatch after | After by run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 150000 | low-trace | full | 0.00 | 579 | 48000 | 463 | 500 | 58 | 1491, 500, 183 |
| 150000 | low-trace | catchup | 0.50 | 1148 | 48000 | 771 | 693 | 152 | 693, 297, 1580 |
| 150000 | low-pause | full | 0.00 | 3336 | 48000 | 2137 | 3565 | 2055 | 1470, 9528, 3565 |
| 150000 | low-pause | catchup | 0.76 | 1480 | 48000 | 1089 | 3436 | 1996 | 2064, 3848, 3436 |
| 315000 | high-trace | full | 0.00 | 17130 | 100800 | 1025 | 4378 | 3879 | 10072, 554, 4378 |
| 315000 | high-trace | catchup | 8.61 | 11810 | 100800 | 7127 | 6571 | 6392 | 6571, 1570, 12825 |
| 315000 | high-pause | full | 0.00 | 2963 | 100800 | 5554 | 33964 | 31103 | 33964, 23841, 35462 |
| 315000 | high-pause | catchup | 4.21 | 1874 | 100800 | 620 | 30970 | 27918 | 40914, 18794, 30970 |

## Long intervals in the unpaused full FIFO control

Totals across all four sender threads and all three runs at each rate. Phase duration is at least 500 µs.
The counter brackets include surrounding work. Runnable time is Linux run queue delay. Switch counts are numbers of intervals containing that switch type.
Late starts count dispatches in streaks classified by the longest interval preceding the first miss. Accumulated means no single interval exceeded the threshold.

| Rate | Phase | Long intervals | Gap ms | Bracket ms | CPU ms | Runnable ms | Voluntary | Involuntary | Late starts |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 150000 | Start | 2 | 2.90 | — | — | — | — | — | 0 |
| 150000 | Pace | 542 | 826.98 | 844.92 | 202.23 | 273.02 | 526 | 2 | 8340 |
| 150000 | Send | 266 | 483.19 | 499.99 | 482.40 | 13.09 | 6 | 45 | 3637 |
| 150000 | Verify | 269 | 354.88 | 369.13 | 52.91 | 252.62 | 255 | 1 | 753 |
| 150000 | Other | 44 | 53.00 | 53.76 | 13.66 | 5.73 | 8 | 5 | 391 |
| 150000 | Accumulated | 0 | 0.00 | — | — | — | — | — | 2909 |
| 315000 | Start | 3 | 5.68 | — | — | — | — | — | 2670 |
| 315000 | Pace | 99 | 219.23 | 222.17 | 26.95 | 171.00 | 91 | 0 | 11986 |
| 315000 | Send | 150 | 263.13 | 284.19 | 185.47 | 90.64 | 26 | 49 | 35871 |
| 315000 | Verify | 206 | 485.07 | 498.58 | 29.25 | 375.04 | 202 | 8 | 80675 |
| 315000 | Other | 28 | 50.12 | 50.53 | 5.19 | 31.17 | 5 | 13 | 19075 |
| 315000 | Accumulated | 0 | 0.00 | — | — | — | — | — | 134913 |
