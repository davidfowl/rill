# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `48ca0b9bfb304761b8b1e7ccfd311a688b12bafc2b171c10a0fde12a91c0893b`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with ready-all verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 291547.75 | 5.976 | 310700 | 310900 | 1259938 | 1259968 |
| 1 | 2 | A | 295888.5 | 5.944 | 255300 | 255400 | 1259877 | 1259971 |
| 2 | 3 | B | 288474.5 | 6.040 | 353400 | 353600 | 1259923 | 1259968 |
| 2 | 4 | A | 287006.5 | 6.048 | 381100 | 381200 | 1259867 | 1259968 |
| 3 | 5 | A | 280739.25 | 6.159 | 496700 | 496900 | 1259912 | 1259968 |
| 3 | 6 | B | 277444 | 6.198 | 545300 | 545500 | 1259929 | 1259968 |
| 4 | 7 | A | 296955.5 | 5.960 | 240500 | 240700 | 1259902 | 1259968 |
| 4 | 8 | B | 306683.25 | 5.889 | 109000 | 109100 | 1259892 | 1259968 |
| 5 | 9 | A | 271199.75 | 6.000 | 647400 | 647500 | 1259840 | 1259968 |
| 5 | 10 | B | 293444.25 | 6.016 | 286800 | 286900 | 1259917 | 1259968 |
| 6 | 11 | A | 289124 | 6.063 | 356100 | 356200 | 1259826 | 1259961 |
| 6 | 12 | B | 295511 | 6.040 | 260000 | 260100 | 1259915 | 1259968 |
| 7 | 13 | B | 288152 | 6.040 | 364800 | 364900 | 1259909 | 1259968 |
| 7 | 14 | A | 289195.75 | 5.984 | 347000 | 347200 | 1259923 | 1259968 |
| 8 | 15 | B | 286991.5 | 6.024 | 386700 | 386800 | 1259926 | 1259968 |
| 8 | 16 | A | 286256.25 | 6.008 | 384300 | 384500 | 1259937 | 1259979 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 1.478 | 0.533 | 19.601 | 0.000 | no |
| 2 | 0.510 | 0.131 | 7.512 | 0.000 | yes |
| 3 | 1.181 | 0.642 | 9.325 | 0.000 | no |
| 4 | 3.223 | 1.206 | 75.243 | 0.000 | no |
| 5 | 7.879 | 0.264 | 77.183 | 0.000 | no |
| 6 | 2.185 | 0.393 | 31.186 | 0.001 | no |
| 7 | 0.362 | 0.924 | 4.971 | 0.000 | yes |
| 8 | 0.257 | 0.264 | 0.596 | 0.001 | yes |
| Median | 1.329 | 0.463 | 14.463 | 0.000 | — |
| Maximum | 7.879 | 1.206 | 77.183 | 0.001 | 3/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
