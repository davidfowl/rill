# Worker receive storage on separate CPU pairs

Source `dba4485f8f39ccb71c0c78a575c6f6d73018d253`. Linux loopback. Client CPUs 0 and 1, server CPUs 2 and 3. See the [host and hashes](manifest.txt), [warm-up checks](placement.csv) and [order key](key.txt). Control transfers an array into the slot on each fresh read. Borrow keeps a fully consumed first read on the worker.

## Blind check at 315K/s

Each consecutive pair ran the same control binary. Relative differences use the pair mean. The budgets are 1% for verified rate, 3% for server CPU, 10% for scheduled p99 and one percentage point for the late fraction.

| Pair | Order | Rate Δ % | CPU Δ % | Scheduled p99 Δ % | Late Δ pp | Within limits |
|---:|:---:|---:|---:|---:|---:|:---:|
| 1 | BA | 2.58 | 2.06 | 5.84 | 0.001 | no |
| 2 | AB | 2.55 | 0.49 | 5.14 | 0.011 | no |
| 3 | BA | 0.62 | 0.10 | 0.86 | 0.006 | yes |
| 4 | BA | 1.33 | 0.39 | 7.49 | 0.003 | no |
| 5 | BA | 0.17 | 0.00 | 3.56 | 0.005 | yes |
| 6 | AB | 2.67 | 0.97 | 5.08 | 0.007 | no |
| 7 | AB | 2.22 | 0.82 | 6.49 | 0.001 | no |
| 8 | AB | 5.20 | 1.86 | 9.28 | 0.003 | no |

2/8 pairs met all budgets. 0/16 trials verified at least 99% of the offer by cutoff. **Calibration failed. Treat the comparisons as diagnostic.**

## 315K/s

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 225.283 | 1.76 | 7.948 | 7.226 | 8.827 | 0.000 | 97.9 | 1663850.0 | 139.5 | 1663900.0 | 99.9969 | 0 |
| borrow | 218.770 | 1.75 | 8.060 | 7.254 | 8.995 | 0.000 | 97.9 | 1795050.0 | 139.0 | 1795050.0 | 99.9966 | 0 |
| tokio | 212.299 | 1.80 | 8.528 | 7.063 | 8.962 | 0.000 | 95.5 | 1973400.0 | 140.0 | 1973500.0 | 99.9966 | 0 |
| cpp | 216.292 | 1.73 | 7.984 | 7.437 | 9.094 | 0.000 | 98.4 | 1802550.0 | 143.5 | 1802650.0 | 99.9924 | 0 |

## 315K/s with extra client work

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 198.652 | 1.57 | 7.849 | 7.155 | 9.643 | 1.030 | 96.4 | 2248250.0 | 136.0 | 2248300.0 | 99.9979 | 0 |
| borrow | 200.818 | 1.57 | 7.786 | 7.063 | 9.563 | 1.026 | 97.2 | 2220650.0 | 131.5 | 2220750.0 | 99.9965 | 0 |
| tokio | 190.165 | 1.61 | 8.393 | 7.012 | 9.878 | 1.032 | 95.3 | 2572250.0 | 133.5 | 2572350.0 | 99.9975 | 0 |
| cpp | 197.295 | 1.55 | 7.786 | 7.282 | 9.811 | 1.031 | 98.1 | 2286500.0 | 139.5 | 2286550.0 | 99.9952 | 0 |

## 150K/s

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 149.994 | 1.04 | 6.950 | 6.400 | 8.085 | 0.000 | 60.7 | 2654.5 | 124.0 | 2780.5 | 3.9617 | — |
| borrow | 149.993 | 1.12 | 7.492 | 6.708 | 8.753 | 0.000 | 65.8 | 4123.0 | 137.5 | 4241.5 | 6.9114 | — |
| tokio | 149.993 | 1.15 | 7.667 | 6.333 | 8.499 | 0.000 | 63.9 | 3863.0 | 129.5 | 3978.5 | 5.3772 | — |
| cpp | 149.993 | 1.04 | 6.917 | 6.425 | 8.111 | 0.000 | 61.5 | 11391.5 | 163.5 | 11504.0 | 8.0601 | — |

