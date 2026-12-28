# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `db4179acbb5eeb2be1e72c7bf3b3b53f2a26c6b0dc0e498c968067348af90437`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 163204.5 | 9.690 | 3620700 | 3620800 | 1259956 | 1259968 |
| 1 | 2 | A | 166493.25 | 9.643 | 3500900 | 3501000 | 1259963 | 1259968 |
| 2 | 3 | B | 166393.25 | 9.690 | 3544800 | 3544900 | 1259973 | 1259984 |
| 2 | 4 | A | 163080.5 | 9.635 | 3559700 | 3559800 | 1259962 | 1259968 |
| 3 | 5 | B | 168939 | 9.579 | 3420200 | 3420300 | 1259962 | 1259968 |
| 3 | 6 | A | 169246.75 | 9.556 | 3439400 | 3439500 | 1259968 | 1259984 |
| 4 | 7 | A | 164572 | 9.611 | 3491700 | 3491800 | 1259967 | 1259983 |
| 4 | 8 | B | 171036.5 | 9.476 | 3306000 | 3306100 | 1259968 | 1259984 |
| 5 | 9 | A | 163624.25 | 9.595 | 3552900 | 3553100 | 1259964 | 1259971 |
| 5 | 10 | B | 170061.5 | 9.556 | 3390800 | 3390900 | 1259939 | 1259954 |
| 6 | 11 | A | 168920.75 | 9.532 | 3354700 | 3354700 | 1259942 | 1259953 |
| 6 | 12 | B | 171536.25 | 9.452 | 3296900 | 3297000 | 1259955 | 1259968 |
| 7 | 13 | A | 168184 | 9.548 | 3402000 | 3402100 | 1259970 | 1259984 |
| 7 | 14 | B | 170180.75 | 9.516 | 3384800 | 3384900 | 1259971 | 1259984 |
| 8 | 15 | B | 164047.5 | 9.738 | 3595300 | 3595400 | 1259968 | 1259984 |
| 8 | 16 | A | 167624.25 | 9.635 | 3471000 | 3471100 | 1259969 | 1259984 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 1.995 | 0.493 | 3.364 | 0.000 | no |
| 2 | 2.011 | 0.575 | 0.419 | 0.001 | no |
| 3 | 0.182 | 0.249 | 0.560 | 0.001 | yes |
| 4 | 3.852 | 1.414 | 5.463 | 0.000 | no |
| 5 | 3.858 | 0.414 | 4.672 | 0.001 | no |
| 6 | 1.536 | 0.836 | 1.735 | 0.001 | no |
| 7 | 1.180 | 0.333 | 0.507 | 0.000 | no |
| 8 | 2.157 | 1.065 | 3.518 | 0.000 | no |
| Median | 2.003 | 0.534 | 2.550 | 0.001 | — |
| Maximum | 3.858 | 1.414 | 5.463 | 0.001 | 1/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
