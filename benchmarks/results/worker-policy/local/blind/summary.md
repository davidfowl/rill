# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `86cc4cb6bce13fd1cd67a564a48d686fe5ee3f03bfd4392fe7634ffdef759f33`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 314984.75 | 5.270 | 44171 | 44276 | 465065 | 475026 |
| 1 | 2 | B | 300770.25 | 5.841 | 238300 | 238400 | 1211179 | 1211708 |
| 2 | 3 | B | 314984.75 | 5.540 | 153300 | 153400 | 942905 | 950867 |
| 2 | 4 | A | 308692.75 | 5.468 | 88127 | 88244 | 423430 | 439485 |
| 3 | 5 | B | 314984.75 | 5.421 | 22187 | 22297 | 471319 | 490414 |
| 3 | 6 | A | 309046 | 5.667 | 84073 | 84175 | 1053779 | 1064251 |
| 4 | 7 | B | 310652 | 5.746 | 143700 | 143800 | 1226060 | 1228212 |
| 4 | 8 | A | 314984 | 4.905 | 7363 | 7501 | 138319 | 150296 |
| 5 | 9 | A | 314668.75 | 5.198 | 37299 | 37394 | 424429 | 444587 |
| 5 | 10 | B | 314988.25 | 4.841 | 4564 | 4669 | 157161 | 174272 |
| 6 | 11 | B | 314985.25 | 5.183 | 16487 | 16592 | 204905 | 231506 |
| 6 | 12 | A | 314988.25 | 5.278 | 28071 | 28174 | 685056 | 708432 |
| 7 | 13 | A | 288779 | 6.167 | 352100 | 352200 | 1238520 | 1241956 |
| 7 | 14 | B | 314980.5 | 5.310 | 27720 | 27827 | 571756 | 592724 |
| 8 | 15 | A | 297162 | 6.032 | 232000 | 232100 | 1259943 | 1259968 |
| 8 | 16 | B | 314476.25 | 5.619 | 14104 | 14204 | 709039 | 725284 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 4.617 | 10.286 | 137.347 | 58.467 | no |
| 2 | 2.018 | 1.298 | 53.927 | 40.586 | no |
| 3 | 1.903 | 4.438 | 116.233 | 45.543 | no |
| 4 | 1.385 | 15.797 | 180.169 | 85.549 | no |
| 5 | 0.101 | 7.115 | 155.600 | 21.454 | no |
| 6 | 0.001 | 1.821 | 51.745 | 37.851 | no |
| 7 | 8.679 | 14.938 | 170.711 | 51.526 | no |
| 8 | 5.662 | 7.084 | 176.933 | 42.435 | no |
| Median | 1.961 | 7.100 | 146.474 | 43.989 | — |
| Maximum | 8.679 | 15.797 | 180.169 | 85.549 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

10/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
