# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `b6a550117bad5a5940c7d2c3fb25133fc81480577caa9b304db6e97b2388c021`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 314984 | 3.786 | 47384 | 47534 | 164036 | 168035 |
| 1 | 2 | B | 314984.25 | 3.770 | 18505 | 18649 | 65027 | 72745 |
| 2 | 3 | B | 314988.25 | 4.056 | 1475 | 1708 | 24817 | 33865 |
| 2 | 4 | A | 314984 | 3.754 | 6355 | 6500 | 37787 | 41239 |
| 3 | 5 | B | 314988.25 | 3.944 | 17850 | 18038 | 44322 | 48916 |
| 3 | 6 | A | 314984.25 | 3.603 | 184 | 347 | 2070 | 4827 |
| 4 | 7 | A | 314988 | 3.587 | 310 | 483 | 8251 | 12040 |
| 4 | 8 | B | 314988 | 3.841 | 380 | 557 | 10143 | 14418 |
| 5 | 9 | B | 314983 | 3.865 | 457 | 624 | 11420 | 16731 |
| 5 | 10 | A | 314988 | 4.151 | 1540 | 1707 | 46919 | 58403 |
| 6 | 11 | B | 314988 | 3.897 | 23994 | 24133 | 215330 | 227267 |
| 6 | 12 | A | 314780.25 | 3.976 | 52049 | 52194 | 104158 | 107778 |
| 7 | 13 | A | 314985.5 | 3.698 | 855 | 998 | 19886 | 24643 |
| 7 | 14 | B | 314988 | 4.032 | 3885 | 4054 | 107971 | 125523 |
| 8 | 15 | A | 314980.5 | 4.024 | 1640 | 1815 | 70233 | 97495 |
| 8 | 16 | B | 314988 | 3.548 | 2842 | 3042 | 26868 | 33442 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 0.420 | 87.288 | 7.563 | no |
| 2 | 0.001 | 7.724 | 116.764 | 0.585 | no |
| 3 | 0.001 | 9.043 | 192.450 | 3.499 | no |
| 4 | 0.000 | 6.838 | 14.231 | 0.189 | no |
| 5 | 0.002 | 7.129 | 92.921 | 3.307 | no |
| 6 | 0.066 | 2.016 | 73.528 | 9.483 | no |
| 7 | 0.001 | 8.624 | 120.982 | 8.006 | no |
| 8 | 0.002 | 12.579 | 50.525 | 5.084 | no |
| Median | 0.001 | 7.426 | 90.105 | 4.291 | — |
| Maximum | 0.066 | 12.579 | 192.450 | 9.483 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

16/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
