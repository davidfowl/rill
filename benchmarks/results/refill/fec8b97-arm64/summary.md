# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `ebde4fb94ebd01258293b47d5f5fec7921d16da680bd91cbafdf657fe3829208`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 222727.75 | 7.056 | 1636200 | 1636300 | 1259942 | 1259968 |
| 1 | 2 | A | 216176.5 | 7.222 | 1789000 | 1789100 | 1259851 | 1259892 |
| 2 | 3 | A | 213782.75 | 7.175 | 1838700 | 1838800 | 1259900 | 1259947 |
| 2 | 4 | B | 222106.5 | 7.048 | 1649400 | 1649400 | 1259953 | 1259968 |
| 3 | 5 | A | 217491.25 | 7.159 | 1762300 | 1762400 | 1259840 | 1259873 |
| 3 | 6 | B | 214042.25 | 7.286 | 1831800 | 1831900 | 1259860 | 1259901 |
| 4 | 7 | B | 219153.75 | 7.119 | 1709200 | 1709300 | 1259949 | 1259968 |
| 4 | 8 | A | 222623 | 7.079 | 1641500 | 1641500 | 1259935 | 1259968 |
| 5 | 9 | A | 211143.75 | 7.389 | 1915400 | 1915500 | 1259929 | 1259937 |
| 5 | 10 | B | 223221.75 | 6.992 | 1645200 | 1645300 | 1259929 | 1259961 |
| 6 | 11 | A | 220152.75 | 7.167 | 1705000 | 1705100 | 1259911 | 1259946 |
| 6 | 12 | B | 218797 | 7.159 | 1712900 | 1713000 | 1259854 | 1259888 |
| 7 | 13 | B | 219420.5 | 7.167 | 1725900 | 1725900 | 1259900 | 1259952 |
| 7 | 14 | A | 214023 | 7.294 | 1829100 | 1829200 | 1259935 | 1259968 |
| 8 | 15 | B | 218805 | 7.183 | 1745600 | 1745700 | 1259900 | 1259936 |
| 8 | 16 | A | 222738.25 | 7.071 | 1647900 | 1648000 | 1259961 | 1259968 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 2.985 | 2.335 | 8.922 | 0.006 | no |
| 2 | 3.819 | 1.786 | 10.859 | 0.002 | no |
| 3 | 1.598 | 1.758 | 3.867 | 0.002 | no |
| 4 | 1.571 | 0.559 | 4.047 | 0.000 | no |
| 5 | 5.561 | 5.519 | 15.176 | 0.002 | no |
| 6 | 0.618 | 0.111 | 0.462 | 0.005 | yes |
| 7 | 2.491 | 1.756 | 5.811 | 0.001 | no |
| 8 | 1.782 | 1.559 | 5.758 | 0.003 | no |
| Median | 2.136 | 1.757 | 5.785 | 0.002 | — |
| Maximum | 5.561 | 5.519 | 15.176 | 0.006 | 1/8 |

At least one identical-binary pair exceeded a repeatability budget.

0/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
