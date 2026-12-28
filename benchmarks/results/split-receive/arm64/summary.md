# Worker receive storage on separate CPU pairs

Source `dba4485f8f39ccb71c0c78a575c6f6d73018d253`. Linux loopback. Client CPUs 0 and 1, server CPUs 2 and 3. See the [host and hashes](manifest.txt), [warm-up checks](placement.csv) and [order key](key.txt). Control transfers an array into the slot on each fresh read. Borrow keeps a fully consumed first read on the worker.

## Blind check at 315K/s

Each consecutive pair ran the same control binary. Relative differences use the pair mean. The budgets are 1% for verified rate, 3% for server CPU, 10% for scheduled p99 and one percentage point for the late fraction.

| Pair | Order | Rate Δ % | CPU Δ % | Scheduled p99 Δ % | Late Δ pp | Within limits |
|---:|:---:|---:|---:|---:|---:|:---:|
| 1 | AB | 1.80 | 2.35 | 3.88 | 0.001 | no |
| 2 | BA | 0.44 | 0.24 | 1.12 | 0.000 | yes |
| 3 | AB | 3.55 | 3.64 | 20.94 | 0.000 | no |
| 4 | AB | 0.37 | 0.38 | 0.69 | 0.000 | yes |
| 5 | BA | 3.43 | 0.49 | 17.46 | 0.000 | no |
| 6 | BA | 2.14 | 0.12 | 9.64 | 0.000 | no |
| 7 | BA | 0.02 | 1.23 | 3.60 | 0.001 | yes |
| 8 | AB | 2.57 | 0.25 | 14.59 | 0.004 | no |

3/8 pairs met all budgets. 0/16 trials verified at least 99% of the offer by cutoff. **Calibration failed. Treat the comparisons as diagnostic.**

## 315K/s

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 262.392 | 1.68 | 6.381 | 5.782 | 7.102 | 0.000 | 93.7 | 779500.0 | 107.0 | 779600.0 | 99.9962 | 0 |
| borrow | 268.513 | 1.68 | 6.270 | 5.718 | 6.915 | 0.000 | 92.5 | 693550.0 | 105.5 | 693550.0 | 99.9962 | 0 |
| tokio | 257.866 | 1.69 | 6.567 | 5.675 | 6.915 | 0.000 | 89.0 | 870650.0 | 101.0 | 870650.0 | 99.9956 | 0 |
| cpp | 271.560 | 1.68 | 6.091 | 5.758 | 6.934 | 0.000 | 93.5 | 631100.0 | 105.5 | 631150.0 | 99.9962 | 0 |

## 315K/s with extra client work

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 231.446 | 1.47 | 6.373 | 5.778 | 8.116 | 1.022 | 94.7 | 1433900.0 | 107.0 | 1433950.0 | 99.9971 | 0 |
| borrow | 230.358 | 1.48 | 6.345 | 5.802 | 8.037 | 1.022 | 92.3 | 1433250.0 | 104.0 | 1433350.0 | 99.9973 | 0 |
| tokio | 228.988 | 1.48 | 6.456 | 5.591 | 8.159 | 1.022 | 93.7 | 1487050.0 | 105.5 | 1487050.0 | 99.9975 | 0 |
| cpp | 237.950 | 1.44 | 6.052 | 5.679 | 8.168 | 1.022 | 97.0 | 1272900.0 | 110.0 | 1272900.0 | 99.9987 | 0 |

## 150K/s

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 149.993 | 1.02 | 6.783 | 6.083 | 8.755 | 0.000 | 65.6 | 963.0 | 133.0 | 1102.5 | 1.9137 | — |
| borrow | 149.993 | 1.00 | 6.700 | 6.083 | 7.667 | 0.000 | 57.6 | 944.0 | 115.0 | 1059.5 | 1.9242 | — |
| tokio | 149.994 | 1.04 | 6.917 | 5.792 | 8.588 | 0.000 | 64.5 | 1037.5 | 132.0 | 1211.0 | 2.1664 | — |
| cpp | 149.993 | 1.00 | 6.700 | 6.292 | 8.849 | 0.000 | 66.2 | 704.0 | 133.5 | 835.0 | 1.6687 | — |

## 150K/s with extra client work

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 149.994 | 1.01 | 6.767 | 6.042 | 9.363 | 1.022 | 70.2 | 2077.0 | 127.5 | 2208.5 | 3.2948 | — |
| borrow | 149.993 | 1.03 | 6.900 | 6.258 | 10.093 | 1.021 | 76.0 | 1739.0 | 135.5 | 1872.0 | 3.8020 | — |
| tokio | 149.993 | 1.04 | 6.933 | 5.842 | 9.615 | 1.022 | 72.7 | 2086.0 | 131.0 | 2203.0 | 3.1635 | — |
| cpp | 149.994 | 0.99 | 6.575 | 6.167 | 9.531 | 1.021 | 72.0 | 1799.5 | 132.5 | 1942.0 | 3.3818 | — |

## Continuous, refill one credit

Medians of four processes with 4,096 WebSockets. Latency starts at dispatch. No arrival schedule applies.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Dispatch to reply p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| control | 231.842 | 1.66 | 7.176 | 6.415 | 8.542 | 168.5 |
| borrow | 231.367 | 1.67 | 7.212 | 6.506 | 8.593 | 166.5 |
| tokio | 229.759 | 1.72 | 7.431 | 6.294 | 8.574 | 168.0 |
| cpp | 217.124 | 1.60 | 7.337 | 6.899 | 9.119 | 174.5 |

## Within-round comparisons

How often borrow used less server CPU, used less combined CPU, verified more updates or lowered p99. Ties are excluded. P99 starts at intended arrival for paced trials and dispatch for continuous traffic.

| Workload | Server CPU /4 | Total CPU /4 | Rate /4 | p99 /4 |
|---|---:|---:|---:|---:|
| low | 2 | 3 | 2 | 2 |
| high | 3 | 3 | 4 | 4 |
| low-loaded | 0 | 0 | 0 | 3 |
| rolling | 1 | 2 | 2 | 2 |
| high-loaded | 3 | 2 | 2 | 3 |

## HTTP, Redis and resident memory

Medians of four. Eight clients verify 1 MiB bodies. Twenty-four Redis clients each verify pipelines of 16 GETs. Balance is the slowest client’s progress as a percentage of the fastest. The last two columns show server memory at 4,096 idle, timed WebSockets.

| Server | HTTP Gbit/s | Server µs/body | Client µs/body | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Balance % | RSS MiB | PSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 102.87 | 161.56 | 155.35 | 92.5 | 3.429 | 455.2 | 572.7 | 81.0 | 5.43 | 3.88 |
| borrow | 104.78 | 158.33 | 153.36 | 91.0 | 3.424 | 453.6 | 577.2 | 84.9 | 5.43 | 3.88 |
| tokio | 103.24 | 161.16 | 153.30 | 98.3 | 3.436 | 501.6 | 557.2 | 93.3 | 9.19 | 7.53 |
| cpp | 99.40 | 160.49 | 158.98 | 32.4 | 3.659 | 425.6 | 534.8 | 79.7 | 6.75 | 3.98 |

Raw [pressure](pressure.csv), [sender](lanes.csv), [TCP](tcp.csv), [HTTP and Redis](network.csv) and [memory](resident.csv) records.
