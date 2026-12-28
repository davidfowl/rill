# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `ae3a653c80ff421b6f32d22e9995132edba1e863f32427b7df1cd30dcc5adb30`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 199595.5 | 9.167 | 2315300 | 2315500 | 1259960 | 1259984 |
| 1 | 2 | B | 210013 | 8.730 | 2011700 | 2011900 | 1259951 | 1260000 |
| 2 | 3 | A | 199916.5 | 9.635 | 2343800 | 2343900 | 1260000 | 1260000 |
| 2 | 4 | B | 187776.25 | 9.397 | 2649600 | 2649700 | 1260000 | 1260000 |
| 3 | 5 | A | 201201.25 | 9.333 | 2288100 | 2288300 | 1259981 | 1259984 |
| 3 | 6 | B | 193060 | 9.675 | 2536300 | 2536500 | 1259930 | 1259984 |
| 4 | 7 | B | 203192 | 8.921 | 2132600 | 2132800 | 1259932 | 1259974 |
| 4 | 8 | A | 199480.75 | 8.794 | 2215700 | 2215900 | 1260000 | 1260000 |
| 5 | 9 | A | 208182.25 | 8.810 | 2049200 | 2049400 | 1259953 | 1260000 |
| 5 | 10 | B | 205305.75 | 8.929 | 2165600 | 2165700 | 1260000 | 1260000 |
| 6 | 11 | B | 206040.25 | 8.683 | 1955600 | 1955800 | 1260000 | 1260000 |
| 6 | 12 | A | 191524.75 | 9.214 | 2556200 | 2556400 | 1259947 | 1260000 |
| 7 | 13 | B | 199098 | 9.230 | 2381700 | 2381900 | 1260000 | 1260000 |
| 7 | 14 | A | 202610.25 | 8.778 | 2097300 | 2097500 | 1259920 | 1259968 |
| 8 | 15 | B | 213869.25 | 8.841 | 1887700 | 1887900 | 1259931 | 1259976 |
| 8 | 16 | A | 203935.25 | 8.786 | 2248600 | 2248800 | 1259926 | 1259984 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 5.087 | 4.878 | 14.032 | 0.001 | no |
| 2 | 6.263 | 2.502 | 12.248 | 0.000 | no |
| 3 | 4.130 | 3.591 | 10.289 | 0.000 | no |
| 4 | 1.843 | 1.434 | 3.822 | 0.002 | no |
| 5 | 1.391 | 1.342 | 5.518 | 0.000 | no |
| 6 | 7.302 | 5.942 | 26.621 | 0.000 | no |
| 7 | 1.749 | 5.024 | 12.698 | 0.003 | no |
| 8 | 4.755 | 0.630 | 17.449 | 0.001 | no |
| Median | 4.443 | 3.046 | 12.473 | 0.000 | — |
| Maximum | 7.302 | 5.942 | 26.621 | 0.003 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
