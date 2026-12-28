# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `71fe99667e383f361ac5e098233418ee0e0829547b2c710aaa6e6c5df8146dff`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 173207 | 10.968 | 3170200 | 3170500 | 1259941 | 1260000 |
| 1 | 2 | A | 156899 | 11.008 | 3539200 | 3539500 | 1259920 | 1260000 |
| 2 | 3 | A | 173818 | 10.921 | 3179200 | 3179400 | 1259948 | 1260000 |
| 2 | 4 | B | 173602 | 10.960 | 3212100 | 3212300 | 1259951 | 1260000 |
| 3 | 5 | B | 173454.5 | 10.976 | 3194600 | 3194900 | 1259948 | 1260000 |
| 3 | 6 | A | 176823 | 10.929 | 3136800 | 3137100 | 1259948 | 1260000 |
| 4 | 7 | A | 174070 | 11.063 | 3534400 | 3534600 | 1259944 | 1259997 |
| 4 | 8 | B | 183537.5 | 10.611 | 2846200 | 2846400 | 1259936 | 1259984 |
| 5 | 9 | B | 186357.75 | 10.563 | 2735100 | 2735400 | 1259942 | 1260000 |
| 5 | 10 | A | 182309.75 | 10.627 | 2897100 | 2897400 | 1259952 | 1260000 |
| 6 | 11 | A | 184324.25 | 10.563 | 2782600 | 2782900 | 1259896 | 1259984 |
| 6 | 12 | B | 186230 | 10.484 | 2726600 | 2726900 | 1259984 | 1260000 |
| 7 | 13 | B | 184343.5 | 10.714 | 3280700 | 3281000 | 1259958 | 1260000 |
| 7 | 14 | A | 185998.5 | 10.492 | 2732400 | 2732600 | 1259940 | 1260000 |
| 8 | 15 | A | 185198.75 | 10.579 | 2759700 | 2760000 | 1259943 | 1260000 |
| 8 | 16 | B | 186213.75 | 10.508 | 2722500 | 2722700 | 1259906 | 1260000 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 9.880 | 0.361 | 10.999 | 0.000 | no |
| 2 | 0.124 | 0.363 | 1.029 | 0.000 | yes |
| 3 | 1.923 | 0.435 | 1.826 | 0.000 | no |
| 4 | 5.295 | 4.174 | 21.570 | 0.001 | no |
| 5 | 2.196 | 0.599 | 5.752 | 0.000 | no |
| 6 | 1.029 | 0.754 | 2.033 | 0.001 | no |
| 7 | 0.894 | 2.096 | 18.239 | 0.000 | no |
| 8 | 0.547 | 0.677 | 1.361 | 0.000 | yes |
| Median | 1.476 | 0.638 | 3.892 | 0.000 | — |
| Maximum | 9.880 | 4.174 | 21.570 | 0.001 | 2/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
