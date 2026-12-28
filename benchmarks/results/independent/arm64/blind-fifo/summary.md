# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `2afd33658a711b5314e4781a8a8d4ca9bbf5ea67b525039bb86d8500600cdd9f`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 275531 | 5.944 | 568400 | 568600 | 1259915 | 1259968 |
| 1 | 2 | B | 307695 | 5.921 | 94110 | 94260 | 1259853 | 1259952 |
| 2 | 3 | A | 297189.25 | 5.929 | 227600 | 227800 | 1259892 | 1259968 |
| 2 | 4 | B | 302860 | 5.889 | 155700 | 155800 | 1259925 | 1259968 |
| 3 | 5 | A | 303740.25 | 5.905 | 147300 | 147500 | 1259895 | 1259968 |
| 3 | 6 | B | 289866.25 | 6.032 | 342300 | 342500 | 1259897 | 1259968 |
| 4 | 7 | A | 307894.5 | 5.849 | 120500 | 120700 | 1259894 | 1259968 |
| 4 | 8 | B | 266076 | 5.952 | 724200 | 724400 | 1259844 | 1259952 |
| 5 | 9 | B | 307735.5 | 5.841 | 92908 | 93057 | 1259831 | 1259952 |
| 5 | 10 | A | 296990.75 | 5.921 | 233800 | 233900 | 1259829 | 1259952 |
| 6 | 11 | B | 287269.75 | 6.040 | 359500 | 359700 | 1259903 | 1259968 |
| 6 | 12 | A | 303481 | 5.897 | 147900 | 148000 | 1259853 | 1259968 |
| 7 | 13 | B | 272011.25 | 5.952 | 622500 | 622700 | 1259929 | 1259968 |
| 7 | 14 | A | 300910.25 | 5.913 | 185300 | 185500 | 1259785 | 1259952 |
| 8 | 15 | B | 312695.25 | 5.889 | 33796 | 33948 | 1259900 | 1259968 |
| 8 | 16 | A | 303203.5 | 5.889 | 151300 | 151500 | 1259881 | 1259968 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 11.030 | 0.401 | 143.119 | 0.001 | no |
| 2 | 1.890 | 0.672 | 37.539 | 0.000 | no |
| 3 | 4.674 | 2.128 | 79.592 | 0.000 | no |
| 4 | 14.572 | 1.748 | 142.871 | 0.001 | no |
| 5 | 3.554 | 1.350 | 86.154 | 0.000 | no |
| 6 | 5.488 | 2.394 | 83.396 | 0.000 | no |
| 7 | 10.088 | 0.669 | 108.191 | 0.001 | no |
| 8 | 3.082 | 0.000 | 126.776 | 0.000 | no |
| Median | 5.081 | 1.011 | 97.172 | 0.000 | — |
| Maximum | 14.572 | 2.394 | 143.119 | 0.001 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

1/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
