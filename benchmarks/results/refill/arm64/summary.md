# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `851b1ca8a0cf338425ecc69f001753d582e1bd8e2c16728803241a3c2e56a72f`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 314992.25 | 4.516 | 29863 | 29918 | 113311 | 114562 |
| 1 | 2 | A | 314993.75 | 4.484 | 1180 | 1229 | 32985 | 35215 |
| 2 | 3 | A | 314992.25 | 4.516 | 2051 | 2096 | 34173 | 35193 |
| 2 | 4 | B | 314992.25 | 4.516 | 1170 | 1212 | 19421 | 20096 |
| 3 | 5 | B | 314992.25 | 4.532 | 1751 | 1800 | 33968 | 34952 |
| 3 | 6 | A | 314935.5 | 4.556 | 1601 | 1648 | 32879 | 34424 |
| 4 | 7 | B | 314993.25 | 4.571 | 1430 | 1477 | 31295 | 32753 |
| 4 | 8 | A | 314992.25 | 4.524 | 1712 | 1759 | 33525 | 34410 |
| 5 | 9 | A | 314992 | 4.500 | 2261 | 2307 | 40802 | 42682 |
| 5 | 10 | B | 314966.5 | 4.548 | 1334 | 1377 | 24594 | 25948 |
| 6 | 11 | B | 314992.25 | 4.540 | 1045 | 1089 | 22852 | 24551 |
| 6 | 12 | A | 314992 | 4.556 | 1718 | 1761 | 22661 | 23204 |
| 7 | 13 | A | 314992.25 | 4.556 | 7627 | 7676 | 72410 | 73687 |
| 7 | 14 | B | 312974 | 4.675 | 108900 | 108900 | 363407 | 364776 |
| 8 | 15 | A | 314993.25 | 4.563 | 2130 | 2176 | 38862 | 40000 |
| 8 | 16 | B | 314992.5 | 4.627 | 2104 | 2152 | 57194 | 60432 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 0.705 | 184.217 | 6.297 | no |
| 2 | 0.000 | 0.000 | 53.446 | 1.198 | no |
| 3 | 0.018 | 0.524 | 8.817 | 0.042 | yes |
| 4 | 0.000 | 1.047 | 17.429 | 0.132 | no |
| 5 | 0.008 | 1.053 | 50.489 | 1.328 | no |
| 6 | 0.000 | 0.349 | 47.158 | 0.107 | no |
| 7 | 0.643 | 2.580 | 173.662 | 23.102 | no |
| 8 | 0.000 | 1.382 | 1.109 | 1.622 | no |
| Median | 0.000 | 0.876 | 48.823 | 1.263 | — |
| Maximum | 0.643 | 2.580 | 184.217 | 23.102 | 1/8 |

At least one identical-binary pair exceeded a repeatability budget.

16/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
