# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `62ce86ae65536e8c08a36f8ed6d0ab71cc681d41faa2aa2f43477af68ff605d0`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 235096.5 | 7.992 | 1336100 | 1336300 | 1259858 | 1259984 |
| 1 | 2 | B | 235849.5 | 8.008 | 1354800 | 1355000 | 1259932 | 1260000 |
| 2 | 3 | B | 235457.75 | 8.016 | 1324900 | 1325100 | 1259923 | 1260000 |
| 2 | 4 | A | 235753.5 | 8.008 | 1329000 | 1329200 | 1259829 | 1259989 |
| 3 | 5 | B | 239961.25 | 7.897 | 1239700 | 1239900 | 1259852 | 1259984 |
| 3 | 6 | A | 236588 | 8.000 | 1296400 | 1296600 | 1259917 | 1260000 |
| 4 | 7 | A | 237168.25 | 8.008 | 1315300 | 1315500 | 1259911 | 1260000 |
| 4 | 8 | B | 234215 | 8.016 | 1344400 | 1344600 | 1259908 | 1260000 |
| 5 | 9 | A | 237615.75 | 7.968 | 1292400 | 1292600 | 1259898 | 1260000 |
| 5 | 10 | B | 236169.25 | 8.016 | 1320000 | 1320200 | 1259903 | 1260000 |
| 6 | 11 | B | 236874.75 | 7.984 | 1317100 | 1317300 | 1259909 | 1260000 |
| 6 | 12 | A | 237004.25 | 7.992 | 1298100 | 1298300 | 1259857 | 1259984 |
| 7 | 13 | A | 235677.25 | 7.992 | 1331600 | 1331800 | 1259905 | 1260000 |
| 7 | 14 | B | 237294.75 | 7.992 | 1293400 | 1293600 | 1259925 | 1260000 |
| 8 | 15 | B | 235286.25 | 8.000 | 1323000 | 1323200 | 1259883 | 1260000 |
| 8 | 16 | A | 237224.25 | 8.008 | 1293000 | 1293200 | 1259898 | 1259984 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.320 | 0.198 | 1.390 | 0.001 | yes |
| 2 | 0.126 | 0.099 | 0.309 | 0.001 | yes |
| 3 | 1.416 | 1.298 | 4.471 | 0.001 | no |
| 4 | 1.253 | 0.099 | 2.188 | 0.000 | no |
| 5 | 0.611 | 0.596 | 2.113 | 0.000 | yes |
| 6 | 0.055 | 0.099 | 1.453 | 0.001 | yes |
| 7 | 0.684 | 0.000 | 2.910 | 0.000 | yes |
| 8 | 0.820 | 0.099 | 2.293 | 0.001 | yes |
| Median | 0.647 | 0.099 | 2.150 | 0.001 | — |
| Maximum | 1.416 | 1.298 | 4.471 | 0.001 | 6/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
