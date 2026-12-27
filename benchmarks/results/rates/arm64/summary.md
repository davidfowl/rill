# Delivery under a scheduled WebSocket load

Two pinned senders and two server workers use disjoint CPU pairs with SCHED_OTHER. Each sender has 16 FIFO slots and claims groups of eight arrivals after the initial fill. Sockets are globally shuffled.

Each number is the median of three fresh processes, except pass counts. Warm-up takes two nominal seconds with the last 125 ms paced. Measurements cover four seconds plus the drain. Verified k/s counts replies checked by four seconds. Four of 4,096 sessions must expire. Progress compares the least and most active sessions.

## Rate sweep

Dispatch p99 measures the delay before encoding. Send p99 includes encoding through verification. Scheduled p99 includes both. Passes count trials with scheduled p99 below 500 µs.

| Server | Offer k/s | Verified k/s | Client cores | Server cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Late by 500 µs | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 120 | 119.996 | 2.00 | 0.59 | 4.94 | 98.3% | 58 | 169 | 228 | 0.115% | 3/3 |
| Rill | 180 | 179.996 | 1.99 | 0.90 | 4.99 | 98.9% | 41 | 130 | 171 | 0.347% | 3/3 |
| Rill | 240 | 239.994 | 1.99 | 1.16 | 4.82 | 98.7% | 65 | 102 | 143 | 0.371% | 3/3 |
| Rill | 300 | 299.993 | 1.99 | 1.39 | 4.64 | 99.0% | 409 | 90 | 485 | 0.982% | 2/3 |
| Rill | 360 | 359.992 | 1.99 | 1.61 | 4.47 | 99.2% | 1008 | 75 | 1078 | 1.772% | 0/3 |
| C++ epoll | 120 | 119.995 | 2.00 | 0.62 | 5.15 | 98.3% | 58 | 176 | 235 | 0.154% | 3/3 |
| C++ epoll | 180 | 179.996 | 2.00 | 0.90 | 5.03 | 98.9% | 42 | 132 | 172 | 0.113% | 3/3 |
| C++ epoll | 240 | 239.994 | 1.99 | 1.14 | 4.77 | 98.7% | 1009 | 109 | 1129 | 1.760% | 1/3 |
| C++ epoll | 300 | 299.993 | 1.99 | 1.34 | 4.47 | 99.0% | 90 | 86 | 159 | 0.373% | 2/3 |
| C++ epoll | 360 | 359.992 | 1.99 | 1.55 | 4.30 | 99.4% | 515 | 75 | 582 | 1.162% | 1/3 |
| Tokio | 120 | 119.997 | 2.00 | 0.76 | 6.38 | 98.3% | 58 | 169 | 227 | 0.052% | 3/3 |
| Tokio | 180 | 179.996 | 2.00 | 1.14 | 6.33 | 98.9% | 40 | 125 | 165 | 0.100% | 3/3 |
| Tokio | 240 | 239.994 | 2.00 | 1.41 | 5.88 | 98.7% | 31 | 93 | 123 | 0.028% | 3/3 |
| Tokio | 300 | 299.993 | 1.99 | 1.68 | 5.60 | 99.3% | 286 | 86 | 372 | 0.832% | 2/3 |
| Tokio | 360 | 359.992 | 1.96 | 1.80 | 5.01 | 99.2% | 1629 | 80 | 1700 | 3.434% | 0/3 |
| libuv | 120 | 119.995 | 2.00 | 0.67 | 5.56 | 98.3% | 58 | 177 | 236 | 0.178% | 3/3 |
| libuv | 180 | 179.996 | 1.99 | 0.95 | 5.29 | 98.9% | 59 | 131 | 192 | 0.492% | 3/3 |
| libuv | 240 | 239.994 | 1.99 | 1.20 | 5.01 | 98.7% | 156 | 105 | 238 | 0.415% | 3/3 |
| libuv | 300 | 299.993 | 1.99 | 1.39 | 4.64 | 99.0% | 132 | 87 | 205 | 0.342% | 3/3 |
| libuv | 360 | 359.992 | 1.99 | 1.62 | 4.50 | 98.9% | 1228 | 76 | 1293 | 1.995% | 0/3 |
| Netty | 120 | 119.996 | 1.98 | 0.79 | 6.56 | 98.3% | 395 | 175 | 634 | 1.198% | 1/3 |
| Netty | 180 | 179.994 | 1.93 | 1.12 | 6.22 | 98.9% | 2065 | 163 | 2204 | 5.120% | 0/3 |
| Netty | 240 | 239.994 | 1.90 | 1.44 | 6.02 | 98.7% | 6473 | 157 | 6579 | 10.100% | 0/3 |
| Netty | 300 | 299.993 | 1.83 | 1.64 | 5.47 | 99.0% | 12434 | 148 | 12518 | 18.351% | 0/3 |
| Netty | 360 | 329.873 | 1.36 | 1.84 | 5.58 | 99.4% | 352100 | 135 | 352200 | 99.939% | 0/3 |
| Kestrel | 120 | 119.996 | 1.98 | 1.84 | 15.35 | 97.5% | 162 | 172 | 418 | 0.825% | 3/3 |
| Kestrel | 180 | 179.995 | 1.88 | 1.99 | 11.06 | 97.8% | 3492 | 207 | 3651 | 4.663% | 0/3 |
| Kestrel | 240 | 222.555 | 1.08 | 1.99 | 8.98 | 98.7% | 317300 | 194 | 317400 | 99.970% | 0/3 |
| Kestrel | 300 | 223.425 | 1.04 | 1.99 | 8.89 | 99.0% | 1338500 | 194 | 1338600 | 99.986% | 0/3 |
| Kestrel | 360 | 224.394 | 1.04 | 2.00 | 8.86 | 98.9% | 2366600 | 189 | 2366700 | 99.990% | 0/3 |

