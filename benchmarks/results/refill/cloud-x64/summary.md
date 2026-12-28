# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `92de7ee60c529519a9664bc0dc77a99ea0dd3ab229b02619dec2dab20b5b22d4`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 202365.25 | 7.214 | 2318600 | 2318700 | 1259968 | 1259969 |
| 1 | 2 | B | 183960 | 7.881 | 2865500 | 2865600 | 1259985 | 1259991 |
| 2 | 3 | B | 193978.25 | 7.548 | 2569500 | 2569600 | 1259952 | 1259977 |
| 2 | 4 | A | 189578.75 | 7.794 | 2753300 | 2753300 | 1259968 | 1259984 |
| 3 | 5 | B | 190617.5 | 7.595 | 2560800 | 2560900 | 1259981 | 1259984 |
| 3 | 6 | A | 190993 | 7.611 | 2554600 | 2554700 | 1259968 | 1259984 |
| 4 | 7 | A | 198485.75 | 7.484 | 2527300 | 2527400 | 1259985 | 1259996 |
| 4 | 8 | B | 193602.75 | 7.389 | 2378200 | 2378300 | 1259968 | 1259983 |
| 5 | 9 | B | 186093.5 | 7.722 | 2783600 | 2783600 | 1259975 | 1259984 |
| 5 | 10 | A | 174257.5 | 8.063 | 3129200 | 3129300 | 1259984 | 1260000 |
| 6 | 11 | A | 167236.5 | 8.310 | 3486400 | 3486500 | 1259984 | 1260000 |
| 6 | 12 | B | 160451.25 | 8.381 | 3617200 | 3617300 | 1259983 | 1259984 |
| 7 | 13 | B | 178214.5 | 7.968 | 3154200 | 3154400 | 1259984 | 1260000 |
| 7 | 14 | A | 187544.5 | 7.611 | 2714800 | 2714900 | 1259972 | 1259984 |
| 8 | 15 | A | 141401.75 | 9.516 | 4812800 | 4812900 | 1259984 | 1260000 |
| 8 | 16 | B | 146964.5 | 9.683 | 4621300 | 4621400 | 1259995 | 1260000 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 9.528 | 8.833 | 21.098 | 0.002 | no |
| 2 | 2.294 | 3.207 | 6.902 | 0.001 | no |
| 3 | 0.197 | 0.209 | 0.242 | 0.000 | yes |
| 4 | 2.491 | 1.281 | 6.079 | 0.001 | no |
| 5 | 6.569 | 4.324 | 11.693 | 0.001 | no |
| 6 | 4.141 | 0.856 | 3.683 | 0.001 | no |
| 7 | 5.102 | 4.585 | 14.976 | 0.001 | no |
| 8 | 3.858 | 1.736 | 4.060 | 0.000 | no |
| Median | 4.000 | 2.472 | 6.490 | 0.001 | — |
| Maximum | 9.528 | 8.833 | 21.098 | 0.002 | 1/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
