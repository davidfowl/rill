# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `ba7f9b03dc4ca2a67923135c1c558084b3c6d2e3dafdccdeb59acd0bcd18517a`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 188807.5 | 8.389 | 2680100 | 2680200 | 1259931 | 1259941 |
| 1 | 2 | A | 189311.25 | 8.317 | 2579200 | 2579300 | 1259909 | 1259924 |
| 2 | 3 | A | 194787 | 8.143 | 2475700 | 2475800 | 1259932 | 1259959 |
| 2 | 4 | B | 200712 | 8.016 | 2311200 | 2311300 | 1259918 | 1259946 |
| 3 | 5 | A | 189163 | 8.294 | 2554600 | 2554700 | 1259931 | 1259937 |
| 3 | 6 | B | 191872.5 | 8.254 | 2502200 | 2502300 | 1259963 | 1259973 |
| 4 | 7 | A | 195289.25 | 8.103 | 2372100 | 2372200 | 1259902 | 1259912 |
| 4 | 8 | B | 192312.25 | 8.190 | 2480600 | 2480700 | 1259921 | 1259952 |
| 5 | 9 | B | 198805.5 | 8.024 | 2325300 | 2325400 | 1259902 | 1259915 |
| 5 | 10 | A | 191532.75 | 8.198 | 2527900 | 2528000 | 1259899 | 1259908 |
| 6 | 11 | B | 198146.5 | 8.024 | 2303700 | 2303800 | 1259907 | 1259952 |
| 6 | 12 | A | 197678.75 | 8.063 | 2359500 | 2359500 | 1259946 | 1259952 |
| 7 | 13 | B | 196839.5 | 7.952 | 2328600 | 2328700 | 1259850 | 1259858 |
| 7 | 14 | A | 197542.75 | 8.032 | 2346300 | 2346300 | 1259955 | 1259968 |
| 8 | 15 | A | 197202.5 | 8.095 | 2351800 | 2351900 | 1259886 | 1259930 |
| 8 | 16 | B | 195209.25 | 8.143 | 2400000 | 2400000 | 1259946 | 1259952 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.266 | 0.855 | 3.837 | 0.001 | yes |
| 2 | 2.996 | 1.572 | 6.873 | 0.001 | no |
| 3 | 1.422 | 0.480 | 2.072 | 0.003 | no |
| 4 | 1.536 | 1.072 | 4.472 | 0.003 | no |
| 5 | 3.726 | 2.153 | 8.349 | 0.001 | no |
| 6 | 0.236 | 0.493 | 2.389 | 0.000 | yes |
| 7 | 0.357 | 0.993 | 0.753 | 0.009 | yes |
| 8 | 1.016 | 0.587 | 2.024 | 0.002 | no |
| Median | 1.219 | 0.924 | 3.113 | 0.002 | — |
| Maximum | 3.726 | 2.153 | 8.349 | 0.009 | 3/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
