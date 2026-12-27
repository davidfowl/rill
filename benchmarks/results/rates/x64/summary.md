# Delivery under a scheduled WebSocket load

Two pinned senders and two server workers use disjoint CPU pairs with SCHED_OTHER. Each sender has 16 FIFO slots and claims groups of eight arrivals after the initial fill. Sockets are globally shuffled.

Each number is the median of three fresh processes, except pass counts. Warm-up takes two nominal seconds with the last 125 ms paced. Measurements cover four seconds plus the drain. Verified k/s counts replies checked by four seconds. Four of 4,096 sessions must expire. Progress compares the least and most active sessions.

## Rate sweep

Dispatch p99 measures the delay before encoding. Send p99 includes encoding through verification. Scheduled p99 includes both. Passes count trials with scheduled p99 below 500 µs.

| Server | Offer k/s | Verified k/s | Client cores | Server cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Late by 500 µs | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 120 | 119.995 | 1.96 | 0.62 | 5.15 | 97.5% | 5877 | 322 | 6087 | 4.713% | 0/3 |
| Rill | 180 | 179.992 | 1.95 | 0.84 | 4.67 | 97.8% | 4593 | 255 | 4733 | 6.936% | 0/3 |
| Rill | 240 | 239.994 | 1.96 | 1.08 | 4.49 | 98.7% | 8983 | 198 | 9086 | 21.653% | 0/3 |
| Rill | 300 | 298.624 | 1.90 | 1.21 | 4.03 | 95.7% | 53558 | 217 | 53638 | 31.302% | 0/3 |
| Rill | 360 | 320.121 | 1.83 | 1.37 | 4.38 | 98.3% | 579600 | 215 | 579800 | 95.449% | 0/3 |
| C++ epoll | 120 | 119.994 | 1.98 | 0.58 | 4.83 | 97.5% | 902 | 301 | 1150 | 2.863% | 0/3 |
| C++ epoll | 180 | 179.992 | 1.96 | 0.84 | 4.65 | 98.9% | 3932 | 223 | 4087 | 6.507% | 0/3 |
| C++ epoll | 240 | 239.985 | 1.94 | 1.03 | 4.28 | 98.3% | 21181 | 211 | 21281 | 16.466% | 0/3 |
| C++ epoll | 300 | 299.327 | 1.90 | 1.21 | 4.03 | 98.6% | 43231 | 207 | 43314 | 43.866% | 0/3 |
| C++ epoll | 360 | 332.257 | 1.88 | 1.32 | 3.91 | 97.8% | 320500 | 206 | 320600 | 98.926% | 0/3 |
| Tokio | 120 | 119.996 | 1.99 | 0.70 | 5.83 | 98.3% | 940 | 259 | 1174 | 1.441% | 0/3 |
| Tokio | 180 | 179.996 | 1.93 | 1.09 | 6.08 | 98.9% | 14225 | 219 | 14370 | 6.976% | 0/3 |
| Tokio | 240 | 239.994 | 1.90 | 1.36 | 5.69 | 97.9% | 8173 | 202 | 8266 | 7.724% | 0/3 |
| Tokio | 300 | 299.928 | 1.83 | 1.58 | 5.28 | 98.6% | 19566 | 177 | 19651 | 40.554% | 0/3 |
| Tokio | 360 | 328.621 | 1.63 | 1.69 | 5.17 | 97.2% | 390800 | 182 | 390900 | 98.618% | 0/3 |
| libuv | 120 | 119.996 | 1.96 | 0.75 | 6.25 | 97.5% | 3847 | 287 | 4100 | 3.320% | 0/3 |
| libuv | 180 | 179.992 | 1.93 | 1.02 | 5.65 | 97.8% | 9208 | 273 | 9342 | 7.916% | 0/3 |
| libuv | 240 | 239.993 | 1.83 | 1.30 | 5.43 | 98.7% | 39216 | 235 | 39319 | 25.979% | 0/3 |
| libuv | 300 | 298.294 | 1.80 | 1.44 | 4.96 | 99.0% | 76314 | 235 | 76393 | 79.426% | 0/3 |
| libuv | 360 | 334.622 | 1.84 | 1.54 | 4.61 | 95.6% | 352300 | 207 | 352400 | 99.998% | 0/3 |
| Netty | 120 | 119.993 | 1.84 | 1.02 | 8.48 | 97.5% | 7107 | 379 | 7326 | 11.858% | 0/3 |
| Netty | 180 | 179.987 | 1.70 | 1.31 | 7.31 | 98.9% | 51114 | 322 | 51256 | 30.205% | 0/3 |
| Netty | 240 | 225.923 | 1.45 | 1.64 | 7.23 | 97.9% | 326400 | 320 | 326500 | 99.996% | 0/3 |
| Netty | 300 | 246.200 | 1.43 | 1.65 | 6.77 | 98.0% | 884200 | 307 | 884300 | 99.996% | 0/3 |
| Netty | 360 | 239.511 | 1.46 | 1.65 | 6.65 | 98.9% | 1800000 | 273 | 1800100 | 99.999% | 0/3 |
| Kestrel | 120 | 119.931 | 1.58 | 1.77 | 14.77 | 98.3% | 19725 | 460 | 19928 | 36.791% | 0/3 |
| Kestrel | 180 | 155.182 | 1.23 | 1.80 | 11.47 | 98.9% | 601800 | 408 | 602000 | 99.996% | 0/3 |
| Kestrel | 240 | 151.917 | 1.21 | 1.82 | 12.74 | 98.7% | 2632800 | 450 | 2633000 | 99.995% | 0/3 |
| Kestrel | 300 | 145.233 | 1.23 | 1.81 | 12.29 | 99.3% | 4120600 | 448 | 4120700 | 99.997% | 0/3 |
| Kestrel | 360 | 158.592 | 1.24 | 1.81 | 11.60 | 99.4% | 5076200 | 394 | 5076400 | 99.998% | 0/3 |

