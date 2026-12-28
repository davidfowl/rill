# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `bdf8ee708af1f055712094d95e7ffefb68e1737450eb26520d72d550cac20f3d`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 202183.75 | 7.516 | 2166000 | 2166100 | 1259958 | 1259968 |
| 1 | 2 | B | 209154.75 | 7.333 | 1965300 | 1965400 | 1259956 | 1259968 |
| 2 | 3 | B | 201750.75 | 7.579 | 2223100 | 2223100 | 1259955 | 1259968 |
| 2 | 4 | A | 213823 | 7.302 | 1858800 | 1858900 | 1259957 | 1259968 |
| 3 | 5 | A | 216268.25 | 7.238 | 1805300 | 1805400 | 1259953 | 1259968 |
| 3 | 6 | B | 204595.75 | 7.421 | 2096700 | 2096800 | 1259920 | 1259962 |
| 4 | 7 | B | 217998.75 | 7.198 | 1767900 | 1767900 | 1259935 | 1259968 |
| 4 | 8 | A | 216660 | 7.127 | 1756500 | 1756500 | 1259955 | 1259968 |
| 5 | 9 | A | 215697.25 | 7.183 | 1880200 | 1880300 | 1259949 | 1259962 |
| 5 | 10 | B | 205679 | 7.270 | 2111200 | 2111300 | 1259954 | 1259968 |
| 6 | 11 | A | 215404 | 7.317 | 1835200 | 1835300 | 1259855 | 1259891 |
| 6 | 12 | B | 213747 | 7.341 | 1863800 | 1863900 | 1259877 | 1259917 |
| 7 | 13 | B | 207797 | 7.397 | 2051300 | 2051400 | 1259924 | 1259968 |
| 7 | 14 | A | 209834.75 | 7.302 | 2069100 | 2069100 | 1259960 | 1259968 |
| 8 | 15 | B | 208150.5 | 7.278 | 1992800 | 1992900 | 1259955 | 1259968 |
| 8 | 16 | A | 207600.75 | 7.294 | 2005000 | 2005100 | 1259956 | 1259968 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 3.389 | 2.459 | 9.716 | 0.000 | no |
| 2 | 5.810 | 3.733 | 17.844 | 0.000 | no |
| 3 | 5.547 | 2.491 | 14.935 | 0.000 | no |
| 4 | 0.616 | 0.997 | 0.647 | 0.000 | yes |
| 5 | 4.755 | 1.208 | 11.574 | 0.000 | no |
| 6 | 0.772 | 0.325 | 1.546 | 0.002 | yes |
| 7 | 0.976 | 1.296 | 0.859 | 0.000 | yes |
| 8 | 0.264 | 0.218 | 0.610 | 0.000 | yes |
| Median | 2.183 | 1.252 | 5.631 | 0.000 | — |
| Maximum | 5.810 | 3.733 | 17.844 | 0.002 | 4/8 |

At least one identical-binary pair exceeded a repeatability budget.
