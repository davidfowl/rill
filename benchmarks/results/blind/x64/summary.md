# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `173e7807fed05c2a7c8bbbc5fd81ad98d1a3776b76a2ae070ee49b63fa3d502b`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 314992 | 4.675 | 34727 | 34778 | 178231 | 180172 |
| 1 | 2 | A | 314960.25 | 4.690 | 4438 | 4485 | 58144 | 58976 |
| 2 | 3 | A | 314992 | 4.706 | 3678 | 3727 | 48348 | 49131 |
| 2 | 4 | B | 314993 | 4.722 | 4151 | 4198 | 57475 | 58750 |
| 3 | 5 | A | 314992.25 | 4.722 | 3995 | 4037 | 44060 | 44807 |
| 3 | 6 | B | 314993 | 4.698 | 3445 | 3489 | 48652 | 49872 |
| 4 | 7 | B | 314992.25 | 4.698 | 3793 | 3839 | 56618 | 57550 |
| 4 | 8 | A | 314992 | 4.690 | 3304 | 3368 | 65292 | 66984 |
| 5 | 9 | B | 314992 | 4.698 | 3669 | 3718 | 47619 | 48413 |
| 5 | 10 | A | 314992.25 | 4.683 | 3544 | 3591 | 43580 | 44652 |
| 6 | 11 | A | 314992.25 | 4.706 | 3857 | 3903 | 49561 | 50494 |
| 6 | 12 | B | 314992 | 4.706 | 5383 | 5431 | 54647 | 55375 |
| 7 | 13 | B | 314992.25 | 4.706 | 5050 | 5096 | 65198 | 66077 |
| 7 | 14 | A | 314992 | 4.698 | 4650 | 4694 | 51178 | 52301 |
| 8 | 15 | A | 314863.75 | 4.683 | 4327 | 4373 | 52502 | 53369 |
| 8 | 16 | B | 314992.5 | 4.690 | 3428 | 3474 | 47167 | 48609 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.010 | 0.339 | 154.308 | 9.619 | no |
| 2 | 0.000 | 0.337 | 11.886 | 0.763 | no |
| 3 | 0.000 | 0.505 | 14.563 | 0.402 | no |
| 4 | 0.000 | 0.169 | 13.071 | 0.749 | no |
| 5 | 0.000 | 0.338 | 3.475 | 0.298 | yes |
| 6 | 0.000 | 0.000 | 32.741 | 0.387 | no |
| 7 | 0.000 | 0.169 | 8.212 | 1.093 | no |
| 8 | 0.041 | 0.169 | 22.913 | 0.378 | no |
| Median | 0.000 | 0.253 | 13.817 | 0.575 | — |
| Maximum | 0.041 | 0.505 | 154.308 | 9.619 | 1/8 |

At least one identical-binary pair exceeded a repeatability budget.
