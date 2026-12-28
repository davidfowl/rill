# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `2e4443e6c46885aab91908b266fff983b6fe9b25be6cb46e8382f6f8239e6fd6`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with ready-all verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 170516 | 11.103 | 3308900 | 3309200 | 1259950 | 1260000 |
| 1 | 2 | A | 156348.5 | 11.198 | 3615100 | 3615400 | 1259949 | 1260000 |
| 2 | 3 | A | 175280.75 | 10.952 | 3075900 | 3076100 | 1259934 | 1260000 |
| 2 | 4 | B | 175015 | 11.063 | 3175700 | 3175900 | 1259936 | 1260000 |
| 3 | 5 | B | 171056 | 11.087 | 3200200 | 3200500 | 1259923 | 1260000 |
| 3 | 6 | A | 178113.25 | 10.881 | 3033800 | 3034100 | 1259968 | 1260000 |
| 4 | 7 | A | 175561.75 | 11.071 | 3383300 | 3383600 | 1259928 | 1259984 |
| 4 | 8 | B | 172200 | 11.222 | 3320200 | 3320500 | 1259952 | 1260000 |
| 5 | 9 | B | 169734.25 | 11.317 | 3398600 | 3398900 | 1259914 | 1259992 |
| 5 | 10 | A | 170250 | 11.032 | 3196300 | 3196600 | 1259965 | 1260000 |
| 6 | 11 | A | 176945 | 10.992 | 3116500 | 3116800 | 1259952 | 1259984 |
| 6 | 12 | B | 177563.25 | 10.968 | 3102300 | 3102600 | 1259984 | 1260000 |
| 7 | 13 | A | 151808.5 | 11.302 | 3789100 | 3789300 | 1259952 | 1260000 |
| 7 | 14 | B | 175637.5 | 11.103 | 3172200 | 3172500 | 1259952 | 1260000 |
| 8 | 15 | B | 174130.5 | 10.968 | 3109500 | 3109700 | 1259945 | 1260000 |
| 8 | 16 | A | 177025 | 11.032 | 3070800 | 3071100 | 1259929 | 1260000 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 8.669 | 0.854 | 8.844 | 0.000 | no |
| 2 | 0.152 | 1.009 | 3.193 | 0.000 | yes |
| 3 | 4.042 | 1.879 | 5.338 | 0.000 | no |
| 4 | 1.933 | 1.353 | 1.882 | 0.001 | no |
| 5 | 0.303 | 2.557 | 6.134 | 0.001 | yes |
| 6 | 0.349 | 0.217 | 0.457 | 0.001 | yes |
| 7 | 14.554 | 1.771 | 17.720 | 0.000 | no |
| 8 | 1.649 | 0.577 | 1.249 | 0.000 | no |
| Median | 1.791 | 1.181 | 4.265 | 0.000 | — |
| Maximum | 14.554 | 2.557 | 17.720 | 0.001 | 3/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
