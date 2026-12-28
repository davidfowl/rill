# WebSocket dispatch and verification

Three runs per row. Four seconds of scheduled arrivals after two seconds of warm-up. Each run includes a 125 ms paced primer in the warm-up and checks every reply through drain. Client and server use separate CPU pairs. Times and rates are medians.

## Two senders with inline verification

Batch uses 16 slots per sender. Elastic starts with 16 and permits up to 256 by probing the head. All use groups of eight. Forced reads count refills that needed room after a failed probe. A dash marks the batch policy, which always uses blocking reads. Passes count runs over 300K verified/s by cutoff with server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same trial.

| Offer k/s and mode | Server | Verified k/s | Client µs | Server µs | User µs | Forced reads | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Min/max progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 315 batch | Rill | 207.227 | 9.58 | 7.63 | 0.78 | — | 2048600 | 166 | 2048700 | 97.4% | 0/3 |
| 315 batch | C++ epoll | 212.139 | 9.35 | 7.28 | 0.44 | — | 1909900 | 161 | 1910000 | 98.1% | 0/3 |
| 315 batch | Tokio | 208.906 | 9.19 | 8.37 | 1.40 | — | 2015000 | 167 | 2015100 | 98.7% | 0/3 |
| 315 batch | libuv | 218.939 | 9.00 | 7.57 | 0.69 | — | 1691900 | 159 | 1692100 | 97.4% | 0/3 |
| 315 batch | Netty | 147.432 | 10.32 | 12.29 | 2.81 | — | 4293800 | 292 | 4293900 | 99.4% | 0/3 |
| 315 batch | Kestrel | 116.340 | 10.95 | 16.95 | 5.18 | — | 6697500 | 380 | 6697700 | 99.0% | 0/3 |
| 315 elastic | Rill | 212.854 | 9.34 | 7.64 | 0.84 | 2 | 1874100 | 213 | 1874200 | 99.0% | 0/3 |
| 315 elastic | C++ epoll | 204.148 | 9.72 | 7.51 | 0.47 | 44 | 2120500 | 1063 | 2120600 | 98.7% | 0/3 |
| 315 elastic | Tokio | 241.812 | 8.24 | 7.31 | 1.20 | 40 | 1187000 | 367 | 1187200 | 97.1% | 0/3 |
| 315 elastic | libuv | 217.499 | 9.22 | 7.68 | 0.77 | 22 | 1796700 | 708 | 1796800 | 98.7% | 0/3 |
| 315 elastic | Netty | 151.930 | 10.28 | 12.27 | 2.70 | 52610 | 3969100 | 5158 | 3972300 | 99.0% | 0/3 |
| 315 elastic | Kestrel | 117.945 | 11.10 | 16.60 | 4.81 | 80619 | 6462100 | 6091 | 6466400 | 99.4% | 0/3 |
| 360 elastic | Rill | 216.317 | 9.23 | 7.51 | 0.76 | 169 | 2642300 | 459 | 2642400 | 98.9% | 0/3 |
| 360 elastic | C++ epoll | 205.827 | 9.66 | 7.42 | 0.48 | 39 | 2934300 | 694 | 2934500 | 98.9% | 0/3 |
| 360 elastic | Tokio | 229.113 | 8.67 | 7.60 | 1.26 | 18 | 2222700 | 349 | 2222900 | 96.9% | 0/3 |
| 360 elastic | libuv | 211.475 | 9.41 | 7.79 | 0.76 | 23 | 2759800 | 897 | 2759900 | 98.3% | 0/3 |
| 360 elastic | Netty | 153.079 | 10.31 | 12.38 | 2.85 | 78217 | 5244700 | 4489 | 5247800 | 98.9% | 0/3 |
| 360 elastic | Kestrel | 118.560 | 11.02 | 16.51 | 4.80 | 92564 | 7909100 | 6288 | 7913300 | 99.2% | 0/3 |

## One writer and one verifier

The writer sends each update at or after its target. Publication groups control when the verifier sees the slots. The writer waits for credit only when 256 slots are outstanding. Posted counts completed writes by the cutoff. Write time includes encoding, masking, the send and any descheduling in that interval. Writer and reader CPU include spinning.

| Offer k/s and group | Server | Posted k/s | Verified k/s | Writer CPU µs | Reader CPU µs | Server CPU µs | Encode and write µs | Waiting for space ms | Write return p99 µs | Scheduled p99 µs | No waits |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 120 × 1 | Rill | 109.728 | 109.728 | 9.12 | 3.08 | 11.96 | 8.96 | 4.13 | 374100 | 374200 | 0/3 |
| 300 × 1 | Rill | 109.754 | 109.753 | 9.12 | 3.12 | 12.02 | 8.96 | 11.02 | 6879700 | 6879800 | 0/3 |
| 300 × 1 | C++ epoll | 115.603 | 115.602 | 8.81 | 2.82 | 11.48 | 8.64 | 11.55 | 6500400 | 6500500 | 0/3 |
| 300 × 1 | Tokio | 121.707 | 121.705 | 8.23 | 2.53 | 11.68 | 8.08 | 6.05 | 5822200 | 5822200 | 0/3 |
| 300 × 16 | Rill | 105.538 | 105.536 | 9.44 | 9.28 | 9.77 | 9.30 | 17.95 | 7259500 | 7260000 | 0/3 |
| 360 × 1 | Rill | 107.167 | 107.167 | 9.31 | 3.13 | 12.10 | 9.15 | 13.32 | 9310300 | 9310300 | 0/3 |
| 360 × 1 | C++ epoll | 109.319 | 109.318 | 9.19 | 3.04 | 11.48 | 9.01 | 9.96 | 9139700 | 9139800 | 0/3 |
| 360 × 1 | Tokio | 126.122 | 126.121 | 8.01 | 2.48 | 11.56 | 7.83 | 8.30 | 7459900 | 7459900 | 0/3 |
