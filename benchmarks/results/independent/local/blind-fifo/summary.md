# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `f48dfe0aef0a545581cb94f50245f1784d55e525d8d3cd80b4ea34cd03b321ca`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 314984.25 | 4.286 | 87377 | 87524 | 276135 | 282254 |
| 1 | 2 | A | 314984 | 4.119 | 20953 | 21103 | 51293 | 54699 |
| 2 | 3 | B | 314984.5 | 4.254 | 32786 | 32925 | 148028 | 157649 |
| 2 | 4 | A | 314984 | 4.206 | 15052 | 15197 | 43468 | 46686 |
| 3 | 5 | A | 314988.25 | 3.579 | 632 | 816 | 14370 | 18333 |
| 3 | 6 | B | 314988.25 | 3.603 | 293 | 453 | 7186 | 10704 |
| 4 | 7 | B | 314988.25 | 3.421 | 873 | 1023 | 16271 | 19198 |
| 4 | 8 | A | 314988.5 | 3.500 | 296 | 489 | 9785 | 12425 |
| 5 | 9 | B | 314984.25 | 3.627 | 407 | 579 | 9924 | 15617 |
| 5 | 10 | A | 312706.25 | 3.675 | 25857 | 25964 | 59804 | 64188 |
| 6 | 11 | A | 314984.25 | 3.524 | 5522 | 5768 | 31370 | 36660 |
| 6 | 12 | B | 314984.5 | 4.341 | 49934 | 50087 | 177130 | 194457 |
| 7 | 13 | A | 314984.25 | 3.810 | 338 | 488 | 6240 | 12041 |
| 7 | 14 | B | 314984.25 | 3.690 | 9089 | 9225 | 47584 | 53808 |
| 8 | 15 | A | 314984 | 3.754 | 7147 | 7313 | 36793 | 42847 |
| 8 | 16 | B | 314988 | 3.667 | 261 | 412 | 2944 | 7231 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 3.966 | 122.292 | 18.060 | no |
| 2 | 0.000 | 1.126 | 73.679 | 8.807 | no |
| 3 | 0.000 | 0.663 | 57.210 | 0.605 | no |
| 4 | 0.000 | 2.294 | 70.635 | 0.538 | no |
| 5 | 0.726 | 1.304 | 191.275 | 3.855 | no |
| 6 | 0.000 | 20.787 | 158.693 | 12.524 | no |
| 7 | 0.000 | 3.175 | 179.903 | 3.315 | no |
| 8 | 0.001 | 2.353 | 178.667 | 2.827 | no |
| Median | 0.000 | 2.323 | 140.492 | 3.585 | — |
| Maximum | 0.726 | 20.787 | 191.275 | 18.060 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

16/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
