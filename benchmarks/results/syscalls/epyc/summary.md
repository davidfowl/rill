# WebSocket updates on disjoint CPU masks

Client CPUs 0,2. Direct maps sender to worker 0 → 1 and 2 → 3. Reverse swaps the workers. Mixed keeps direct pinning and shuffles sessions globally. Shared uses the normal server within its own mask. Only info315 reads TCP_INFO.

Medians of three fresh runs. Verified rate counts checks before the four-second cutoff. CPU includes the drain. Scheduled p99 starts at the target arrival. Passes require over 300K/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same run.

| Case | Stack | Verified k/s | Client cores | Server cores | Client µs | Server µs | Server system µs | Send p99 µs | Dispatch p99 µs | Scheduled p99 µs | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| shared315 | rill | 223.518 | 1.66 | 1.25 | 7.37 | 5.44 | 4.65 | 204 | 1486800 | 1486800 | 0/3 |
| shared315 | cpp | 220.700 | 1.78 | 1.21 | 8.08 | 5.44 | 4.83 | 179 | 1684000 | 1684100 | 0/3 |
| shared315 | tokio | 192.061 | 1.40 | 1.50 | 7.13 | 7.59 | 5.79 | 207 | 2328700 | 2328800 | 0/3 |
| shared315 | libuv | 205.599 | 1.57 | 1.40 | 7.45 | 6.64 | 5.71 | 213 | 1949200 | 1949200 | 0/3 |
| shared315 | netty | 159.442 | 1.27 | 1.53 | 7.47 | 9.13 | 5.89 | 289 | 3397500 | 3397500 | 0/3 |
| shared315 | kestrel | 117.594 | 1.00 | 1.74 | 8.36 | 14.59 | 7.56 | 424 | 6489900 | 6490100 | 0/3 |
| mixed315 | rill | 217.272 | 1.74 | 1.26 | 7.89 | 5.87 | 5.01 | 179 | 1698300 | 1698400 | 0/3 |
| mixed315 | cpp | 211.018 | 1.77 | 1.20 | 8.42 | 5.62 | 5.01 | 189 | 1908400 | 1908500 | 0/3 |
| mixed315 | tokio | 211.697 | 1.57 | 1.41 | 7.20 | 6.44 | 4.83 | 203 | 1733000 | 1733100 | 0/3 |
| direct315 | rill | 241.752 | 1.80 | 1.21 | 7.83 | 5.25 | 4.38 | 180 | 1228300 | 1228400 | 0/3 |
| direct315 | cpp | 233.931 | 1.79 | 1.18 | 8.14 | 5.02 | 4.51 | 186 | 1396900 | 1397000 | 0/3 |
| direct315 | tokio | 252.844 | 1.64 | 1.56 | 6.39 | 6.08 | 4.61 | 181 | 904600 | 904700 | 0/3 |
| reverse315 | rill | 250.423 | 1.79 | 1.26 | 7.57 | 5.25 | 4.48 | 184 | 1031500 | 1031600 | 0/3 |
| reverse315 | cpp | 225.240 | 1.89 | 1.15 | 8.15 | 5.10 | 4.55 | 172 | 1571700 | 1571800 | 0/3 |
| reverse315 | tokio | 272.510 | 1.76 | 1.60 | 6.37 | 6.03 | 4.35 | 174 | 727500 | 727600 | 0/3 |
| direct360 | rill | 240.601 | 1.81 | 1.28 | 7.19 | 5.07 | 4.25 | 185 | 1714000 | 1714100 | 0/3 |
| direct360 | cpp | 234.648 | 1.90 | 1.16 | 8.21 | 5.02 | 4.46 | 176 | 2203500 | 2203600 | 0/3 |
| direct360 | tokio | 263.942 | 1.68 | 1.53 | 6.35 | 5.76 | 3.99 | 162 | 1404300 | 1404400 | 0/3 |
| reverse360 | rill | 234.590 | 1.87 | 1.22 | 7.67 | 5.11 | 4.22 | 190 | 1777600 | 1777700 | 0/3 |
| reverse360 | cpp | 245.943 | 1.86 | 1.26 | 7.33 | 5.26 | 4.60 | 183 | 1790800 | 1790900 | 0/3 |
| reverse360 | tokio | 287.829 | 1.76 | 1.57 | 6.44 | 5.64 | 4.19 | 172 | 1093700 | 1093800 | 0/3 |
| info315 | rill | 230.319 | 1.75 | 1.25 | 8.08 | 5.35 | 4.44 | 192 | 1370300 | 1370400 | 0/3 |

## Per-socket Linux TCP counters

Client perspective, summed over 4,092 active sockets per trial. Non-data segments are the difference between all segments and data segments. Direction is relative to the client.

| Run | Updates | Data out | Data in | Non-data out | Non-data in | Retransmits out | Receive window limited µs | Send buffer limited µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1260000 | 1260000 | 1260000 | 14288 | 0 | 0 | 0 | 0 |
| 2 | 1260000 | 1260000 | 1260000 | 16176 | 0 | 0 | 0 | 0 |
| 3 | 1260000 | 1260001 | 1260219 | 51181 | 34 | 1 | 0 | 0 |

## Linux admission

Each column is the median time in microseconds per accepted stream over 128 batches of 16. Connections are established before each batch and socket options are verified after it. The last column takes the median of the three runs.

| Setup | Run 1 | Run 2 | Run 3 | Median |
|---|---:|---:|---:|---:|
| accept | 1.210 | 1.329 | 1.278 | 1.278 |
| accept4 | 0.996 | 1.060 | 1.012 | 1.012 |
| accept4-inherit | 0.836 | 0.963 | 0.867 | 0.867 |
