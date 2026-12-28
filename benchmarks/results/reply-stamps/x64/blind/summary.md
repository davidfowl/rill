# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `9825bfe7fade7b31aa8c856677a998a2610a8478d2b88be73018182d1f2b38ac`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 252893 | 7.056 | 1030000 | 1030100 | 1259877 | 1259968 |
| 1 | 2 | B | 251522.25 | 7.087 | 989400 | 989600 | 1259895 | 1259952 |
| 2 | 3 | A | 250954.75 | 7.119 | 1007900 | 1008100 | 1259820 | 1259959 |
| 2 | 4 | B | 249904 | 7.183 | 1050600 | 1050700 | 1259999 | 1260000 |
| 3 | 5 | B | 251398 | 7.127 | 1028200 | 1028400 | 1259878 | 1259968 |
| 3 | 6 | A | 252905 | 7.056 | 988200 | 988400 | 1259902 | 1259968 |
| 4 | 7 | A | 253188.25 | 7.032 | 948700 | 948900 | 1259878 | 1259983 |
| 4 | 8 | B | 250811 | 7.095 | 999100 | 999300 | 1259915 | 1259984 |
| 5 | 9 | A | 252992.75 | 7.032 | 952400 | 952600 | 1259861 | 1259952 |
| 5 | 10 | B | 239418.25 | 7.262 | 1190300 | 1190500 | 1259906 | 1259984 |
| 6 | 11 | B | 252549.25 | 7.048 | 973700 | 973900 | 1259951 | 1259977 |
| 6 | 12 | A | 252649.25 | 7.024 | 956400 | 956600 | 1259870 | 1259952 |
| 7 | 13 | B | 250846.75 | 7.063 | 1005100 | 1005300 | 1259942 | 1259974 |
| 7 | 14 | A | 253803.75 | 7.056 | 966800 | 967000 | 1259822 | 1259977 |
| 8 | 15 | B | 246339.25 | 7.198 | 1078700 | 1078800 | 1259816 | 1259968 |
| 8 | 16 | A | 250546.75 | 7.087 | 1009100 | 1009300 | 1259910 | 1259984 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.544 | 0.449 | 4.010 | 0.001 | yes |
| 2 | 0.420 | 0.888 | 4.138 | 0.003 | yes |
| 3 | 0.598 | 1.007 | 3.967 | 0.000 | yes |
| 4 | 0.943 | 0.899 | 5.174 | 0.000 | yes |
| 5 | 5.513 | 3.220 | 22.201 | 0.003 | no |
| 6 | 0.040 | 0.338 | 1.792 | 0.002 | yes |
| 7 | 1.172 | 0.112 | 3.884 | 0.000 | no |
| 8 | 1.694 | 1.556 | 6.657 | 0.001 | no |
| Median | 0.771 | 0.893 | 4.074 | 0.001 | — |
| Maximum | 5.513 | 3.220 | 22.201 | 0.003 | 5/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
