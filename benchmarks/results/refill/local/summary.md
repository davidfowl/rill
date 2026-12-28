# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `45e789e7ecde15dc86b851a45cefe56bec5103977b2fdb9b6afdec54c56c3a9d`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 210170.5 | 5.937 | 1935700 | 1935700 | 1259965 | 1259968 |
| 1 | 2 | A | 215505.5 | 6.190 | 1941000 | 1941100 | 1259938 | 1259952 |
| 2 | 3 | A | 223612.75 | 5.881 | 1743500 | 1743600 | 1259996 | 1260000 |
| 2 | 4 | B | 217871 | 5.984 | 1812500 | 1812500 | 1259957 | 1259968 |
| 3 | 5 | A | 228486 | 6.127 | 1674000 | 1674100 | 1259906 | 1259922 |
| 3 | 6 | B | 211633.25 | 5.937 | 1887000 | 1887100 | 1259999 | 1260000 |
| 4 | 7 | B | 219521.25 | 5.754 | 1711300 | 1711300 | 1259934 | 1259943 |
| 4 | 8 | A | 234494.75 | 5.841 | 1593600 | 1593700 | 1259890 | 1259904 |
| 5 | 9 | B | 263378.25 | 4.929 | 743100 | 743200 | 1259958 | 1259968 |
| 5 | 10 | A | 235182 | 5.786 | 1484000 | 1484100 | 1259927 | 1259940 |
| 6 | 11 | B | 201926.5 | 7.048 | 2271200 | 2271300 | 1259991 | 1260000 |
| 6 | 12 | A | 240892.75 | 5.817 | 1515500 | 1515600 | 1259942 | 1259957 |
| 7 | 13 | A | 228860.25 | 5.587 | 1402500 | 1402600 | 1259984 | 1259998 |
| 7 | 14 | B | 220132.75 | 5.833 | 1567100 | 1567200 | 1259984 | 1260000 |
| 8 | 15 | A | 259402.25 | 5.437 | 1043200 | 1043300 | 1259952 | 1259968 |
| 8 | 16 | B | 244488.75 | 5.770 | 1112600 | 1112700 | 1259933 | 1259957 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 2.507 | 4.188 | 0.279 | 0.001 | no |
| 2 | 2.601 | 1.739 | 3.875 | 0.003 | no |
| 3 | 7.658 | 3.158 | 11.962 | 0.006 | no |
| 4 | 6.596 | 1.506 | 7.116 | 0.003 | no |
| 5 | 11.311 | 16.000 | 66.529 | 0.002 | no |
| 6 | 17.599 | 19.124 | 39.911 | 0.003 | no |
| 7 | 3.888 | 4.309 | 11.085 | 0.000 | no |
| 8 | 5.919 | 5.949 | 6.438 | 0.001 | no |
| Median | 6.258 | 4.249 | 9.101 | 0.002 | — |
| Maximum | 17.599 | 19.124 | 66.529 | 0.006 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