## Backlog snapshots

Each of 16 quarter-second boundaries counts arrivals due before that instant. Waiting means due but encoding has not started. Peak is the maximum of those samples. Busy counts samples with at least 500 µs of arrivals waiting at the offered rate. Final waiting and in flight are measured at four seconds. In flight counts dispatched updates still awaiting verification. The sampled peak can miss shorter stalls.

| Server | Offer k/s | Peak waiting | Busy / 16 | Final waiting | Final in flight |
| --- | ---: | ---: | ---: | ---: | ---: |
| Rill | 120 | 12 | 0 | 3 | 18 |
| Rill | 180 | 735 | 1 | 7 | 23 |
| Rill | 240 | 2042 | 4 | 7 | 19 |
| Rill | 300 | 7258 | 3 | 5473 | 28 |
| Rill | 360 | 159486 | 15 | 159486 | 30 |
| C++ epoll | 120 | 9 | 0 | 4 | 19 |
| C++ epoll | 180 | 223 | 1 | 7 | 25 |
| C++ epoll | 240 | 4719 | 4 | 37 | 22 |
| C++ epoll | 300 | 10718 | 5 | 2659 | 28 |
| C++ epoll | 360 | 114743 | 16 | 110952 | 22 |
| Tokio | 120 | 7 | 0 | 3 | 12 |
| Tokio | 180 | 164 | 1 | 7 | 9 |
| Tokio | 240 | 602 | 2 | 6 | 20 |
| Tokio | 300 | 5739 | 6 | 260 | 26 |
| Tokio | 360 | 125498 | 16 | 125498 | 20 |
| libuv | 120 | 420 | 1 | 4 | 12 |
| libuv | 180 | 163 | 1 | 7 | 24 |
| libuv | 240 | 10106 | 3 | 6 | 21 |
| libuv | 300 | 20024 | 11 | 6797 | 25 |
| libuv | 360 | 126975 | 16 | 101488 | 23 |
| Netty | 120 | 53 | 0 | 5 | 20 |
| Netty | 180 | 7520 | 3 | 27 | 21 |
| Netty | 240 | 78629 | 16 | 56284 | 24 |
| Netty | 300 | 215178 | 16 | 215178 | 25 |
| Netty | 360 | 481930 | 16 | 481930 | 24 |
| Kestrel | 120 | 2026 | 7 | 252 | 22 |
| Kestrel | 180 | 99254 | 16 | 99254 | 25 |
| Kestrel | 240 | 352312 | 16 | 352312 | 20 |
| Kestrel | 300 | 619040 | 16 | 619040 | 24 |
| Kestrel | 360 | 805612 | 16 | 805612 | 26 |

## Controls at 300K/s

Cold uses the original unpaced warm-up. Paced exercises the measured path during the last 125 ms. Plain uses the same paced warm-up with timeline collection compiled out. First delay is the largest initial dispatch delay across senders, including waiting for the first group.

| Server | Client | First delay µs | Verified k/s | Dispatch p99 µs | Scheduled p99 µs | Client cores | Server µs/update | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | cold | 1134.1 | 299.559 | 54350 | 54429 | 1.90 | 4.30 | 0/3 |
| Rill | paced | 582.8 | 298.624 | 53558 | 53638 | 1.90 | 4.03 | 0/3 |
| Rill | plain | — | 299.862 | 70644 | 70725 | 1.88 | 4.12 | 0/3 |
| C++ epoll | cold | 1030.8 | 299.659 | 147600 | 147700 | 1.95 | 4.06 | 0/3 |
| C++ epoll | paced | 560.3 | 299.327 | 43231 | 43314 | 1.90 | 4.03 | 0/3 |
| C++ epoll | plain | — | 299.158 | 101200 | 101300 | 1.90 | 4.16 | 0/3 |
| Tokio | cold | 1133.1 | 299.903 | 22504 | 22592 | 1.80 | 5.24 | 0/3 |
| Tokio | paced | 516.3 | 299.928 | 19566 | 19651 | 1.83 | 5.28 | 0/3 |
| Tokio | plain | — | 298.438 | 54675 | 54759 | 1.72 | 5.56 | 0/3 |
| libuv | cold | 2010.7 | 299.991 | 32126 | 32208 | 1.85 | 4.83 | 0/3 |
| libuv | paced | 789.2 | 298.294 | 76314 | 76393 | 1.80 | 4.96 | 0/3 |
| libuv | plain | — | 299.993 | 23537 | 23616 | 1.85 | 4.87 | 0/3 |
| Netty | cold | 1554.0 | 246.100 | 883900 | 884000 | 1.37 | 6.74 | 0/3 |
| Netty | paced | 750.2 | 246.200 | 884200 | 884300 | 1.43 | 6.77 | 0/3 |
| Netty | plain | — | 247.102 | 817000 | 817100 | 1.39 | 6.53 | 0/3 |
| Kestrel | cold | 1797.4 | 143.675 | 4298600 | 4298700 | 1.23 | 12.53 | 0/3 |
| Kestrel | paced | 780.6 | 145.233 | 4120600 | 4120700 | 1.23 | 12.29 | 0/3 |
| Kestrel | plain | — | 151.871 | 3665800 | 3665900 | 1.21 | 11.77 | 0/3 |
