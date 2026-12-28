# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `be84b43685091e5b7d65cc2642598674ce20870fd58f9dd0afea38a1441b78f5`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 314984 | 4.294 | 95379 | 95512 | 325883 | 333655 |
| 1 | 2 | A | 314984.25 | 3.698 | 808 | 967 | 20104 | 26576 |
| 2 | 3 | B | 314983 | 4.254 | 15355 | 15505 | 165820 | 174709 |
| 2 | 4 | A | 314984 | 4.317 | 3032 | 3226 | 75368 | 91718 |
| 3 | 5 | A | 314984 | 4.492 | 11108 | 11254 | 54824 | 69345 |
| 3 | 6 | B | 314037 | 4.310 | 14174 | 14320 | 97262 | 109518 |
| 4 | 7 | A | 314984 | 4.294 | 33335 | 33478 | 88807 | 96845 |
| 4 | 8 | B | 314984.5 | 4.444 | 52255 | 52396 | 367135 | 378338 |
| 5 | 9 | B | 314984 | 4.206 | 15721 | 15875 | 76350 | 87363 |
| 5 | 10 | A | 314057.25 | 4.381 | 27841 | 27990 | 239606 | 254189 |
| 6 | 11 | B | 314983.75 | 4.294 | 3257 | 3402 | 53170 | 58311 |
| 6 | 12 | A | 314984 | 4.286 | 19284 | 19429 | 81574 | 87034 |
| 7 | 13 | A | 314984.25 | 4.262 | 5916 | 6097 | 49376 | 57835 |
| 7 | 14 | B | 314984 | 4.198 | 4976 | 5129 | 30639 | 36258 |
| 8 | 15 | A | 314984 | 4.270 | 21664 | 21814 | 105848 | 113510 |
| 8 | 16 | B | 314984.5 | 4.175 | 5623 | 5793 | 45209 | 50727 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 14.896 | 195.991 | 24.371 | no |
| 2 | 0.000 | 1.481 | 131.109 | 6.587 | no |
| 3 | 0.301 | 4.148 | 23.977 | 3.188 | no |
| 4 | 0.000 | 3.451 | 44.060 | 22.341 | no |
| 5 | 0.295 | 4.067 | 55.238 | 13.240 | no |
| 6 | 0.000 | 0.185 | 140.397 | 2.280 | no |
| 7 | 0.000 | 1.501 | 17.246 | 1.712 | no |
| 8 | 0.000 | 2.256 | 116.065 | 4.983 | no |
| Median | 0.000 | 2.854 | 85.651 | 5.785 | — |
| Maximum | 0.301 | 14.896 | 195.991 | 24.371 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

16/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
