# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `a8909306fcc002e98aa8f55ec9dc55dc6b2a7890abfd31743d93ba31011c63fa`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 232796.25 | 7.310 | 1360800 | 1360900 | 1259908 | 1259969 |
| 1 | 2 | B | 231997.5 | 7.254 | 1380600 | 1380800 | 1259945 | 1259984 |
| 2 | 3 | A | 236220.75 | 7.214 | 1309400 | 1309600 | 1259967 | 1259990 |
| 2 | 4 | B | 236228.5 | 7.270 | 1328700 | 1328900 | 1259903 | 1259984 |
| 3 | 5 | B | 233190 | 7.246 | 1361600 | 1361800 | 1259944 | 1259984 |
| 3 | 6 | A | 237428 | 7.238 | 1296500 | 1296700 | 1259922 | 1259976 |
| 4 | 7 | A | 231641.5 | 7.421 | 1425700 | 1425900 | 1259938 | 1259984 |
| 4 | 8 | B | 232029.25 | 7.317 | 1373800 | 1374000 | 1259959 | 1259984 |
| 5 | 9 | B | 231074 | 7.325 | 1442000 | 1442200 | 1259950 | 1259984 |
| 5 | 10 | A | 230673 | 7.413 | 1434500 | 1434700 | 1259865 | 1259968 |
| 6 | 11 | B | 232135.25 | 7.278 | 1405600 | 1405800 | 1259929 | 1259984 |
| 6 | 12 | A | 234207 | 7.246 | 1337500 | 1337700 | 1259906 | 1259984 |
| 7 | 13 | A | 242511 | 7.111 | 1190700 | 1190900 | 1259954 | 1259984 |
| 7 | 14 | B | 234019 | 7.238 | 1363700 | 1363900 | 1259943 | 1259984 |
| 8 | 15 | B | 239466 | 7.087 | 1242700 | 1242900 | 1259945 | 1259984 |
| 8 | 16 | A | 235485.5 | 7.167 | 1353700 | 1353900 | 1259937 | 1259984 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.344 | 0.763 | 1.452 | 0.001 | yes |
| 2 | 0.003 | 0.767 | 1.463 | 0.000 | yes |
| 3 | 1.801 | 0.110 | 4.897 | 0.001 | no |
| 4 | 0.167 | 1.400 | 3.707 | 0.000 | yes |
| 5 | 0.174 | 1.185 | 0.521 | 0.001 | yes |
| 6 | 0.889 | 0.437 | 4.964 | 0.000 | yes |
| 7 | 3.564 | 1.770 | 13.543 | 0.000 | no |
| 8 | 1.676 | 1.114 | 8.549 | 0.000 | no |
| Median | 0.616 | 0.940 | 4.302 | 0.000 | — |
| Maximum | 3.564 | 1.770 | 13.543 | 0.001 | 5/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
