# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `b6acdd50002b0abb5323188110bcbd0ae6184c4e5c06a07621be87fc98f3858d`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 275587 | 6.024 | 591300 | 591500 | 1259848 | 1259968 |
| 1 | 2 | A | 291555 | 6.063 | 314200 | 314400 | 1259924 | 1259968 |
| 2 | 3 | A | 291934.5 | 6.095 | 351800 | 351900 | 1259932 | 1259968 |
| 2 | 4 | B | 262141.25 | 6.103 | 770900 | 771100 | 1259928 | 1259968 |
| 3 | 5 | B | 289771.5 | 6.079 | 344800 | 345000 | 1259945 | 1259968 |
| 3 | 6 | A | 287770.5 | 6.079 | 363900 | 364100 | 1259906 | 1259968 |
| 4 | 7 | A | 308110.5 | 5.960 | 89833 | 89989 | 921855 | 938440 |
| 4 | 8 | B | 292562 | 6.048 | 287300 | 287400 | 1259893 | 1259968 |
| 5 | 9 | A | 311267.75 | 5.849 | 61599 | 61750 | 1259940 | 1260000 |
| 5 | 10 | B | 283032.75 | 5.905 | 446900 | 447100 | 1259903 | 1259968 |
| 6 | 11 | B | 289249.25 | 6.103 | 349400 | 349600 | 1259844 | 1259968 |
| 6 | 12 | A | 280823.5 | 5.913 | 463300 | 463400 | 1259932 | 1259968 |
| 7 | 13 | B | 314984.5 | 5.778 | 44499 | 44646 | 662290 | 668550 |
| 7 | 14 | A | 314984 | 5.810 | 11881 | 12031 | 223673 | 232750 |
| 8 | 15 | A | 296177.25 | 6.040 | 240000 | 240100 | 1259906 | 1259968 |
| 8 | 16 | B | 314984 | 5.825 | 16745 | 16895 | 470140 | 507013 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 5.631 | 0.657 | 61.177 | 0.000 | no |
| 2 | 10.754 | 0.130 | 74.657 | 0.000 | no |
| 3 | 0.693 | 0.000 | 5.387 | 0.000 | yes |
| 4 | 5.177 | 1.454 | 104.619 | 25.518 | no |
| 5 | 9.502 | 0.945 | 151.459 | 0.003 | no |
| 6 | 2.956 | 3.170 | 27.995 | 0.000 | no |
| 7 | 0.000 | 0.548 | 115.091 | 34.587 | no |
| 8 | 6.154 | 3.612 | 173.704 | 59.758 | no |
| Median | 5.404 | 0.801 | 89.638 | 0.001 | — |
| Maximum | 10.754 | 3.612 | 173.704 | 59.758 | 1/8 |

At least one identical-binary pair exceeded a repeatability budget.

3/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
