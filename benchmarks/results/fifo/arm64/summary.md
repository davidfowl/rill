# How the WebSocket client handles a slow reply

Three fresh processes per row with two seconds of warm-up and four seconds of measurement. Two pinned senders and two server workers use disjoint CPU sets. Every trial verifies state and four idle expirations among 4,096 sockets. Reported rates and percentiles are medians.

## Saturation, uninstrumented

| Server | Verified k/s | Client cores | Server cores | Server µs/update | Send p99 µs | Progress | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 229.56 | 1.99 | 1.61 | 7.06 | 171 | 98.2% | 0/3 |
| C++ epoll | 221.49 | 1.99 | 1.53 | 6.97 | 174 | 98.1% | 0/3 |
| Tokio | 244.41 | 1.94 | 1.77 | 7.29 | 171 | 98.8% | 0/3 |
| libuv | 230.27 | 1.99 | 1.61 | 7.06 | 189 | 97.4% | 0/3 |
| Netty | 160.54 | 1.44 | 1.88 | 11.72 | 416 | 98.7% | 0/3 |
| Kestrel | 120.59 | 1.31 | 1.97 | 16.40 | 507 | 98.3% | 0/3 |

A pass requires over 300K updates/s with less than 4.5 µs server CPU per update and under 500 µs p99 from dispatch to verification together. Progress divides the least active session’s update count by the busiest one’s.

## Paced arrivals, uninstrumented

Short keeps 16 slots, wide keeps 64 and elastic starts with 16 and can grow to 64. Each sender claims groups of eight from a shared schedule. Verified k/s counts only responses checked before the cutoff. CPU and latency include catch-up and the final drain. Dispatch p99 measures delay before encoding. Send p99 covers encoding through verification. Scheduled p99 covers both. The last column counts trials with scheduled p99 below 500 µs.

### 300K/s

| Server | FIFO | Verified k/s | Client cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Range µs | Late at dispatch | Late at verification | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | short | 249.764 | 1.99 | 6.77 | 97.3% | 783800 | 148 | 783900 | 454900–1064000 | 100.000% | 100.000% | 0/3 |
| Rill | wide | 239.276 | 1.99 | 6.97 | 98.0% | 973100 | 690 | 973600 | 950100–1161400 | 100.000% | 100.000% | 0/3 |
| Rill | elastic | 250.613 | 1.99 | 6.80 | 98.6% | 796000 | 163 | 796100 | 116100–969500 | 100.000% | 100.000% | 0/3 |
| C++ epoll | short | 238.739 | 1.99 | 6.67 | 97.6% | 1040400 | 146 | 1040500 | 752000–1124600 | 100.000% | 100.000% | 0/3 |
| C++ epoll | wide | 243.386 | 1.99 | 6.73 | 97.6% | 911500 | 635 | 912000 | 498900–1314100 | 100.000% | 100.000% | 0/3 |
| C++ epoll | elastic | 250.337 | 1.99 | 6.53 | 98.6% | 775800 | 161 | 775900 | 650200–933400 | 100.000% | 100.000% | 0/3 |
| Tokio | short | 234.327 | 1.87 | 7.57 | 98.3% | 1091400 | 155 | 1091500 | 1008700–1367600 | 100.000% | 100.000% | 0/3 |
| Tokio | wide | 275.339 | 1.99 | 6.61 | 97.6% | 357400 | 560 | 357900 | 186100–635100 | 100.000% | 100.000% | 0/3 |
| Tokio | elastic | 272.476 | 1.99 | 6.60 | 99.0% | 392900 | 340 | 393100 | 244900–397800 | 100.000% | 100.000% | 0/3 |
| libuv | short | 252.411 | 1.98 | 6.87 | 99.0% | 736000 | 141 | 736100 | 681000–1205200 | 100.000% | 100.000% | 0/3 |
| libuv | wide | 238.928 | 1.99 | 7.02 | 96.3% | 1002200 | 721 | 1002700 | 652000–1271100 | 100.000% | 100.000% | 0/3 |
| libuv | elastic | 242.003 | 1.99 | 6.88 | 98.3% | 923800 | 177 | 923900 | 702000–1164100 | 100.000% | 100.000% | 0/3 |
| Netty | short | 151.360 | 1.47 | 11.82 | 98.3% | 3661400 | 293 | 3661600 | 3635800–3930400 | 100.000% | 100.000% | 0/3 |
| Netty | wide | 162.174 | 1.63 | 11.60 | 99.0% | 3150200 | 1451 | 3150800 | 3017000–3412900 | 100.000% | 100.000% | 0/3 |
| Netty | elastic | 165.839 | 1.50 | 11.34 | 99.0% | 3091600 | 1362 | 3092300 | 2981500–3328400 | 100.000% | 100.000% | 0/3 |
| Kestrel | short | 112.707 | 1.25 | 17.11 | 98.3% | 6325200 | 447 | 6325400 | 5775900–6585100 | 100.000% | 100.000% | 0/3 |
| Kestrel | wide | 128.950 | 1.34 | 15.20 | 99.3% | 5159000 | 2166 | 5160000 | 5039400–5652500 | 100.000% | 100.000% | 0/3 |
| Kestrel | elastic | 130.091 | 1.23 | 15.13 | 99.3% | 5132600 | 1758 | 5133600 | 5099000–5485900 | 100.000% | 100.000% | 0/3 |

