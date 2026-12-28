# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `2a1f9b6de907b9b5acc4e6d7732eabf29b4fc6064469ce2feab2dd2621990e35`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 312742.75 | 5.683 | 43657 | 43807 | 1259928 | 1259984 |
| 1 | 2 | A | 303103.75 | 5.754 | 159800 | 159900 | 1259916 | 1259952 |
| 2 | 3 | A | 313301.75 | 5.627 | 33103 | 33254 | 1046181 | 1052610 |
| 2 | 4 | B | 311155.75 | 5.698 | 67032 | 67183 | 1259797 | 1259968 |
| 3 | 5 | A | 314980.25 | 5.643 | 35565 | 35716 | 1168860 | 1172300 |
| 3 | 6 | B | 314980.25 | 5.603 | 28340 | 28493 | 832779 | 852645 |
| 4 | 7 | B | 312219 | 5.643 | 50627 | 50779 | 1073171 | 1077263 |
| 4 | 8 | A | 312586.75 | 5.667 | 45125 | 45275 | 1259810 | 1259936 |
| 5 | 9 | A | 302356.75 | 5.810 | 173600 | 173700 | 1259156 | 1259808 |
| 5 | 10 | B | 314664.5 | 5.579 | 18487 | 18636 | 750358 | 769459 |
| 6 | 11 | B | 307771.25 | 5.659 | 95479 | 95632 | 1122052 | 1131983 |
| 6 | 12 | A | 313066.25 | 5.675 | 25933 | 26084 | 1259790 | 1259968 |
| 7 | 13 | A | 314982.5 | 5.643 | 62467 | 62618 | 1198162 | 1198834 |
| 7 | 14 | B | 314984 | 5.619 | 38047 | 38201 | 812322 | 820267 |
| 8 | 15 | B | 314984 | 5.532 | 17306 | 17457 | 464766 | 482660 |
| 8 | 16 | A | 314984.25 | 5.587 | 20851 | 21002 | 767736 | 779912 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 3.130 | 1.249 | 113.980 | 0.003 | no |
| 2 | 0.687 | 1.261 | 67.563 | 16.457 | no |
| 3 | 0.000 | 0.706 | 22.498 | 25.369 | no |
| 4 | 0.118 | 0.421 | 11.460 | 14.498 | no |
| 5 | 3.989 | 4.042 | 161.243 | 38.917 | no |
| 6 | 1.706 | 0.280 | 114.279 | 10.158 | no |
| 7 | 0.000 | 0.423 | 48.437 | 30.045 | no |
| 8 | 0.000 | 0.999 | 18.435 | 23.591 | no |
| Median | 0.403 | 0.853 | 58.000 | 20.024 | — |
| Maximum | 3.989 | 4.042 | 161.243 | 38.917 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

12/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
