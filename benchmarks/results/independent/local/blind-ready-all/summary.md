# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `fbd9f0cf10cd27bc156895a7f487438c2b8b7b3bfabd8b3e012447d5b009d79d`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with ready-all verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | B | 314985 | 3.921 | 48017 | 48197 | 172870 | 181934 |
| 1 | 2 | A | 314986.25 | 3.452 | 17008 | 17109 | 73948 | 80604 |
| 2 | 3 | B | 314983 | 3.635 | 11703 | 11849 | 45912 | 52217 |
| 2 | 4 | A | 314985.5 | 3.698 | 4794 | 5051 | 51660 | 62233 |
| 3 | 5 | A | 314981.75 | 3.786 | 592 | 763 | 14990 | 21402 |
| 3 | 6 | B | 314986.5 | 3.817 | 714 | 892 | 21115 | 31727 |
| 4 | 7 | A | 314988.5 | 3.746 | 736 | 886 | 22768 | 28987 |
| 4 | 8 | B | 314988.25 | 3.738 | 322 | 485 | 8311 | 12122 |
| 5 | 9 | A | 314985.5 | 4.310 | 82407 | 82553 | 222603 | 242409 |
| 5 | 10 | B | 314989.75 | 3.778 | 349 | 506 | 7825 | 12875 |
| 6 | 11 | B | 314987 | 3.730 | 587 | 749 | 15482 | 24568 |
| 6 | 12 | A | 314983.75 | 3.913 | 742 | 874 | 23798 | 29791 |
| 7 | 13 | A | 314982 | 4.397 | 26144 | 26286 | 162022 | 171876 |
| 7 | 14 | B | 314980 | 3.889 | 9180 | 9329 | 51862 | 58347 |
| 8 | 15 | B | 314983.75 | 4.032 | 621 | 800 | 15364 | 20110 |
| 8 | 16 | A | 314986 | 4.873 | 43251 | 43403 | 329761 | 368851 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 12.702 | 95.207 | 8.042 | no |
| 2 | 0.001 | 1.732 | 80.450 | 0.795 | no |
| 3 | 0.002 | 0.835 | 15.589 | 0.819 | no |
| 4 | 0.000 | 0.212 | 58.497 | 1.338 | no |
| 5 | 0.001 | 13.150 | 197.563 | 18.217 | no |
| 6 | 0.001 | 4.777 | 15.404 | 0.415 | no |
| 7 | 0.001 | 12.261 | 95.224 | 9.010 | no |
| 8 | 0.001 | 18.895 | 192.761 | 27.678 | no |
| Median | 0.001 | 8.519 | 87.828 | 4.690 | — |
| Maximum | 0.002 | 18.895 | 197.563 | 27.678 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

16/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
