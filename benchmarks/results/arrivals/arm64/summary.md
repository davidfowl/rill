# Pacing verified WebSocket updates

Three fresh processes per row, two seconds of warm-up and four seconds of measurement. Two pinned senders and two server workers have disjoint two-CPU masks. Each sender can have up to 16 updates outstanding. Four of 4,096 sessions expire. Every surviving session must make progress.

Each cell is a median unless marked as a range or count. Progress is the least active session’s update count divided by the most active session’s count. Client CPU includes waiting on the arrival clock. Server CPU includes all process threads.

## Saturation

Passes require over 300K verified updates/s, under 4.5 µs server CPU per update and dispatch-to-verification p99 below 500 µs together.

| Server | Verified k/s | Range | Client cores | Server cores | Server µs | Send p99 µs | Progress | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 441.18 | 400.67–442.88 | 1.83 | 1.90 | 4.34 | 106 | 98.8% | 2/3 |
| C++ epoll | 467.87 | 429.45–474.57 | 1.92 | 1.91 | 4.15 | 95 | 97.8% | 3/3 |
| Tokio | 357.14 | 343.01–369.03 | 1.63 | 1.82 | 5.10 | 117 | 99.4% | 0/3 |
| libuv | 427.43 | 380.44–444.76 | 1.79 | 1.90 | 4.47 | 110 | 98.6% | 2/3 |
| Netty | 330.25 | 320.21–344.66 | 1.51 | 1.89 | 5.65 | 188 | 99.1% | 0/3 |
| Kestrel | 207.70 | 204.88–215.13 | 1.18 | 1.98 | 9.57 | 276 | 99.1% | 0/3 |

## Scheduled arrivals

Verified k/s counts checked replies before the four-second cutoff. CPU and latency include the final drain. Dispatch p99 covers time from scheduled arrival to the start of encoding. Send p99 covers encoding through verification. Scheduled p99 includes both. The last column counts runs under 500 µs from scheduled arrival.

Fixed and pooled send one at a time. Batch and pooled-batch refill eight positions together when the last request in that group is due. Fixed and batch assign every other arrival to each sender. Pooled modes assign the next arrival or group to whichever sender claims it. Reserve repeats pooled-batch at 20% higher load.

### fixed at 300K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 299.993 | 1.99 | 1.49 | 4.98 | 99.7% | 11205 | 134 | 11311 | 3004–49885 | 3.910% | 4.011% | 0/3 |
| C++ epoll | 299.992 | 1.99 | 1.44 | 4.79 | 99.7% | 1675 | 108 | 1782 | 574–2216 | 1.442% | 1.585% | 0/3 |
| Tokio | 299.993 | 1.99 | 1.75 | 5.84 | 99.7% | 660 | 106 | 766 | 672–1401 | 1.162% | 1.319% | 0/3 |
| libuv | 299.992 | 2.00 | 1.47 | 4.89 | 99.7% | 341 | 106 | 445 | 137–1953 | 0.824% | 0.938% | 2/3 |
| Netty | 299.993 | 1.85 | 1.74 | 5.82 | 99.7% | 19890 | 179 | 19997 | 12974–33529 | 31.229% | 31.710% | 0/3 |
| Kestrel | 213.631 | 1.19 | 1.99 | 9.28 | 99.7% | 1577800 | 249 | 1578000 | 1526900–1768700 | 99.994% | 100.000% | 0/3 |

### batch at 300K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 299.991 | 1.99 | 1.34 | 4.47 | 99.7% | 1213 | 86 | 1297 | 705–2069 | 1.387% | 1.453% | 0/3 |
| C++ epoll | 299.991 | 1.99 | 1.28 | 4.26 | 99.7% | 1032 | 86 | 1115 | 495–1538 | 1.347% | 1.439% | 1/3 |
| Tokio | 299.906 | 1.99 | 1.61 | 5.38 | 99.7% | 1110 | 85 | 1189 | 646–4216 | 1.376% | 1.456% | 0/3 |
| libuv | 299.991 | 1.98 | 1.38 | 4.60 | 99.7% | 2243 | 92 | 2326 | 786–94781 | 2.772% | 2.950% | 0/3 |
| Netty | 299.991 | 1.83 | 1.63 | 5.43 | 99.7% | 23319 | 132 | 23400 | 16631–30097 | 22.609% | 22.915% | 0/3 |
| Kestrel | 211.611 | 1.14 | 1.99 | 9.47 | 99.7% | 1700700 | 210 | 1700800 | 1550500–1930100 | 100.000% | 100.000% | 0/3 |

