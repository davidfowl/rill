# WebSocket updates on disjoint CPU masks

Client CPUs 0,1. Direct maps sender to worker 0 → 2 and 1 → 3. Reverse swaps the workers. Mixed keeps direct pinning and shuffles sessions globally. Shared uses the normal server within its own mask. Only info315 reads TCP_INFO.

Medians of three fresh runs. Verified rate counts checks before the four-second cutoff. CPU includes the drain. Scheduled p99 starts at the target arrival. Passes require over 300K/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same run.

| Case | Stack | Verified k/s | Client cores | Server cores | Client µs | Server µs | Server system µs | Send p99 µs | Dispatch p99 µs | Scheduled p99 µs | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared315 | rill | 189.418 | 1.90 | 1.48 | 10.05 | 7.87 | 7.10 | 162 | 2635000 | 2635000 | 0/3 |
| shared315 | cpp | 188.664 | 1.92 | 1.45 | 10.06 | 7.67 | 7.18 | 158 | 2623900 | 2624000 | 0/3 |
| shared315 | tokio | 161.870 | 1.67 | 1.55 | 10.29 | 9.50 | 7.87 | 153 | 3707000 | 3707100 | 0/3 |
| shared315 | libuv | 188.156 | 1.89 | 1.51 | 10.06 | 8.01 | 7.27 | 156 | 2673000 | 2673100 | 0/3 |
| shared315 | netty | 127.389 | 1.42 | 1.73 | 10.81 | 13.19 | 10.17 | 220 | 5574000 | 5574100 | 0/3 |
| shared315 | kestrel | 94.090 | 1.23 | 1.90 | 13.06 | 20.17 | 12.75 | 379 | 9304100 | 9304300 | 0/3 |
| mixed315 | rill | 196.112 | 1.88 | 1.54 | 9.76 | 7.97 | 7.21 | 158 | 2506700 | 2506800 | 0/3 |
| mixed315 | cpp | 199.361 | 1.92 | 1.47 | 9.65 | 7.56 | 7.05 | 160 | 2359600 | 2359700 | 0/3 |
| mixed315 | tokio | 190.037 | 1.87 | 1.54 | 9.83 | 8.10 | 6.91 | 152 | 2586600 | 2586700 | 0/3 |
| direct315 | rill | 206.764 | 1.97 | 1.59 | 9.52 | 7.74 | 6.92 | 149 | 2065600 | 2065600 | 0/3 |
| direct315 | cpp | 211.817 | 1.98 | 1.59 | 9.26 | 7.46 | 6.98 | 148 | 1889200 | 1889300 | 0/3 |
| direct315 | tokio | 211.377 | 1.96 | 1.64 | 9.26 | 7.69 | 6.49 | 147 | 1908000 | 1908000 | 0/3 |
| reverse315 | rill | 207.286 | 1.97 | 1.60 | 9.51 | 7.66 | 6.87 | 149 | 2063000 | 2063000 | 0/3 |
| reverse315 | cpp | 207.173 | 1.98 | 1.56 | 9.53 | 7.51 | 7.03 | 149 | 2048800 | 2048900 | 0/3 |
| reverse315 | tokio | 206.238 | 1.96 | 1.64 | 9.41 | 7.87 | 6.60 | 150 | 2027800 | 2027900 | 0/3 |
| direct360 | rill | 208.564 | 1.97 | 1.60 | 9.38 | 7.60 | 6.81 | 147 | 2823800 | 2823900 | 0/3 |
| direct360 | cpp | 209.951 | 1.98 | 1.57 | 9.35 | 7.42 | 6.90 | 148 | 2784700 | 2784800 | 0/3 |
| direct360 | tokio | 215.689 | 1.96 | 1.66 | 9.06 | 7.60 | 6.45 | 145 | 2620000 | 2620100 | 0/3 |
| reverse360 | rill | 203.267 | 1.97 | 1.60 | 9.68 | 7.85 | 6.97 | 151 | 3045200 | 3045200 | 0/3 |
| reverse360 | cpp | 214.296 | 1.97 | 1.60 | 9.14 | 7.41 | 6.97 | 146 | 2663100 | 2663100 | 0/3 |
| reverse360 | tokio | 207.155 | 1.96 | 1.64 | 9.45 | 7.92 | 6.59 | 147 | 2906500 | 2906500 | 0/3 |
| info315 | rill | 207.409 | 1.97 | 1.59 | 9.44 | 7.64 | 6.87 | 151 | 2030400 | 2030500 | 0/3 |

## Per-socket Linux TCP counters

Client perspective, summed over 4,092 active sockets per trial. Non-data segments are the difference between all segments and data segments. Direction is relative to the client.

| Run | Updates | Data out | Data in | Non-data out | Non-data in | Retransmits out | Receive window limited µs | Send buffer limited µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1260000 | 1260000 | 1260000 | 10668 | 0 | 0 | 0 | 0 |
| 2 | 1260000 | 1260000 | 1260000 | 8600 | 0 | 0 | 0 | 0 |
| 3 | 1260000 | 1260000 | 1260000 | 8184 | 0 | 0 | 0 | 0 |

## Linux admission

Each column is the median time in microseconds per accepted stream over 128 batches of 16. Connections are established before each batch and socket options are verified after it. The last column takes the median of the three runs.

| Setup | Run 1 | Run 2 | Run 3 | Median |
|---|---:|---:|---:|---:|
| accept | 2.412 | 2.206 | 2.192 | 2.206 |
| accept4 | 1.821 | 1.669 | 1.637 | 1.669 |
| accept4-inherit | 1.430 | 1.346 | 1.344 | 1.346 |
