# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `561c941cbde46c0e8f3766b067d775321cf2aade993cf1b78b8388150dcb3177`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 282864.75 | 5.794 | 440500 | 440700 | 1259895 | 1259968 |
| 1 | 2 | B | 314980.25 | 5.778 | 37965 | 38113 | 539012 | 544978 |
| 2 | 3 | A | 312756.75 | 5.841 | 61897 | 62046 | 1259806 | 1259968 |
| 2 | 4 | B | 285397 | 5.770 | 403700 | 403900 | 1259808 | 1259948 |
| 3 | 5 | B | 290316 | 5.730 | 329300 | 329400 | 1259698 | 1259968 |
| 3 | 6 | A | 290822 | 5.698 | 330100 | 330300 | 1259871 | 1259968 |
| 4 | 7 | A | 285401 | 5.778 | 407300 | 407400 | 1259830 | 1259952 |
| 4 | 8 | B | 278251.75 | 5.849 | 505500 | 505600 | 1259892 | 1259968 |
| 5 | 9 | A | 282919.5 | 5.802 | 437900 | 438000 | 1259867 | 1259968 |
| 5 | 10 | B | 278368 | 5.873 | 519000 | 519200 | 1259904 | 1259968 |
| 6 | 11 | B | 272917.5 | 5.913 | 608400 | 608600 | 1259939 | 1259968 |
| 6 | 12 | A | 282679.75 | 5.849 | 448500 | 448700 | 1259949 | 1259984 |
| 7 | 13 | B | 280407.25 | 5.841 | 494700 | 494800 | 1259863 | 1259947 |
| 7 | 14 | A | 309669.25 | 5.857 | 70920 | 71069 | 1259911 | 1259968 |
| 8 | 15 | B | 312674.25 | 5.810 | 45595 | 45744 | 1259917 | 1259968 |
| 8 | 16 | A | 281353 | 5.849 | 488600 | 488800 | 1259861 | 1259936 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 10.744 | 0.274 | 168.160 | 56.745 | no |
| 2 | 9.148 | 1.230 | 146.735 | 0.002 | no |
| 3 | 0.174 | 0.556 | 0.273 | 0.000 | yes |
| 4 | 2.537 | 1.229 | 21.512 | 0.001 | no |
| 5 | 1.622 | 1.224 | 16.966 | 0.000 | no |
| 6 | 3.514 | 1.080 | 30.247 | 0.001 | no |
| 7 | 9.918 | 0.271 | 149.763 | 0.002 | no |
| 8 | 10.545 | 0.681 | 165.770 | 0.003 | no |
| Median | 6.331 | 0.880 | 88.491 | 0.001 | — |
| Maximum | 10.744 | 1.230 | 168.160 | 56.745 | 1/8 |

At least one identical-binary pair exceeded a repeatability budget.

3/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