### pooled at 300K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 299.993 | 1.99 | 1.45 | 4.85 | 99.3% | 544 | 111 | 644 | 281–1486 | 1.097% | 1.301% | 1/3 |
| C++ epoll | 299.992 | 1.99 | 1.38 | 4.60 | 99.3% | 258 | 109 | 360 | 247–1973 | 0.591% | 0.753% | 2/3 |
| Tokio | 299.993 | 1.99 | 1.75 | 5.84 | 99.0% | 298 | 108 | 396 | 343–731 | 0.623% | 0.778% | 2/3 |
| libuv | 299.993 | 1.99 | 1.50 | 5.01 | 99.0% | 411 | 109 | 508 | 352–541 | 0.752% | 1.025% | 1/3 |
| Netty | 299.993 | 1.89 | 1.72 | 5.75 | 99.0% | 16399 | 179 | 16507 | 15326–44624 | 24.005% | 24.531% | 0/3 |
| Kestrel | 211.507 | 1.21 | 1.99 | 9.46 | 98.6% | 1705700 | 269 | 1705900 | 1589600–1761700 | 99.999% | 100.000% | 0/3 |

### pooled-batch at 300K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 299.993 | 1.99 | 1.47 | 4.89 | 99.0% | 592 | 93 | 668 | 308–990 | 1.211% | 1.385% | 1/3 |
| C++ epoll | 299.993 | 1.99 | 1.44 | 4.80 | 99.3% | 411 | 93 | 490 | 440–1559 | 0.892% | 0.989% | 2/3 |
| Tokio | 299.993 | 1.99 | 1.74 | 5.79 | 98.6% | 559 | 87 | 632 | 490–1381 | 1.231% | 1.472% | 1/3 |
| libuv | 299.993 | 1.99 | 1.47 | 4.89 | 99.0% | 1034 | 93 | 1108 | 288–2711 | 1.599% | 1.730% | 1/3 |
| Netty | 299.993 | 1.80 | 1.76 | 5.87 | 98.6% | 18373 | 134 | 18453 | 17142–105200 | 31.977% | 32.317% | 0/3 |
| Kestrel | 207.041 | 1.20 | 1.99 | 9.52 | 99.0% | 1731700 | 215 | 1731800 | 1656600–1842800 | 100.000% | 100.000% | 0/3 |

### reserve at 360K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 359.992 | 1.98 | 1.66 | 4.62 | 99.4% | 3164 | 81 | 3233 | 1781–5492 | 4.871% | 5.071% | 0/3 |
| C++ epoll | 359.992 | 1.99 | 1.59 | 4.42 | 99.4% | 952 | 79 | 1014 | 603–2883 | 1.584% | 1.646% | 0/3 |
| Tokio | 341.712 | 1.60 | 1.80 | 5.26 | 98.6% | 208200 | 101 | 208200 | 3617–253200 | 100.000% | 100.000% | 0/3 |
| libuv | 359.992 | 1.99 | 1.74 | 4.83 | 99.2% | 3059 | 81 | 3122 | 1219–3763 | 2.446% | 2.755% | 0/3 |
| Netty | 325.759 | 1.51 | 1.86 | 5.69 | 99.4% | 399800 | 141 | 399900 | 271400–440400 | 100.000% | 100.000% | 0/3 |
| Kestrel | 209.781 | 1.23 | 1.99 | 9.42 | 99.4% | 2783400 | 203 | 2783500 | 2682300–2833900 | 100.000% | 100.000% | 0/3 |
