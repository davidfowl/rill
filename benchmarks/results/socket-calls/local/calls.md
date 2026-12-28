# Native socket calls

The diagnostic runs on one logical CPU. Empty reads require EAGAIN. Zero-length sends put no data on the wire. Peek checks 22 queued bytes with MSG_PEEK. TCP sends 22 bytes, reads them, sends 18 back and verifies both directions. It includes both TCP endpoints. Each interval follows 1,024 warm-up iterations.

Times are median nanoseconds over 12 fresh processes. All timed loops must report zero managed bytes. Code sizes are bytes from the separate optimized server executable. The bridge column counts the two additional native functions together. Caller code and linked libc are outside those sizes.

| Build | Empty read | Zero send | Peek | TCP exchange | Receive stub | Send stub | Native bridge |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 109.06 | 116.24 | 156.76 | 3619.85 | 256 | 256 | 0 |
| Direct | 112.39 | 113.50 | 163.14 | 3680.62 | 231 | 231 | 0 |
| Bridge | 106.61 | 111.84 | 157.91 | 3828.15 | 136 | 136 | 64 |

## Application results against normal binding

Median percentage change within the same round. Positive rates mean more verified work, negative CPU means less CPU per operation. CPU and p99 for scheduled arrivals include drain. The scheduled rate counts only replies verified by four seconds. At a capped offer small rate differences can reflect the last handful of replies. Rate changes for this row use four decimal places.

| Workload | Build | Rate | Rate wins | Server CPU | CPU wins | Server user CPU | Client CPU | p99 |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Saturated WS | Direct | 0.73% | 4/5 | -2.36% | 3/5 | 4.40% | -0.63% | -2.17% |
| Saturated WS | Bridge | -2.02% | 1/5 | 0.27% | 2/5 | 2.72% | 2.71% | 2.17% |
| 315K/s WS | Direct | 0.0011% | 3/5 | -0.62% | 3/5 | -7.06% | 0.50% | -14.51% |
| 315K/s WS | Bridge | -0.0012% | 2/5 | -0.22% | 3/5 | -7.06% | 1.75% | -1.83% |
| HTTP | Direct | 10.13% | 3/5 | -9.67% | 3/5 | -12.02% | -5.66% | -6.07% |
| HTTP | Bridge | -3.61% | 2/5 | 0.03% | 2/5 | 13.27% | -8.00% | -11.98% |
| Redis | Direct | -0.31% | 2/5 | 0.43% | 2/5 | 3.39% | 0.25% | -2.59% |
| Redis | Bridge | 7.57% | 3/5 | -6.79% | 3/5 | 4.35% | -7.22% | -3.31% |

## Where the scheduled updates missed

Each server has 6,300,000 scheduled updates across five trials. An update is late once 500 µs have elapsed since its scheduled arrival. For updates late at verification, split the total elapsed time at the instant the sender starts encoding each one. The sums include overlapping waits. Backpressure from earlier replies can delay dispatch.

| Server | Already late at dispatch | Late at verification | Before dispatch, s | After dispatch, s | Share before dispatch |
|---|---:|---:|---:|---:|---:|
| Rill | 75012 | 95099 | 209.544 | 20.125 | 91.24% |
| Direct | 111948 | 141180 | 206.540 | 27.351 | 88.31% |
| Bridge | 94941 | 121203 | 360.406 | 23.742 | 93.82% |
| C++ epoll | 46603 | 67045 | 98.442 | 16.538 | 85.62% |
| Tokio | 155534 | 192707 | 1202.693 | 36.060 | 97.09% |