### 360K/s

| Server | FIFO | Verified k/s | Client cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Range µs | Late at dispatch | Late at verification | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | reserve-short | 243.680 | 1.98 | 6.81 | 96.6% | 1911600 | 146 | 1911700 | 1217600–2106100 | 100.000% | 100.000% | 0/3 |
| Rill | reserve-wide | 252.333 | 1.99 | 6.97 | 98.3% | 1670700 | 614 | 1671200 | 1574100–1927700 | 100.000% | 100.000% | 0/3 |
| Rill | reserve-elastic | 255.526 | 1.99 | 6.88 | 96.6% | 1575800 | 225 | 1575900 | 1532300–1955100 | 100.000% | 100.000% | 0/3 |

### Elastic FIFO at 300K/s

The client attempts one nonblocking read per head. A partial reply stays at the head. A forced drain makes room for the next group after a probe finds an incomplete reply at the cap. Counts below are medians per 1.2 million arrivals.

| Server | Verified by probe | Incomplete probes | Forced drains |
| --- | ---: | ---: | ---: |
| Rill | 1199378 | 2067 | 115 |
| C++ epoll | 1199186 | 1774 | 142 |
| Tokio | 1198505 | 144092 | 388 |
| libuv | 1199142 | 1915 | 158 |
| Netty | 858082 | 149627 | 81899 |
| Kestrel | 691511 | 149430 | 101753 |

## Diagnostic runs at 300K/s

The traced client samples Linux thread counters. These trials are separate from the comparisons above.

| Server | FIFO | Verified k/s | Client cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Range µs | Late at dispatch | Late at verification | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | trace-short | 234.329 | 1.99 | 7.00 | 99.0% | 1094500 | 161 | 1094500 | 955800–1666000 | 100.000% | 100.000% | 0/3 |
| Rill | trace-wide | 228.547 | 1.99 | 7.22 | 96.3% | 1219600 | 710 | 1220200 | 942700–1581800 | 100.000% | 100.000% | 0/3 |
| Rill | trace-elastic | 225.458 | 1.99 | 7.27 | 99.0% | 1293100 | 165 | 1293200 | 1136000–1302900 | 100.000% | 100.000% | 0/3 |

### Where did a run of late sends start?

Totals across all three diagnostic trials and both senders. The phase with the longest gap of at least 500 µs since the preceding dispatch labels each run of late sends. Accumulated covers runs without a single gap that long. Longest counts consecutive missed dispatch deadlines on one sender.

| FIFO | Phase | Runs | Late sends | Longest |
| --- | ---: | ---: | ---: | ---: |
| short | Start | 0 | 0 | 0 |
| short | Pace | 6 | 3600000 | 607531 |
| short | Send | 0 | 0 | 0 |
| short | Verify | 0 | 0 | 0 |
| short | Other | 0 | 0 | 0 |
| short | Accumulated | 0 | 0 | 0 |
| wide | Start | 0 | 0 | 0 |
| wide | Pace | 6 | 3600000 | 611115 |
| wide | Send | 0 | 0 | 0 |
| wide | Verify | 0 | 0 | 0 |
| wide | Other | 0 | 0 | 0 |
| wide | Accumulated | 0 | 0 | 0 |
| elastic | Start | 0 | 0 | 0 |
| elastic | Pace | 6 | 3600000 | 603921 |
| elastic | Send | 0 | 0 | 0 |
| elastic | Verify | 0 | 0 | 0 |
| elastic | Other | 0 | 0 | 0 |
| elastic | Accumulated | 0 | 0 | 0 |

### Thread counters around long intervals

Totals across both senders and three trials. Each gap is a phase lasting at least 500 µs. Counter samples also include adjacent work and the cost of taking samples. CPU and runnable time can overlap in accounting and do not partition the interval exactly. The final two columns count brackets with at least one switch of that kind. The categories can overlap.

| FIFO | Phase | Gaps | Gap ms | Bracket ms | Thread CPU ms | Runnable ms | Voluntary | Involuntary |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| short | Pace | 6 | 4.03 | 4.07 | 2.19 | 0.22 | 4 | 0 |
| short | Send | 11 | 19.21 | 19.89 | 1.03 | 18.60 | 2 | 9 |
| short | Verify | 80 | 88.43 | 92.86 | 5.81 | 5.19 | 77 | 3 |
| short | Other | 44 | 77.23 | 77.84 | 0.99 | 76.70 | 0 | 44 |
| wide | Pace | 6 | 4.72 | 4.80 | 2.25 | 0.81 | 6 | 0 |
| wide | Send | 14 | 16.44 | 17.20 | 1.16 | 16.00 | 0 | 14 |
| wide | Verify | 21 | 23.15 | 24.37 | 1.41 | 3.04 | 20 | 1 |
| wide | Other | 51 | 88.47 | 89.29 | 1.35 | 87.80 | 0 | 51 |
| elastic | Pace | 7 | 6.80 | 6.86 | 2.22 | 3.30 | 5 | 1 |
| elastic | Send | 11 | 15.03 | 15.52 | 0.79 | 14.69 | 0 | 11 |
| elastic | Verify | 31 | 29.56 | 31.34 | 2.00 | 7.58 | 28 | 3 |
| elastic | Other | 49 | 81.31 | 81.98 | 1.18 | 80.67 | 0 | 49 |
