# Blinded WebSocket A/A control

All 16 trials use one Native AOT binary with SHA-256 `0b3e109450695afa2a99faaecf56eb34b0693bb4ab368af9367bc4650dae7c02`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.

Four sender and worker pairs share four CPUs with fifo verification. Each fresh process gets two seconds to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.

| Pair | Run | Label | Verified/s | Server µs/update | Dispatch p99 µs | Scheduled p99 µs | Dispatch misses | Scheduled misses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | A | 314984.25 | 4.238 | 104000 | 104200 | 273650 | 279386 |
| 1 | 2 | B | 314984 | 4.389 | 121700 | 121900 | 441670 | 447631 |
| 2 | 3 | A | 311774.5 | 4.246 | 50131 | 50266 | 129008 | 135001 |
| 2 | 4 | B | 314984.25 | 4.206 | 5646 | 5808 | 33874 | 42062 |
| 3 | 5 | A | 314984.25 | 4.349 | 18317 | 18466 | 91469 | 99573 |
| 3 | 6 | B | 314988 | 4.111 | 3114 | 3261 | 35159 | 40105 |
| 4 | 7 | B | 314988 | 4.008 | 4703 | 4869 | 47466 | 57968 |
| 4 | 8 | A | 314984.25 | 4.214 | 13625 | 13789 | 97628 | 111782 |
| 5 | 9 | B | 314952 | 4.437 | 2502 | 2651 | 76957 | 100944 |
| 5 | 10 | A | 314984.5 | 4.198 | 5968 | 6097 | 48850 | 54230 |
| 6 | 11 | B | 314916.25 | 4.635 | 25045 | 25177 | 316777 | 347488 |
| 6 | 12 | A | 314984.5 | 4.437 | 29463 | 29602 | 177463 | 198349 |
| 7 | 13 | B | 314984 | 3.913 | 1025 | 1168 | 19951 | 25208 |
| 7 | 14 | A | 314492.5 | 4.119 | 12468 | 12607 | 80230 | 92096 |
| 8 | 15 | A | 314988 | 3.968 | 2844 | 3071 | 77348 | 90444 |
| 8 | 16 | B | 314984 | 4.214 | 20578 | 20733 | 252424 | 262376 |

## Within-pair variation

Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.

| Pair | Verified % | CPU % | Scheduled p99 % | Late share pp | Within all budgets |
|---|---:|---:|---:|---:|---:|
| Budget | 1.000 | 3.000 | 10.000 | 1.000 | — |
| 1 | 0.000 | 3.496 | 15.657 | 13.353 | no |
| 2 | 1.024 | 0.939 | 158.569 | 7.376 | no |
| 3 | 0.001 | 5.629 | 139.964 | 4.720 | no |
| 4 | 0.001 | 5.019 | 95.616 | 4.271 | no |
| 5 | 0.010 | 5.515 | 78.784 | 3.707 | no |
| 6 | 0.022 | 4.374 | 16.156 | 11.836 | no |
| 7 | 0.156 | 5.138 | 166.083 | 5.309 | no |
| 8 | 0.001 | 6.014 | 148.395 | 13.645 | no |
| Median | 0.006 | 5.079 | 117.790 | 6.342 | — |
| Maximum | 1.024 | 6.014 | 166.083 | 13.645 | 0/8 |

At least one identical-binary pair exceeded a repeatability budget.

15/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.
