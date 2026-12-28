# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `9d3bf078653639070544709c8a247f05707caa63b26f45c988c850b9e1be099b`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 203381.5 | 9.603 | 2078500 | 2078800 | 1259918 | 1260000 |
| 1 | 2 | A | 201495 | 9.659 | 2153500 | 2153700 | 1259951 | 1260000 |
| 2 | 3 | B | 207291 | 9.659 | 2097600 | 2097800 | 1259952 | 1260000 |
| 2 | 4 | A | 197874.5 | 9.913 | 2404000 | 2404200 | 1259905 | 1259976 |
| 3 | 5 | B | 198941.5 | 9.905 | 2340200 | 2340400 | 1259898 | 1260000 |
| 3 | 6 | A | 209962.5 | 9.627 | 2058200 | 2058400 | 1259935 | 1259984 |
| 4 | 7 | A | 219106 | 9.325 | 1714600 | 1714800 | 1259886 | 1260000 |
| 4 | 8 | B | 213399.5 | 9.397 | 1887500 | 1887800 | 1259872 | 1259984 |
| 5 | 9 | A | 215129.5 | 9.365 | 1808600 | 1808800 | 1259940 | 1260000 |
| 5 | 10 | B | 198446 | 9.849 | 2323800 | 2324100 | 1259944 | 1260000 |
| 6 | 11 | B | 195700.5 | 9.865 | 2373600 | 2373900 | 1259948 | 1260000 |
| 6 | 12 | A | 197227.5 | 9.921 | 2353900 | 2354200 | 1259926 | 1259984 |
| 7 | 13 | A | 198777.25 | 9.849 | 2324000 | 2324200 | 1259951 | 1260000 |
| 7 | 14 | B | 198650 | 9.857 | 2352100 | 2352400 | 1259920 | 1260000 |
| 8 | 15 | A | 193438.75 | 10.040 | 2466200 | 2466400 | 1259950 | 1260000 |
| 8 | 16 | B | 212392.5 | 9.508 | 1957400 | 1957700 | 1259883 | 1259984 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.932 | 0.577 | 3.539 | 0.000 | yes |
| 2 | 4.648 | 2.595 | 13.612 | 0.002 | no |
| 3 | 5.391 | 2.844 | 12.822 | 0.001 | no |
| 4 | 2.639 | 0.763 | 9.604 | 0.001 | no |
| 5 | 8.068 | 5.039 | 24.936 | 0.000 | no |
| 6 | 0.777 | 0.562 | 0.833 | 0.001 | yes |
| 7 | 0.064 | 0.081 | 1.206 | 0.000 | yes |
| 8 | 9.341 | 5.441 | 22.997 | 0.001 | no |
| Median | 3.644 | 1.679 | 11.213 | 0.001 | — |
| Maximum | 9.341 | 5.441 | 24.936 | 0.002 | 3/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
