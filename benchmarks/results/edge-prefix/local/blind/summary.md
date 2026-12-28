# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `c971ca90ca73588eed94cc07c22a0e1c90cea82eb9f74616bf32fbcdd193d711`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 314984.25 | 4.032 | 53037 | 53198 | 100909 | 109085 |
| 1 | 2 | A | 314984.25 | 3.873 | 4617 | 4761 | 50553 | 59240 |
| 2 | 3 | A | 314988 | 3.754 | 639 | 817 | 15418 | 22089 |
| 2 | 4 | B | 314976.25 | 3.889 | 38325 | 38462 | 208466 | 217198 |
| 3 | 5 | A | 314988 | 3.762 | 4875 | 5016 | 84060 | 95222 |
| 3 | 6 | B | 314984 | 3.738 | 1480 | 1627 | 34217 | 41311 |
| 4 | 7 | A | 314988 | 3.738 | 2441 | 2636 | 22115 | 26201 |
| 4 | 8 | B | 314920 | 3.397 | 214 | 372 | 4800 | 7065 |
| 5 | 9 | B | 314987.75 | 3.770 | 444 | 593 | 10778 | 16323 |
| 5 | 10 | A | 314984.25 | 4.119 | 5264 | 5383 | 91997 | 101196 |
| 6 | 11 | A | 314988 | 4.143 | 19385 | 19506 | 165078 | 173661 |
| 6 | 12 | B | 314988.25 | 3.627 | 952 | 1106 | 25257 | 30415 |
| 7 | 13 | B | 314984 | 4.000 | 621 | 781 | 17119 | 25119 |
| 7 | 14 | A | 314988 | 3.865 | 5824 | 5974 | 83551 | 88888 |
| 8 | 15 | B | 314984.25 | 3.897 | 1268 | 1418 | 32983 | 42237 |
| 8 | 16 | A | 314984.5 | 3.794 | 938 | 1091 | 25776 | 33285 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 4.016 | 167.142 | 3.956 | no |
| 2 | 0.004 | 3.531 | 191.680 | 15.485 | no |
| 3 | 0.001 | 0.635 | 102.032 | 4.279 | no |
| 4 | 0.022 | 9.566 | 150.532 | 1.519 | no |
| 5 | 0.001 | 8.853 | 160.308 | 6.736 | no |
| 6 | 0.000 | 13.279 | 178.537 | 11.369 | no |
| 7 | 0.001 | 3.431 | 153.753 | 5.061 | no |
| 8 | 0.000 | 2.683 | 26.066 | 0.710 | no |
| Median | 0.001 | 3.773 | 157.030 | 4.670 | — |
| Maximum | 0.022 | 13.279 | 191.680 | 15.485 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

16/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
