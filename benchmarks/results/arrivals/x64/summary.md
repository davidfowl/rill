# Pacing verified WebSocket updates

Three fresh processes per row, two seconds of warm-up and four seconds of measurement. Two pinned senders and two server workers have disjoint two-CPU masks. Each sender can have up to 16 updates outstanding. Four of 4,096 sessions expire. Every surviving session must make progress.

Each cell is a median unless marked as a range or count. Progress is the least active session’s update count divided by the most active session’s count. Client CPU includes waiting on the arrival clock. Server CPU includes all process threads.

## Saturation

Passes require over 300K verified updates/s, under 4.5 µs server CPU per update and dispatch-to-verification p99 below 500 µs together.

| Server | Verified k/s | Range | Client cores | Server cores | Server µs | Send p99 µs | Progress | Passes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 314.50 | 297.48–345.99 | 1.90 | 1.35 | 4.28 | 242 | 96.5% | 2/3 |

## Scheduled arrivals

Verified k/s counts checked replies before the four-second cutoff. CPU and latency include the final drain. Dispatch p99 covers time from scheduled arrival to the start of encoding. Send p99 covers encoding through verification. Scheduled p99 includes both. The last column counts runs under 500 µs from scheduled arrival.

Fixed and pooled send one at a time. Batch and pooled-batch refill eight positions together when the last request in that group is due. Fixed and batch assign every other arrival to each sender. Pooled modes assign the next arrival or group to whichever sender claims it. Reserve repeats pooled-batch at 20% higher load.

### fixed at 300K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 294.466 | 1.91 | 1.30 | 4.35 | 99.7% | 157000 | 268 | 157100 | 70285–194900 | 81.155% | 81.554% | 0/3 |

### batch at 300K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 288.188 | 1.85 | 1.33 | 4.57 | 99.7% | 303400 | 236 | 303400 | 77104–341600 | 96.797% | 96.936% | 0/3 |

### pooled at 300K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 299.940 | 1.93 | 1.29 | 4.47 | 98.6% | 49228 | 265 | 49344 | 39471–1095300 | 55.846% | 57.438% | 0/3 |

### pooled-batch at 300K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 299.961 | 1.85 | 1.29 | 4.29 | 98.0% | 43007 | 217 | 43091 | 35941–106900 | 64.848% | 65.909% | 0/3 |

### reserve at 360K/s

| Server | Verified k/s | Client cores | Server cores | Server µs | Progress | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Scheduled range µs | Late at dispatch | Late at verification | Under 500 µs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Rill | 343.051 | 1.86 | 1.39 | 4.07 | 96.1% | 212400 | 207 | 212500 | 125400–915100 | 100.000% | 100.000% | 0/3 |
