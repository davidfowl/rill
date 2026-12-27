# How the WebSocket client handles a slow reply

Three fresh processes per row with two seconds of warm-up and four seconds of measurement. Two pinned senders and two server workers use disjoint CPU sets. Every trial verifies state and four idle expirations among 4,096 sockets. Reported rates and percentiles are medians.

## Saturation, uninstrumented

| Server | Verified k/s | Client cores | Server cores | Server µs/update | Send p99 µs | Progress | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 398.85 | 1.92 | 1.43 | 3.72 | 223 | 94.5% | 3/3 |

A pass requires over 300K updates/s with less than 4.5 µs server CPU per update and under 500 µs p99 from dispatch to verification together. Progress divides the least active session’s update count by the busiest one’s.

## Paced arrivals, uninstrumented

Short keeps 16 slots, wide keeps 64 and elastic starts with 16 and can grow to 64. Each sender claims groups of eight from a shared schedule. Verified k/s counts only responses checked before the cutoff. CPU and latency include catch-up and the final drain. Dispatch p99 measures delay before encoding. Send p99 covers encoding through verification. Scheduled p99 covers both. The last column counts trials with scheduled p99 below 500 µs.

### 300K/s

| Server | FIFO | Verified k/s | Client cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Range µs | Late at dispatch | Late at verification | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | short | 299.979 | 1.85 | 4.22 | 98.6% | 42706 | 185 | 42788 | 34422–81759 | 40.592% | 41.037% | 0/3 |
| Rill | wide | 299.969 | 1.99 | 3.86 | 98.0% | 18149 | 628 | 18554 | 15384–24562 | 17.010% | 28.354% | 0/3 |
| Rill | elastic | 299.991 | 1.98 | 4.02 | 96.3% | 33781 | 316 | 34108 | 27211–43432 | 29.450% | 30.232% | 0/3 |

### 360K/s

| Server | FIFO | Verified k/s | Client cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Range µs | Late at dispatch | Late at verification | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | reserve-short | 358.270 | 1.87 | 3.85 | 96.6% | 55661 | 171 | 55731 | 43641–91073 | 58.193% | 58.572% | 0/3 |
| Rill | reserve-wide | 357.241 | 1.96 | 3.84 | 97.8% | 46905 | 631 | 47242 | 44652–106400 | 53.438% | 57.099% | 0/3 |
| Rill | reserve-elastic | 358.066 | 1.95 | 3.90 | 98.3% | 43497 | 438 | 43570 | 31501–112800 | 61.083% | 61.753% | 0/3 |

### Elastic FIFO at 300K/s

The client attempts one nonblocking read per head. A partial reply stays at the head. A forced drain makes room for the next group after a probe finds an incomplete reply at the cap. Counts below are medians per 1.2 million arrivals.

| Server | Verified by probe | Incomplete probes | Forced drains |
| --- | ---: | ---: | ---: |
| Rill | 1198405 | 9863 | 406 |

## Diagnostic runs at 300K/s

The traced client samples Linux thread counters. These trials are separate from the comparisons above.

| Server | FIFO | Verified k/s | Client cores | Server µs/update | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Range µs | Late at dispatch | Late at verification | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | trace-short | 299.991 | 1.91 | 4.05 | 96.6% | 18048 | 188 | 18136 | 17856–31879 | 42.955% | 44.197% | 0/3 |
| Rill | trace-wide | 299.945 | 1.98 | 3.98 | 99.3% | 23849 | 696 | 24242 | 23766–41668 | 30.359% | 41.340% | 0/3 |
| Rill | trace-elastic | 299.990 | 1.96 | 4.00 | 95.7% | 18939 | 505 | 19073 | 8925–44294 | 20.621% | 21.220% | 0/3 |

### Where did a run of late sends start?

Totals across all three diagnostic trials and both senders. The phase with the longest gap of at least 500 µs since the preceding dispatch labels each run of late sends. Accumulated covers runs without a single gap that long. Longest counts consecutive missed dispatch deadlines on one sender.

| FIFO | Phase | Runs | Late sends | Longest |
| --- | ---: | ---: | ---: | ---: |
| short | Start | 2 | 4835 | 2853 |
| short | Pace | 5 | 36693 | 17735 |
| short | Send | 44 | 380842 | 60364 |
| short | Verify | 60 | 359658 | 63866 |
| short | Other | 5 | 3857 | 3836 |
| short | Accumulated | 716 | 580791 | 31166 |
| wide | Start | 2 | 7936 | 5994 |
| wide | Pace | 6 | 45965 | 30539 |
| wide | Send | 46 | 230595 | 30092 |
| wide | Verify | 56 | 280555 | 75990 |
| wide | Other | 7 | 41766 | 29979 |
| wide | Accumulated | 463 | 505700 | 79175 |
| elastic | Start | 2 | 57423 | 56017 |
| elastic | Pace | 5 | 52053 | 44964 |
| elastic | Send | 56 | 296894 | 65481 |
| elastic | Verify | 60 | 296770 | 28452 |
| elastic | Other | 8 | 42590 | 30478 |
| elastic | Accumulated | 310 | 423013 | 43811 |

### Thread counters around long intervals

Totals across both senders and three trials. Each gap is a phase lasting at least 500 µs. Counter samples also include adjacent work and the cost of taking samples. CPU and runnable time can overlap in accounting and do not partition the interval exactly. The final two columns count brackets with at least one switch of that kind. The categories can overlap.

| FIFO | Phase | Gaps | Gap ms | Bracket ms | Thread CPU ms | Runnable ms | Voluntary | Involuntary |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| short | Pace | 6 | 6.36 | 6.50 | 5.04 | 0.00 | 3 | 0 |
| short | Send | 135 | 178.06 | 185.20 | 179.27 | 5.46 | 6 | 14 |
| short | Verify | 217 | 298.77 | 310.60 | 46.45 | 27.70 | 202 | 3 |
| short | Other | 36 | 73.89 | 74.25 | 3.66 | 69.17 | 0 | 31 |
| wide | Pace | 7 | 8.35 | 8.80 | 5.51 | 2.13 | 4 | 1 |
| wide | Send | 113 | 126.31 | 134.59 | 119.54 | 14.20 | 0 | 14 |
| wide | Verify | 117 | 166.37 | 173.20 | 27.12 | 2.99 | 103 | 0 |
| wide | Other | 55 | 109.42 | 109.73 | 2.70 | 101.71 | 0 | 48 |
| elastic | Pace | 5 | 3.71 | 3.77 | 2.93 | 0.00 | 4 | 0 |
| elastic | Send | 141 | 203.57 | 214.38 | 197.97 | 14.61 | 1 | 15 |
| elastic | Verify | 164 | 266.16 | 275.10 | 23.71 | 7.29 | 158 | 2 |
| elastic | Other | 45 | 89.81 | 90.12 | 6.28 | 81.55 | 0 | 38 |
