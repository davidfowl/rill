# Delivery under a scheduled WebSocket load

Four workers and four senders share four CPUs with SCHED_BATCH. A sender visits the sockets of its paired worker. Each has eight FIFO slots with single refills and fixed arrival ordinals.

Each number is the median of three fresh processes, except pass counts. Warm-up takes two nominal seconds with the last 125 ms paced. Measurements cover four seconds plus the drain. Verified k/s counts replies checked by four seconds. Four of 4,096 sessions must expire. Progress compares the least and most active sessions.

## Rate sweep

Dispatch p99 measures the delay before encoding. Send p99 includes encoding through verification. Scheduled p99 includes both. Passes count trials with scheduled p99 below 500 µs.

| Server | Offer k/s | Verified k/s | Client cores | Server cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Late by 500 µs | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 120 | 119.993 | 3.07 | 0.92 | 7.67 | 99.2% | 65 | 285 | 330 | 0.690% | 3/3 |
| Rill | 180 | 179.992 | 2.58 | 1.41 | 7.82 | 99.4% | 5345 | 203 | 5519 | 2.746% | 0/3 |
| Rill | 240 | 221.357 | 2.31 | 1.67 | 7.53 | 99.6% | 324600 | 173 | 324800 | 99.978% | 0/3 |
| Rill | 300 | 226.243 | 2.28 | 1.67 | 7.47 | 99.7% | 1340600 | 168 | 1340700 | 99.988% | 0/3 |
| Rill | 360 | 221.391 | 2.29 | 1.65 | 7.60 | 99.7% | 2601300 | 174 | 2601400 | 99.993% | 0/3 |
| C++ epoll | 120 | 119.992 | 3.10 | 0.89 | 7.44 | 99.2% | 63 | 284 | 328 | 0.669% | 2/3 |
| C++ epoll | 180 | 179.992 | 2.62 | 1.35 | 7.53 | 99.4% | 3601 | 200 | 3789 | 2.052% | 0/3 |
| C++ epoll | 240 | 227.131 | 2.32 | 1.64 | 7.25 | 99.6% | 239300 | 166 | 239400 | 99.973% | 0/3 |
| C++ epoll | 300 | 229.718 | 2.30 | 1.64 | 7.20 | 99.7% | 1229600 | 163 | 1229700 | 99.988% | 0/3 |
| C++ epoll | 360 | 227.003 | 2.32 | 1.63 | 7.23 | 99.7% | 2298900 | 174 | 2299100 | 99.994% | 0/3 |
| Tokio | 120 | 119.994 | 3.02 | 0.96 | 8.04 | 99.2% | 2384 | 286 | 2651 | 1.456% | 1/3 |
| Tokio | 180 | 179.991 | 2.52 | 1.45 | 8.07 | 99.4% | 6094 | 203 | 6272 | 4.056% | 0/3 |
| Tokio | 240 | 211.392 | 2.26 | 1.67 | 7.94 | 99.6% | 547700 | 176 | 547900 | 99.969% | 0/3 |
| Tokio | 300 | 222.300 | 2.27 | 1.70 | 7.64 | 99.7% | 1365200 | 167 | 1365400 | 99.988% | 0/3 |
| Tokio | 360 | 219.420 | 2.26 | 1.68 | 7.75 | 99.7% | 2545700 | 171 | 2545900 | 99.993% | 0/3 |

## Backlog snapshots

Each of 16 quarter-second boundaries counts arrivals due before that instant. Waiting means due but encoding has not started. Peak is the maximum of those samples. Busy counts samples with at least 500 µs of arrivals waiting at the offered rate. Final waiting and in flight are measured at four seconds. In flight counts dispatched updates still awaiting verification. The sampled peak can miss shorter stalls.

| Server | Offer k/s | Peak waiting | Busy / 16 | Final waiting | Final in flight |
| --- | ---: | ---: | ---: | ---: | ---: |
| Rill | 120 | 2 | 0 | 1 | 27 |
| Rill | 180 | 758 | 1 | 3 | 30 |
| Rill | 240 | 74541 | 16 | 74541 | 32 |
| Rill | 300 | 294995 | 16 | 294995 | 32 |
| Rill | 360 | 554404 | 16 | 554404 | 32 |
| C++ epoll | 120 | 2 | 0 | 1 | 27 |
| C++ epoll | 180 | 541 | 2 | 1 | 30 |
| C++ epoll | 240 | 51443 | 16 | 51443 | 32 |
| C++ epoll | 300 | 281098 | 16 | 281098 | 32 |
| C++ epoll | 360 | 531957 | 16 | 531957 | 32 |
| Tokio | 120 | 437 | 1 | 0 | 25 |
| Tokio | 180 | 683 | 2 | 5 | 31 |
| Tokio | 240 | 114402 | 16 | 114402 | 32 |
| Tokio | 300 | 310767 | 16 | 310767 | 32 |
| Tokio | 360 | 562290 | 16 | 562290 | 31 |

## Controls at 300K/s

Cold uses the original unpaced warm-up. Paced exercises the measured path during the last 125 ms. Plain uses the same paced warm-up with timeline collection compiled out. First delay is the largest initial dispatch delay across senders, including waiting for the first group.

| Server | Client | First delay µs | Verified k/s | Dispatch p99 µs | Scheduled p99 µs | Client cores | Server µs/update | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | cold | 867.7 | 222.065 | 1407200 | 1407300 | 2.28 | 7.53 | 0/3 |
| Rill | paced | 664.8 | 226.243 | 1340600 | 1340700 | 2.28 | 7.47 | 0/3 |
| Rill | plain | — | 213.363 | 1602000 | 1602100 | 2.33 | 7.70 | 0/3 |
| C++ epoll | cold | 2405.6 | 227.472 | 1265200 | 1265400 | 2.33 | 7.23 | 0/3 |
| C++ epoll | paced | 1095.9 | 229.718 | 1229600 | 1229700 | 2.30 | 7.20 | 0/3 |
| C++ epoll | plain | — | 225.525 | 1292000 | 1292100 | 2.34 | 7.28 | 0/3 |
| Tokio | cold | 1094.7 | 217.647 | 1465800 | 1465900 | 2.26 | 7.72 | 0/3 |
| Tokio | paced | 785.7 | 222.300 | 1365200 | 1365400 | 2.27 | 7.64 | 0/3 |
| Tokio | plain | — | 211.758 | 1710100 | 1710300 | 2.28 | 7.96 | 0/3 |
