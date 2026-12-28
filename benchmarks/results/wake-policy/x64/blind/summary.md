# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `d796de4a51dc65ef920452686762ce7b5f7c427c37eba5a4a1e0421188d4b7a9`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 178229.75 | 10.524 | 3007800 | 3008100 | 1259952 | 1260000 |
| 1 | 2 | B | 179325 | 10.667 | 3010700 | 3010900 | 1259967 | 1260000 |
| 2 | 3 | B | 179568.75 | 10.643 | 2988400 | 2988700 | 1259942 | 1259984 |
| 2 | 4 | A | 177059 | 10.738 | 3087300 | 3087600 | 1259952 | 1260000 |
| 3 | 5 | B | 175005 | 10.810 | 3143400 | 3143700 | 1259937 | 1260000 |
| 3 | 6 | A | 176595 | 10.746 | 3050100 | 3050300 | 1259934 | 1260000 |
| 4 | 7 | A | 176115.75 | 10.706 | 3052400 | 3052700 | 1259937 | 1259984 |
| 4 | 8 | B | 179436.5 | 10.810 | 3493300 | 3493500 | 1259982 | 1260000 |
| 5 | 9 | A | 173646 | 10.794 | 3145800 | 3146100 | 1259952 | 1260000 |
| 5 | 10 | B | 176411.75 | 10.706 | 3035000 | 3035300 | 1259944 | 1260000 |
| 6 | 11 | B | 181969.75 | 10.532 | 2871000 | 2871200 | 1259928 | 1259984 |
| 6 | 12 | A | 181854.5 | 10.532 | 2891200 | 2891400 | 1259956 | 1259984 |
| 7 | 13 | B | 179282 | 10.619 | 2965300 | 2965500 | 1260000 | 1260000 |
| 7 | 14 | A | 157662 | 10.754 | 3452700 | 3453000 | 1259937 | 1260000 |
| 8 | 15 | A | 175840 | 10.738 | 3098000 | 3098400 | 1259952 | 1260000 |
| 8 | 16 | B | 173589 | 10.778 | 3121000 | 3121200 | 1259953 | 1260000 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.613 | 1.348 | 0.093 | 0.000 | yes |
| 2 | 1.407 | 0.891 | 3.255 | 0.001 | no |
| 3 | 0.904 | 0.589 | 3.016 | 0.000 | yes |
| 4 | 1.868 | 0.959 | 13.467 | 0.001 | no |
| 5 | 1.580 | 0.812 | 3.585 | 0.000 | no |
| 6 | 0.063 | 0.000 | 0.701 | 0.000 | yes |
| 7 | 12.833 | 1.263 | 15.190 | 0.000 | no |
| 8 | 1.288 | 0.369 | 0.733 | 0.000 | no |
| Median | 1.348 | 0.851 | 3.136 | 0.000 | — |
| Maximum | 12.833 | 1.348 | 15.190 | 0.001 | 3/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