## 150K/s with extra client work

Medians of four processes with 4,096 WebSockets. Verified rate counts the first four seconds. CPU and latency include the drain. Busy is the busier sender thread’s CPU fraction. Added is measured extra client CPU per update. Late counts replies at least 500 µs after intended arrival. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in one trial.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Added µs | Busy % | Dispatch p99 µs | Reply p99 µs | Scheduled p99 µs | Late % | Pass /4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 149.994 | 1.10 | 7.325 | 6.692 | 9.763 | 1.029 | 73.1 | 7768.0 | 141.5 | 7882.0 | 8.8468 | — |
| borrow | 149.993 | 1.12 | 7.500 | 6.842 | 9.939 | 1.027 | 74.3 | 6365.0 | 142.5 | 6487.5 | 9.3594 | — |
| tokio | 149.993 | 1.21 | 8.075 | 6.717 | 10.343 | 1.028 | 78.1 | 13087.5 | 150.0 | 13190.0 | 13.7051 | — |
| cpp | 149.993 | 1.18 | 7.850 | 7.383 | 10.687 | 1.035 | 79.9 | 13357.5 | 155.0 | 13467.0 | 12.1372 | — |

## Continuous, refill one credit

Medians of four processes with 4,096 WebSockets. Latency starts at dispatch. No arrival schedule applies.

| Server | Verified K/s | Server cores | Server µs | Kernel µs | Client µs | Dispatch to reply p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| control | 215.856 | 1.84 | 8.513 | 7.714 | 9.104 | 198.5 |
| borrow | 224.605 | 1.86 | 8.298 | 7.502 | 8.746 | 206.5 |
| tokio | 227.205 | 1.90 | 8.386 | 7.015 | 8.683 | 172.5 |
| cpp | 244.303 | 1.89 | 7.777 | 7.291 | 8.089 | 199.5 |

## Within-round comparisons

How often borrow used less server CPU, used less combined CPU, verified more updates or lowered p99. Ties are excluded. P99 starts at intended arrival for paced trials and dispatch for continuous traffic.

| Workload | Server CPU /4 | Total CPU /4 | Rate /4 | p99 /4 |
|---|---:|---:|---:|---:|
| low | 1 | 1 | 0 | 2 |
| high | 2 | 2 | 2 | 2 |
| low-loaded | 2 | 2 | 0 | 2 |
| rolling | 4 | 4 | 3 | 2 |
| high-loaded | 2 | 2 | 3 | 2 |

## HTTP, Redis and resident memory

Medians of four. Eight clients verify 1 MiB bodies. Twenty-four Redis clients each verify pipelines of 16 GETs. Balance is the slowest client’s progress as a percentage of the fastest. The last two columns show server memory at 4,096 idle, timed WebSockets.

| Server | HTTP Gbit/s | Server µs/body | Client µs/body | Balance % | Redis M/s | Server ns/GET | Client ns/GET | Balance % | RSS MiB | PSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| control | 101.44 | 163.69 | 124.14 | 76.4 | 3.411 | 543.0 | 581.8 | 95.8 | 5.96 | 3.92 |
| borrow | 102.62 | 161.42 | 122.31 | 68.5 | 3.445 | 536.0 | 575.8 | 95.3 | 6.07 | 4.02 |
| tokio | 105.57 | 158.60 | 111.31 | 97.0 | 3.468 | 555.0 | 573.5 | 97.0 | 9.77 | 7.62 |
| cpp | 103.49 | 161.40 | 122.99 | 55.5 | 3.404 | 525.0 | 583.7 | 95.3 | 7.21 | 3.99 |

Raw [pressure](pressure.csv), [sender](lanes.csv), [TCP](tcp.csv), [HTTP and Redis](network.csv) and [memory](resident.csv) records.
