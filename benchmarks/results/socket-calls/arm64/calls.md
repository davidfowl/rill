# Native socket calls

The diagnostic runs on one logical CPU. Empty reads require EAGAIN. Zero-length sends put no data on the wire. Peek checks 22 queued bytes with MSG_PEEK. TCP sends 22 bytes, reads them, sends 18 back and verifies both directions. It includes both TCP endpoints. Each interval follows 1,024 warm-up iterations.

Times are median nanoseconds over 12 fresh processes. All timed loops must report zero managed bytes. Code sizes are bytes from the separate optimized server executable. The bridge column counts the two additional native functions together. Caller code and linked libc are outside those sizes.

| Build | Empty read | Zero send | Peek | TCP exchange | Receive stub | Send stub | Native bridge |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 290.51 | 310.32 | 364.22 | 5088.56 | 316 | 316 | 0 |
| Direct | 291.22 | 306.44 | 362.30 | 5085.87 | 276 | 276 | 0 |
| Bridge | 290.14 | 301.51 | 350.58 | 5037.01 | 176 | 176 | 72 |

## Application results against normal binding

Median percentage change within the same round. Positive rates mean more verified work, negative CPU means less CPU per operation. CPU and p99 for scheduled arrivals include drain. The scheduled rate counts only replies verified by four seconds. At a capped offer small rate differences can reflect the last handful of replies. Rate changes for this row use four decimal places.

| Workload | Build | Rate | Rate wins | Server CPU | CPU wins | Server user CPU | Client CPU | p99 |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Saturated WS | Direct | 1.21% | 4/5 | -0.05% | 3/5 | -1.23% | -2.56% | 0.35% |
| Saturated WS | Bridge | -0.77% | 2/5 | 0.77% | 2/5 | -2.03% | 0.37% | 3.83% |
| 315K/s WS | Direct | 0.8031% | 4/5 | 0.00% | 3/5 | -3.33% | -0.44% | -5.22% |
| 315K/s WS | Bridge | 0.4740% | 3/5 | -0.13% | 3/5 | -1.11% | 0.41% | -2.94% |
| HTTP | Direct | 0.88% | 4/5 | -0.75% | 4/5 | 6.76% | -0.87% | -2.29% |
| HTTP | Bridge | 0.10% | 3/5 | -0.87% | 3/5 | 6.83% | 0.19% | 0.18% |
| Redis | Direct | 1.57% | 4/5 | -1.56% | 4/5 | 1.49% | -0.93% | -2.50% |
| Redis | Bridge | 1.21% | 4/5 | -0.35% | 3/5 | 2.09% | -2.86% | 9.68% |

## Where the scheduled updates missed

Each server has 6,300,000 scheduled updates across five trials. An update is late once 500 µs have elapsed since its scheduled arrival. For updates late at verification, split the total elapsed time at the instant the sender starts encoding each one. The sums include overlapping waits. Backpressure from earlier replies can delay dispatch.

| Server | Already late at dispatch | Late at verification | Before dispatch, s | After dispatch, s | Share before dispatch |
|---|---:|---:|---:|---:|---:|
| Rill | 6299609 | 6299826 | 2333359.089 | 1090.936 | 99.95% |
| Direct | 6299612 | 6299834 | 2222012.353 | 1080.317 | 99.95% |
| Bridge | 6299578 | 6299840 | 2249280.069 | 1078.210 | 99.95% |
| C++ epoll | 6299419 | 6299812 | 1742545.563 | 1045.466 | 99.94% |
| Tokio | 6299523 | 6299817 | 2940449.487 | 1128.860 | 99.96% |
