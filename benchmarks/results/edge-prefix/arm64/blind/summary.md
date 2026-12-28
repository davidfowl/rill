# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `c9c33547dc422581bce87ef69cc3c0b403abf0ae4617c0e716c54285c8d2a8a6`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 307807.25 | 6.119 | 93985 | 94143 | 1259822 | 1259961 |
| 1 | 2 | B | 305261.5 | 6.095 | 138800 | 139000 | 1259811 | 1259968 |
| 2 | 3 | A | 304972 | 6.135 | 127300 | 127500 | 1259911 | 1260000 |
| 2 | 4 | B | 308410.75 | 6.087 | 89639 | 89806 | 1259905 | 1260000 |
| 3 | 5 | A | 296586 | 6.230 | 246700 | 246900 | 1259845 | 1259952 |
| 3 | 6 | B | 311411.75 | 6.063 | 53793 | 53942 | 1259879 | 1259968 |
| 4 | 7 | B | 312918 | 6.032 | 40115 | 40264 | 1259890 | 1260000 |
| 4 | 8 | A | 286299.75 | 6.016 | 394600 | 394800 | 1259865 | 1259968 |
| 5 | 9 | B | 314290.5 | 6.048 | 24287 | 24436 | 1259887 | 1259997 |
| 5 | 10 | A | 284034.5 | 6.000 | 427800 | 428000 | 1259850 | 1259968 |
| 6 | 11 | B | 285033.25 | 6.024 | 415100 | 415300 | 1259845 | 1259984 |
| 6 | 12 | A | 282051 | 6.000 | 454500 | 454700 | 1259865 | 1259969 |
| 7 | 13 | B | 306380.25 | 6.127 | 122000 | 122100 | 1259865 | 1259968 |
| 7 | 14 | A | 286855.75 | 5.984 | 386100 | 386300 | 1259892 | 1260000 |
| 8 | 15 | A | 314984.25 | 6.008 | 16712 | 16861 | 894155 | 917850 |
| 8 | 16 | B | 314982.5 | 5.968 | 13911 | 14061 | 461200 | 473871 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.830 | 0.390 | 38.480 | 0.001 | no |
| 2 | 1.121 | 0.779 | 34.692 | 0.000 | no |
| 3 | 4.877 | 2.711 | 128.279 | 0.001 | no |
| 4 | 8.884 | 0.264 | 162.981 | 0.003 | no |
| 5 | 10.114 | 0.791 | 178.396 | 0.002 | no |
| 6 | 1.052 | 0.396 | 9.057 | 0.001 | no |
| 7 | 6.582 | 2.359 | 103.934 | 0.003 | no |
| 8 | 0.001 | 0.663 | 18.110 | 35.236 | no |
| Median | 2.999 | 0.721 | 71.207 | 0.002 | — |
| Maximum | 10.114 | 2.711 | 178.396 | 35.236 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

4/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
