# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `6cca3a75891f78a8d3b28ab816c0e8e1c20f73cb3f86bc216249df557ecbbdd7`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 313933 | 4.246 | 29590 | 29748 | 149166 | 157186 |
| 1 | 2 | A | 314885.75 | 4.135 | 3937 | 4081 | 89959 | 102391 |
| 2 | 3 | B | 314980.25 | 4.540 | 38612 | 38755 | 333153 | 342702 |
| 2 | 4 | A | 314980 | 4.556 | 10373 | 10546 | 184754 | 202324 |
| 3 | 5 | A | 314980 | 4.667 | 5398 | 5557 | 260433 | 284062 |
| 3 | 6 | B | 314984.25 | 4.302 | 1823 | 1979 | 42706 | 53408 |
| 4 | 7 | B | 299791 | 4.984 | 257000 | 257100 | 597650 | 607414 |
| 4 | 8 | A | 314984.25 | 4.063 | 1705 | 1858 | 62834 | 79938 |
| 5 | 9 | A | 314984 | 4.270 | 18599 | 18745 | 233478 | 242914 |
| 5 | 10 | B | 314980 | 4.667 | 7146 | 7293 | 430377 | 450983 |
| 6 | 11 | A | 314984.5 | 4.135 | 13770 | 13923 | 110524 | 121905 |
| 6 | 12 | B | 314980.5 | 4.389 | 26850 | 26992 | 253354 | 271531 |
| 7 | 13 | B | 314984 | 4.571 | 15045 | 15207 | 151633 | 171602 |
| 7 | 14 | A | 314984.75 | 4.230 | 1034 | 1184 | 31233 | 40570 |
| 8 | 15 | A | 314984.25 | 4.746 | 15992 | 16138 | 296580 | 316616 |
| 8 | 16 | B | 314981.5 | 4.238 | 495 | 632 | 12412 | 19708 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.303 | 2.652 | 151.746 | 4.349 | no |
| 2 | 0.000 | 0.349 | 114.436 | 11.141 | no |
| 3 | 0.001 | 8.142 | 94.958 | 18.306 | no |
| 4 | 4.943 | 20.351 | 197.130 | 41.863 | no |
| 5 | 0.001 | 8.881 | 87.964 | 16.513 | no |
| 6 | 0.001 | 5.959 | 63.884 | 11.875 | no |
| 7 | 0.000 | 7.755 | 171.106 | 10.399 | no |
| 8 | 0.001 | 11.307 | 184.925 | 23.564 | no |
| Median | 0.001 | 7.948 | 133.091 | 14.194 | — |
| Maximum | 4.943 | 20.351 | 197.130 | 41.863 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

15/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