## Backlog snapshots

Each of 16 quarter-second boundaries counts arrivals due before that instant. Waiting means due but encoding has not started. Peak is the maximum of those samples. Busy counts samples with at least 500 µs of arrivals waiting at the offered rate. Final waiting and in flight are measured at four seconds. In flight counts dispatched updates still awaiting verification. The sampled peak can miss shorter stalls.

| Server | Offer k/s | Peak waiting | Busy / 16 | Final waiting | Final in flight |
| --- | ---: | ---: | ---: | ---: | ---: |
| Rill | 120 | 6 | 0 | 3 | 10 |
| Rill | 180 | 7 | 0 | 6 | 10 |
| Rill | 240 | 7 | 0 | 5 | 21 |
| Rill | 300 | 50 | 0 | 6 | 23 |
| Rill | 360 | 8 | 0 | 7 | 25 |
| C++ epoll | 120 | 6 | 0 | 2 | 16 |
| C++ epoll | 180 | 7 | 0 | 7 | 9 |
| C++ epoll | 240 | 500 | 1 | 4 | 22 |
| C++ epoll | 300 | 8 | 0 | 6 | 23 |
| C++ epoll | 360 | 8 | 0 | 7 | 25 |
| Tokio | 120 | 6 | 0 | 3 | 10 |
| Tokio | 180 | 7 | 0 | 7 | 9 |
| Tokio | 240 | 7 | 0 | 4 | 22 |
| Tokio | 300 | 99 | 0 | 5 | 24 |
| Tokio | 360 | 134 | 0 | 7 | 24 |
| libuv | 120 | 6 | 0 | 1 | 17 |
| libuv | 180 | 7 | 0 | 6 | 9 |
| libuv | 240 | 7 | 0 | 5 | 21 |
| libuv | 300 | 7 | 0 | 6 | 23 |
| libuv | 360 | 8 | 0 | 6 | 25 |
| Netty | 120 | 6 | 0 | 3 | 11 |
| Netty | 180 | 168 | 1 | 5 | 16 |
| Netty | 240 | 549 | 2 | 4 | 22 |
| Netty | 300 | 697 | 1 | 5 | 24 |
| Netty | 360 | 120489 | 16 | 120489 | 24 |
| Kestrel | 120 | 412 | 1 | 4 | 12 |
| Kestrel | 180 | 983 | 1 | 6 | 16 |
| Kestrel | 240 | 69750 | 16 | 69750 | 28 |
| Kestrel | 300 | 306273 | 16 | 306273 | 25 |
| Kestrel | 360 | 542399 | 16 | 542399 | 24 |

## Controls at 300K/s

Cold uses the original unpaced warm-up. Paced exercises the measured path during the last 125 ms. Plain uses the same paced warm-up with timeline collection compiled out. First delay is the largest initial dispatch delay across senders, including waiting for the first group.

| Server | Client | First delay µs | Verified k/s | Dispatch p99 µs | Scheduled p99 µs | Client cores | Server µs/update | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | cold | 646.0 | 299.993 | 326 | 397 | 1.99 | 4.64 | 3/3 |
| Rill | paced | 262.9 | 299.993 | 409 | 485 | 1.99 | 4.64 | 2/3 |
| Rill | plain | — | 299.993 | 394 | 471 | 1.99 | 4.72 | 2/3 |
| C++ epoll | cold | 648.0 | 299.993 | 301 | 374 | 1.99 | 4.46 | 3/3 |
| C++ epoll | paced | 180.5 | 299.993 | 90 | 159 | 1.99 | 4.47 | 2/3 |
| C++ epoll | plain | — | 299.993 | 96 | 170 | 1.99 | 4.55 | 3/3 |
| Tokio | cold | 615.9 | 299.993 | 187 | 265 | 1.99 | 5.59 | 3/3 |
| Tokio | paced | 243.3 | 299.993 | 286 | 372 | 1.99 | 5.60 | 2/3 |
| Tokio | plain | — | 299.993 | 269 | 353 | 1.99 | 5.67 | 2/3 |
| libuv | cold | 613.6 | 299.993 | 483 | 556 | 1.99 | 4.63 | 1/3 |
| libuv | paced | 220.5 | 299.993 | 132 | 205 | 1.99 | 4.64 | 3/3 |
| libuv | plain | — | 299.993 | 280 | 354 | 1.99 | 4.86 | 2/3 |
| Netty | cold | 660.2 | 299.993 | 16991 | 17076 | 1.82 | 5.47 | 0/3 |
| Netty | paced | 52.4 | 299.993 | 12434 | 12518 | 1.83 | 5.47 | 0/3 |
| Netty | plain | — | 299.993 | 17939 | 18020 | 1.85 | 5.63 | 0/3 |
| Kestrel | cold | 647.8 | 221.899 | 1373200 | 1373300 | 1.03 | 8.92 | 0/3 |
| Kestrel | paced | 309.7 | 223.425 | 1338500 | 1338600 | 1.04 | 8.89 | 0/3 |
| Kestrel | plain | — | 217.784 | 1485500 | 1485600 | 1.13 | 9.13 | 0/3 |
