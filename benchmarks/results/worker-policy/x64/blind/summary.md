# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `7987a1e6933e1c3d90a98c909c6cbe0e945dafbd78021a2dd3a653eade70ec07`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 174067.75 | 10.667 | 3285900 | 3286100 | 1259934 | 1260000 |
| 1 | 2 | A | 194681.75 | 9.714 | 2447200 | 2447300 | 1259945 | 1260000 |
| 2 | 3 | B | 205727 | 9.524 | 2246500 | 2246700 | 1259934 | 1259984 |
| 2 | 4 | A | 198995.5 | 9.833 | 2566400 | 2566600 | 1259936 | 1259970 |
| 3 | 5 | A | 176639 | 10.357 | 3080100 | 3080300 | 1259916 | 1260000 |
| 3 | 6 | B | 175431.5 | 10.468 | 3119300 | 3119500 | 1259943 | 1260000 |
| 4 | 7 | A | 175468.25 | 10.397 | 3105400 | 3105600 | 1259944 | 1259996 |
| 4 | 8 | B | 179796.25 | 9.960 | 2701100 | 2701300 | 1259942 | 1260000 |
| 5 | 9 | B | 207435.5 | 9.373 | 2120800 | 2121000 | 1259924 | 1260000 |
| 5 | 10 | A | 197630.75 | 9.476 | 2238700 | 2238800 | 1259931 | 1260000 |
| 6 | 11 | B | 207624.25 | 9.310 | 2081900 | 2082100 | 1259934 | 1260000 |
| 6 | 12 | A | 199432.5 | 9.611 | 2329100 | 2329200 | 1259906 | 1260000 |
| 7 | 13 | A | 201603.25 | 9.429 | 2190500 | 2190700 | 1259980 | 1259984 |
| 7 | 14 | B | 207966.75 | 9.270 | 2022400 | 2022600 | 1259930 | 1260000 |
| 8 | 15 | A | 205781.25 | 9.341 | 2091200 | 2091400 | 1259931 | 1260000 |
| 8 | 16 | B | 207337.25 | 9.278 | 2060500 | 2060600 | 1259932 | 1260000 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 11.180 | 9.346 | 29.260 | 0.000 | no |
| 2 | 3.326 | 3.198 | 13.292 | 0.001 | no |
| 3 | 0.686 | 1.067 | 1.265 | 0.000 | yes |
| 4 | 2.436 | 4.288 | 13.925 | 0.000 | no |
| 5 | 4.841 | 1.095 | 5.404 | 0.000 | no |
| 6 | 4.025 | 3.188 | 11.203 | 0.000 | no |
| 7 | 3.107 | 1.698 | 7.979 | 0.001 | no |
| 8 | 0.753 | 0.682 | 1.484 | 0.000 | yes |
| Median | 3.217 | 2.443 | 9.591 | 0.000 | — |
| Maximum | 11.180 | 9.346 | 29.260 | 0.001 | 2/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
