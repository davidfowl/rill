# WebSocket updates on disjoint CPU masks

Client CPUs 0,1. Direct maps sender to worker 0 → 2 and 1 → 3. Reverse swaps the workers. Mixed keeps direct pinning and shuffles sessions globally. Shared uses the normal server within its own mask. Only info315 reads TCP_INFO.

Medians of three fresh runs. Verified rate counts checks before the four-second cutoff. CPU includes the drain. Scheduled p99 starts at the target arrival. Passes require over 300K/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same run.

| Case | Stack | Verified k/s | Client cores | Server cores | Client µs | Server µs | Server system µs | Send p99 µs | Dispatch p99 µs | Scheduled p99 µs | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared315 | rill | 210.662 | 1.59 | 1.56 | 7.54 | 7.41 | 6.73 | 105 | 1961800 | 1961800 | 0/3 |
| shared315 | cpp | 215.450 | 1.61 | 1.55 | 7.48 | 7.18 | 6.73 | 104 | 1822600 | 1822600 | 0/3 |
| shared315 | tokio | 183.385 | 1.37 | 1.61 | 7.40 | 8.71 | 7.20 | 115 | 2817300 | 2817400 | 0/3 |
| shared315 | libuv | 202.622 | 1.55 | 1.57 | 7.64 | 7.75 | 7.13 | 108 | 2190500 | 2190600 | 0/3 |
| shared315 | netty | 168.865 | 1.35 | 1.65 | 7.76 | 9.43 | 6.90 | 242 | 3205200 | 3205300 | 0/3 |
| shared315 | kestrel | 135.136 | 1.14 | 1.97 | 8.49 | 14.64 | 9.11 | 221 | 5292700 | 5292800 | 0/3 |
| mixed315 | rill | 211.094 | 1.58 | 1.56 | 7.48 | 7.39 | 6.72 | 103 | 1943000 | 1943100 | 0/3 |
| mixed315 | cpp | 215.585 | 1.62 | 1.56 | 7.61 | 7.29 | 6.78 | 107 | 1874000 | 1874000 | 0/3 |
| mixed315 | tokio | 195.817 | 1.52 | 1.58 | 7.65 | 7.99 | 6.74 | 109 | 2335400 | 2335500 | 0/3 |
| direct315 | rill | 232.792 | 1.70 | 1.71 | 7.27 | 7.37 | 6.75 | 99 | 1399400 | 1399500 | 0/3 |
| direct315 | cpp | 240.397 | 1.74 | 1.71 | 7.25 | 7.11 | 6.67 | 100 | 1242700 | 1242700 | 0/3 |
| direct315 | tokio | 223.008 | 1.65 | 1.74 | 7.40 | 7.81 | 6.66 | 100 | 1647500 | 1647500 | 0/3 |
| reverse315 | rill | 229.895 | 1.68 | 1.68 | 7.35 | 7.37 | 6.71 | 104 | 1497400 | 1497500 | 0/3 |
| reverse315 | cpp | 240.964 | 1.70 | 1.67 | 7.22 | 7.12 | 6.68 | 101 | 1370800 | 1370900 | 0/3 |
| reverse315 | tokio | 222.331 | 1.65 | 1.74 | 7.41 | 7.83 | 6.63 | 101 | 1645800 | 1645900 | 0/3 |
| direct360 | rill | 232.836 | 1.70 | 1.71 | 7.30 | 7.36 | 6.71 | 100 | 2157600 | 2157700 | 0/3 |
| direct360 | cpp | 240.209 | 1.74 | 1.71 | 7.21 | 7.11 | 6.67 | 99 | 1964800 | 1964800 | 0/3 |
| direct360 | tokio | 222.461 | 1.65 | 1.74 | 7.40 | 7.83 | 6.66 | 102 | 2455800 | 2455800 | 0/3 |
| reverse360 | rill | 233.052 | 1.69 | 1.72 | 7.30 | 7.37 | 6.72 | 100 | 2155400 | 2155500 | 0/3 |
| reverse360 | cpp | 239.177 | 1.74 | 1.71 | 7.25 | 7.13 | 6.71 | 101 | 1980800 | 1980900 | 0/3 |
| reverse360 | tokio | 219.861 | 1.64 | 1.74 | 7.41 | 7.85 | 6.65 | 101 | 2463900 | 2464000 | 0/3 |
| info315 | rill | 232.185 | 1.70 | 1.71 | 7.25 | 7.33 | 6.73 | 99 | 1391100 | 1391200 | 0/3 |

## Per-socket Linux TCP counters

Client perspective, summed over 4,092 active sockets per trial. Non-data segments are the difference between all segments and data segments. Direction is relative to the client.

| Run | Updates | Data out | Data in | Non-data out | Non-data in | Retransmits out | Receive window limited µs | Send buffer limited µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1260000 | 1260000 | 1260000 | 12276 | 0 | 0 | 0 | 0 |
| 2 | 1260000 | 1260000 | 1260000 | 12080 | 0 | 0 | 0 | 0 |
| 3 | 1260000 | 1260000 | 1260000 | 12212 | 0 | 0 | 0 | 0 |

## Linux admission

Each column is the median time in microseconds per accepted stream over 128 batches of 16. Connections are established before each batch and socket options are verified after it. The last column takes the median of the three runs.

| Setup | Run 1 | Run 2 | Run 3 | Median |
|---|---:|---:|---:|---:|
| accept | 1.643 | 1.590 | 1.581 | 1.590 |
| accept4 | 1.254 | 1.219 | 1.212 | 1.219 |
| accept4-inherit | 0.969 | 0.930 | 0.933 | 0.933 |
