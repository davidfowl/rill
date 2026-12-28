# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `b2f64b01bacde214f4fb02aadf2da4b64d8fc6df82eb2e13ff83c1bd6092fd86`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 226518.5 | 8.127 | 1527400 | 1527600 | 1259871 | 1259984 |
| 1 | 2 | B | 229304 | 8.087 | 1475500 | 1475700 | 1259908 | 1260000 |
| 2 | 3 | B | 226626.75 | 8.159 | 1532500 | 1532700 | 1259926 | 1260000 |
| 2 | 4 | A | 231733.5 | 7.976 | 1433100 | 1433300 | 1259909 | 1260000 |
| 3 | 5 | B | 229232.25 | 8.079 | 1472200 | 1472400 | 1259967 | 1259986 |
| 3 | 6 | A | 227545 | 8.151 | 1547600 | 1547800 | 1259896 | 1260000 |
| 4 | 7 | A | 230127 | 8.127 | 1452800 | 1453000 | 1259874 | 1260000 |
| 4 | 8 | B | 229379.5 | 8.119 | 1481700 | 1481900 | 1259907 | 1260000 |
| 5 | 9 | A | 225080 | 8.151 | 1544300 | 1544600 | 1259927 | 1260000 |
| 5 | 10 | B | 228771.75 | 8.159 | 1487000 | 1487200 | 1259903 | 1259983 |
| 6 | 11 | B | 230179.25 | 8.079 | 1458300 | 1458500 | 1259916 | 1260000 |
| 6 | 12 | A | 234059.25 | 7.992 | 1395000 | 1395200 | 1259936 | 1260000 |
| 7 | 13 | A | 228908.25 | 8.111 | 1483700 | 1483900 | 1259840 | 1259994 |
| 7 | 14 | B | 228876.25 | 8.135 | 1496700 | 1496900 | 1259866 | 1260000 |
| 8 | 15 | B | 226702 | 8.183 | 1527700 | 1527900 | 1259855 | 1259996 |
| 8 | 16 | A | 228288.75 | 8.111 | 1499500 | 1499700 | 1259863 | 1260000 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 1.222 | 0.489 | 3.456 | 0.001 | no |
| 2 | 2.228 | 2.263 | 6.703 | 0.000 | no |
| 3 | 0.739 | 0.880 | 4.993 | 0.001 | yes |
| 4 | 0.325 | 0.098 | 1.969 | 0.000 | yes |
| 5 | 1.627 | 0.097 | 3.787 | 0.001 | no |
| 6 | 1.672 | 1.086 | 4.436 | 0.000 | no |
| 7 | 0.014 | 0.293 | 0.872 | 0.000 | yes |
| 8 | 0.697 | 0.877 | 1.863 | 0.000 | yes |
| Median | 0.980 | 0.683 | 3.621 | 0.000 | — |
| Maximum | 2.228 | 2.263 | 6.703 | 0.001 | 4/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
