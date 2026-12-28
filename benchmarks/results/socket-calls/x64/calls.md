# Native socket calls

The diagnostic runs on one logical CPU. Empty reads require EAGAIN. Zero-length sends put no data on the wire. Peek checks 22 queued bytes with MSG_PEEK. TCP sends 22 bytes, reads them, sends 18 back and verifies both directions. It includes both TCP endpoints. Each interval follows 1,024 warm-up iterations.

Times are median nanoseconds over 12 fresh processes. All timed loops must report zero managed bytes. Code sizes are bytes from the separate optimized server executable. The bridge column counts the two additional native functions together. Caller code and linked libc are outside those sizes.

| Build | Empty read | Zero send | Peek | TCP exchange | Receive stub | Send stub | Native bridge |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 511.19 | 603.45 | 710.74 | 12740.02 | 256 | 256 | 0 |
| Direct | 512.66 | 606.99 | 711.26 | 12764.42 | 231 | 231 | 0 |
| Bridge | 517.20 | 607.22 | 719.09 | 12864.30 | 136 | 136 | 64 |

## Application results against normal binding

Median percentage change within the same round. Positive rates mean more verified work, negative CPU means less CPU per operation. CPU and p99 for scheduled arrivals include drain. The scheduled rate counts only replies verified by four seconds. At a capped offer small rate differences can reflect the last handful of replies. Rate changes for this row use four decimal places.

| Workload | Build | Rate | Rate wins | Server CPU | CPU wins | Server user CPU | Client CPU | p99 |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Saturated WS | Direct | 0.01% | 3/5 | 0.34% | 1/5 | 3.15% | -0.41% | -0.83% |
| Saturated WS | Bridge | -0.23% | 1/5 | 0.24% | 2/5 | 5.78% | 0.15% | 0.67% |
| 315K/s WS | Direct | -1.3249% | 2/5 | 1.43% | 0/5 | 0.00% | 0.95% | 2.95% |
| 315K/s WS | Bridge | -2.6659% | 0/5 | 1.06% | 0/5 | 6.03% | 3.32% | 5.67% |
| HTTP | Direct | 0.18% | 3/5 | -0.38% | 3/5 | -0.18% | 2.68% | 2.02% |
| HTTP | Bridge | 0.12% | 3/5 | -0.47% | 3/5 | 21.93% | 1.05% | 0.06% |
| Redis | Direct | 0.49% | 4/5 | 0.20% | 1/5 | 5.82% | -0.12% | -3.19% |
| Redis | Bridge | 0.01% | 3/5 | -0.02% | 3/5 | -1.34% | 0.10% | -7.48% |

## Where the scheduled updates missed

Each server has 6,300,000 scheduled updates across five trials. An update is late once 500 µs have elapsed since its scheduled arrival. For updates late at verification, split the total elapsed time at the instant the sender starts encoding each one. The sums include overlapping waits. Backpressure from earlier replies can delay dispatch.

| Server | Already late at dispatch | Late at verification | Before dispatch, s | After dispatch, s | Share before dispatch |
|---|---:|---:|---:|---:|---:|
| Rill | 6299868 | 6300000 | 9117754.824 | 1677.670 | 99.98% |
| Direct | 6299785 | 6300000 | 10107595.265 | 1742.077 | 99.98% |
| Bridge | 6299824 | 6300000 | 9727909.055 | 1717.005 | 99.98% |
| C++ epoll | 6299786 | 6299990 | 8662320.191 | 1631.617 | 99.98% |
| Tokio | 6299799 | 6299984 | 10397444.287 | 1798.514 | 99.98% |
