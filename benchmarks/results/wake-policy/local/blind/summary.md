# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `67495c5aebfbf53bf27cfc7ec10097c33949f3718dfe4bc898b06ede9368d1a7`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 314984.25 | 4.484 | 3620 | 3774 | 99656 | 120793 |
| 1 | 2 | A | 314984 | 4.325 | 3733 | 3884 | 53715 | 62229 |
| 2 | 3 | B | 314979.75 | 4.357 | 1350 | 1516 | 47869 | 66932 |
| 2 | 4 | A | 314892 | 4.532 | 6614 | 6799 | 133260 | 154082 |
| 3 | 5 | B | 314983.75 | 4.532 | 1766 | 1910 | 62912 | 74377 |
| 3 | 6 | A | 314980 | 4.643 | 4747 | 4899 | 103819 | 114823 |
| 4 | 7 | A | 314984.25 | 4.540 | 25770 | 25911 | 225636 | 250629 |
| 4 | 8 | B | 314984.25 | 4.405 | 19738 | 19888 | 144783 | 156036 |
| 5 | 9 | A | 314984 | 4.254 | 18792 | 18957 | 94820 | 102414 |
| 5 | 10 | B | 312195.25 | 4.698 | 35806 | 35960 | 275697 | 294178 |
| 6 | 11 | A | 314984.25 | 4.294 | 1056 | 1203 | 42710 | 55360 |
| 6 | 12 | B | 314980.25 | 4.468 | 75534 | 75667 | 390381 | 402189 |
| 7 | 13 | A | 314984.25 | 4.317 | 7793 | 7963 | 53997 | 63626 |
| 7 | 14 | B | 314981.5 | 4.413 | 9444 | 9588 | 123704 | 137789 |
| 8 | 15 | B | 314984 | 4.579 | 29429 | 29565 | 293668 | 309070 |
| 8 | 16 | A | 314983.75 | 4.341 | 18386 | 18532 | 122889 | 136347 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 3.604 | 2.873 | 4.648 | no |
| 2 | 0.028 | 3.929 | 127.072 | 6.917 | no |
| 3 | 0.001 | 2.422 | 87.796 | 3.210 | no |
| 4 | 0.000 | 3.017 | 26.302 | 7.507 | no |
| 5 | 0.889 | 9.929 | 61.923 | 15.219 | no |
| 6 | 0.001 | 3.986 | 193.740 | 27.526 | no |
| 7 | 0.001 | 2.182 | 18.517 | 5.886 | no |
| 8 | 0.000 | 5.338 | 45.878 | 13.708 | no |
| Median | 0.001 | 3.766 | 53.900 | 7.212 | — |
| Maximum | 0.889 | 9.929 | 193.740 | 27.526 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

16/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
