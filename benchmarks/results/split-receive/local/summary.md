# Worker receive storage on separate CPU pairs

Source `dba4485f8f39ccb71c0c78a575c6f6d73018d253`. Linux loopback. Client CPUs 0 and 1, server CPUs 2 and 3. See the [host and hashes](manifest.txt), [warm-up checks](placement.csv) and [order key](key.txt). Control transfers an array into the slot on each fresh read. Borrow keeps a fully consumed first read on the worker.

## Blind check at 315K/s

Each consecutive pair ran the same control binary. Relative differences use the pair mean. The budgets are 1% for verified rate, 3% for server CPU, 10% for scheduled p99 and one percentage point for the late fraction.

| Pair | Order | Rate Δ % | CPU Δ % | Scheduled p99 Δ % | Late Δ pp | Within limits |
|---:|:---:|---:|---:|---:|---:|:---:|
| 1 | BA | 16.93 | 11.18 | 91.18 | 0.001 | no |
| 2 | AB | 11.90 | 3.99 | 57.74 | 0.204 | no |
| 3 | AB | 7.45 | 1.55 | 27.22 | 0.001 | no |
| 4 | BA | 7.51 | 10.89 | 18.25 | 0.007 | no |
| 5 | BA | 0.68 | 2.95 | 6.69 | 0.000 | yes |
| 6 | BA | 1.79 | 7.25 | 27.40 | 0.002 | no |
| 7 | AB | 11.07 | 2.62 | 49.62 | 0.001 | no |
| 8 | AB | 14.84 | 13.69 | 82.55 | 0.000 | no |

1/8 pairs met all budgets. 0/16 trials verified at least 99% of the offer by cutoff. **Calibration failed. Treat the comparisons as diagnostic.**

## 315K/s

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 241.740 | 1.31 | 5.369 | 4.575 | 7.151 | 0.000 | 87.9 | 1165350.0 | 193.5 | 1165400.0 | 99.9948 | 0 |
| borrow | 238.871 | 1.35 | 5.571 | 4.694 | 7.331 | 0.000 | 86.2 | 1295050.0 | 190.5 | 1295100.0 | 99.9966 | 0 |
| tokio | 261.105 | 1.52 | 5.929 | 4.421 | 6.442 | 0.000 | 85.0 | 801050.0 | 177.0 | 801150.0 | 99.9948 | 0 |
| cpp | 260.887 | 1.35 | 5.083 | 4.536 | 6.499 | 0.000 | 87.2 | 785500.0 | 187.5 | 785550.0 | 99.9956 | 0 |

## 315K/s with extra client work

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 228.647 | 1.18 | 5.179 | 4.361 | 7.762 | 1.062 | 90.2 | 1526400.0 | 181.5 | 1526400.0 | 99.9949 | 0 |
| borrow | 212.789 | 1.18 | 5.528 | 4.671 | 8.357 | 1.065 | 89.0 | 1999750.0 | 193.0 | 1999750.0 | 99.9987 | 0 |
| tokio | 222.971 | 1.34 | 6.107 | 4.623 | 7.541 | 1.061 | 85.0 | 1688850.0 | 174.0 | 1688950.0 | 99.9975 | 0 |
| cpp | 212.215 | 1.16 | 5.468 | 4.865 | 8.678 | 1.067 | 90.1 | 2048600.0 | 190.5 | 2048700.0 | 99.9970 | 0 |

## 150K/s

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 149.993 | 0.86 | 5.717 | 4.842 | 8.349 | 0.000 | 63.7 | 3139.5 | 193.5 | 3252.5 | 6.3418 | — |
| borrow | 149.994 | 0.83 | 5.567 | 4.692 | 8.015 | 0.000 | 60.4 | 3958.5 | 191.0 | 4073.5 | 5.6192 | — |
| tokio | 149.993 | 0.95 | 6.350 | 4.667 | 7.883 | 0.000 | 59.7 | 5798.0 | 175.0 | 5885.5 | 4.3609 | — |
| cpp | 149.993 | 0.80 | 5.325 | 4.742 | 8.490 | 0.000 | 64.5 | 1781.5 | 184.0 | 1910.5 | 2.5518 | — |

## 150K/s with extra client work

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 149.989 | 0.85 | 5.683 | 4.858 | 8.905 | 1.055 | 67.8 | 14271.0 | 190.0 | 14356.5 | 11.3026 | — |
| borrow | 149.993 | 0.93 | 6.175 | 5.317 | 9.451 | 1.065 | 70.8 | 9131.0 | 191.0 | 9220.5 | 10.1096 | — |
| tokio | 149.993 | 0.93 | 6.192 | 4.567 | 9.095 | 1.048 | 69.3 | 4742.5 | 179.5 | 4850.5 | 7.1937 | — |
| cpp | 149.991 | 0.81 | 5.392 | 4.850 | 9.453 | 1.055 | 71.8 | 3862.5 | 183.5 | 3961.5 | 8.7646 | — |

## Continuous, refill one credit

Medians of four processes with 4,096 WebSockets. Latency starts at dispatch. No arrival schedule applies.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Dispatch to reply p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| control | 254.156 | 1.30 | 5.418 | 4.502 | 7.505 | 273.5 |
| borrow | 293.955 | 1.40 | 4.734 | 4.015 | 6.566 | 245.5 |
| tokio | 298.169 | 1.68 | 5.523 | 4.128 | 6.282 | 242.5 |
| cpp | 276.404 | 1.34 | 5.034 | 4.492 | 6.947 | 262.0 |

## Within-round comparisons

How often borrow used less server CPU, used less combined CPU, verified more updates or lowered p99. Ties are excluded. P99 starts at intended arrival for paced trials and dispatch for continuous traffic.

| Workload | Server CPU /4 | Total CPU /4 | Rate /4 | p99 /4 |
|---|---:|---:|---:|---:|
| low | 3 | 3 | 1 | 2 |
| high | 2 | 3 | 3 | 3 |
| low-loaded | 0 | 0 | 3 | 3 |
| rolling | 3 | 3 | 3 | 4 |
| high-loaded | 1 | 1 | 1 | 1 |

## HTTP, Redis and resident memory

Medians of four. Eight clients verify 1 MiB bodies. Twenty-four Redis clients each verify pipelines of 16 GETs. Balance is the slowest client’s progress as a percentage of the fastest. The last two columns show server memory at 4,096 idle, timed WebSockets.

| Server | HTTP Gbit/s | Server µs/body | Client µs/body | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Balance % | RSS MiB | PSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 75.24 | 218.51 | 140.08 | 81.5 | 3.081 | 500.9 | 611.7 | 78.3 | 4.58 | 3.77 |
| borrow | 80.10 | 203.76 | 135.75 | 84.8 | 3.079 | 495.8 | 629.1 | 75.0 | 4.59 | 3.78 |
| tokio | 76.07 | 216.09 | 138.24 | 97.5 | 3.599 | 469.0 | 537.2 | 90.3 | 8.35 | 7.57 |
| cpp | 79.21 | 205.38 | 140.60 | 60.0 | 2.996 | 490.6 | 648.4 | 68.7 | 5.15 | 3.96 |

Raw [pressure](pressure.csv), [sender](lanes.csv), [TCP](tcp.csv), [HTTP and Redis](network.csv) and [memory](resident.csv) records.
