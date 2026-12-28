# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `057788fa029ee04f979432bc34c669cf23014a86e295e18b941cef977004b808`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 292886 | 5.690 | 303700 | 303900 | 1259705 | 1259968 |
| 1 | 2 | B | 294950.75 | 5.595 | 265600 | 265800 | 1259770 | 1260000 |
| 2 | 3 | A | 284370 | 5.714 | 400800 | 400900 | 1259902 | 1259968 |
| 2 | 4 | B | 276445.75 | 5.897 | 581100 | 581200 | 1259887 | 1259968 |
| 3 | 5 | B | 283438.5 | 5.810 | 460400 | 460600 | 1259921 | 1259968 |
| 3 | 6 | A | 272623.5 | 5.889 | 616300 | 616500 | 1259878 | 1259968 |
| 4 | 7 | A | 290348.5 | 5.659 | 362600 | 362800 | 1259835 | 1259968 |
| 4 | 8 | B | 293377.25 | 5.619 | 285500 | 285700 | 1259835 | 1259968 |
| 5 | 9 | B | 312320.75 | 5.817 | 63644 | 63793 | 1167832 | 1174778 |
| 5 | 10 | A | 314980 | 5.667 | 40095 | 40241 | 518392 | 524577 |
| 6 | 11 | B | 291719 | 5.730 | 330600 | 330700 | 1259869 | 1259991 |
| 6 | 12 | A | 295994.75 | 5.587 | 248600 | 248700 | 1259764 | 1259968 |
| 7 | 13 | B | 290048.75 | 5.762 | 345800 | 345900 | 1259906 | 1260000 |
| 7 | 14 | A | 287095.25 | 5.722 | 396400 | 396500 | 1259703 | 1259906 |
| 8 | 15 | A | 311771 | 5.786 | 54658 | 54805 | 1135252 | 1137594 |
| 8 | 16 | B | 281349 | 5.802 | 459800 | 460000 | 1259852 | 1260000 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.702 | 1.688 | 13.375 | 0.003 | no |
| 2 | 2.826 | 3.144 | 36.717 | 0.000 | no |
| 3 | 3.890 | 1.357 | 28.948 | 0.000 | no |
| 4 | 1.038 | 0.704 | 23.778 | 0.000 | no |
| 5 | 0.848 | 2.626 | 45.278 | 51.603 | no |
| 6 | 1.455 | 2.525 | 28.305 | 0.002 | no |
| 7 | 1.023 | 0.691 | 13.631 | 0.007 | no |
| 8 | 10.258 | 0.274 | 157.417 | 9.715 | no |
| Median | 1.246 | 1.522 | 28.627 | 0.002 | — |
| Maximum | 10.258 | 3.144 | 157.417 | 51.603 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

2/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
