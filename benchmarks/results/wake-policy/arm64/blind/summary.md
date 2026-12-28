# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `e3f0ccace4704ae1d699cf85989c021b64d5a8630e5a081411943e8d2454b995`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 314988 | 3.159 | 71 | 175 | 368 | 511 |
| 1 | 2 | B | 314988.25 | 3.151 | 69 | 173 | 479 | 567 |
| 2 | 3 | A | 314988 | 3.183 | 71 | 176 | 400 | 582 |
| 2 | 4 | B | 314988.5 | 3.190 | 3897 | 4035 | 24096 | 24411 |
| 3 | 5 | A | 314988 | 3.151 | 70 | 173 | 384 | 477 |
| 3 | 6 | B | 314988.25 | 3.190 | 508 | 649 | 12707 | 15438 |
| 4 | 7 | B | 314988.25 | 3.159 | 69 | 173 | 351 | 440 |
| 4 | 8 | A | 314988 | 3.254 | 3341 | 3481 | 46592 | 48488 |
| 5 | 9 | B | 314988.25 | 3.143 | 69 | 172 | 366 | 454 |
| 5 | 10 | A | 314988 | 3.198 | 71 | 177 | 420 | 509 |
| 6 | 11 | B | 314988 | 3.190 | 72 | 179 | 416 | 558 |
| 6 | 12 | A | 314988 | 3.183 | 72 | 176 | 568 | 668 |
| 7 | 13 | B | 314988 | 3.183 | 71 | 177 | 434 | 724 |
| 7 | 14 | A | 314988 | 3.222 | 4126 | 4271 | 45958 | 48275 |
| 8 | 15 | A | 314988.25 | 3.190 | 72 | 176 | 433 | 607 |
| 8 | 16 | B | 314988.5 | 3.183 | 70 | 176 | 471 | 576 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 0.252 | 1.149 | 0.004 | yes |
| 2 | 0.000 | 0.249 | 183.282 | 1.891 | no |
| 3 | 0.000 | 1.252 | 115.815 | 1.187 | no |
| 4 | 0.000 | 2.970 | 181.062 | 3.813 | no |
| 5 | 0.000 | 1.752 | 2.865 | 0.004 | yes |
| 6 | 0.000 | 0.249 | 1.690 | 0.009 | yes |
| 7 | 0.000 | 1.239 | 184.083 | 3.774 | no |
| 8 | 0.000 | 0.249 | 0.000 | 0.002 | yes |
| Median | 0.000 | 0.745 | 59.340 | 0.598 | — |
| Maximum | 0.000 | 2.970 | 184.083 | 3.813 | 4/8 |

At least one identical-binary pair exceeded a repeatability budget.

16/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
