# HTTP and Redis on four CPUs

Round-robin admission and pinned clients. Medians over 3 fresh servers per row. The client checks each complete response. All trials contribute to the ranges.

## HTTP, 1 MiB objects

| Server | Policy | Gbit/s | Range | Runs over 80 | p99 µs | p99.9 µs | Total ≥50 ms | Slowest / fastest |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| aot-speed-wheel | other | 81.59 | 81.58–85.80 | 3/3 | 1671 | 7537 | 1 | 67.4% |
| tokio | other | 80.24 | 77.32–106.64 | 2/3 | 1495 | 3356 | 0 | 67.0% |
| cpp | other | 84.82 | 76.73–92.40 | 2/3 | 1491 | 4274 | 2 | 70.3% |
| aot-speed-wheel | batch | 86.91 | 80.74–100.57 | 3/3 | 1517 | 3985 | 0 | 55.5% |
| tokio | batch | 87.27 | 85.05–93.31 | 3/3 | 1476 | 3722 | 1 | 67.3% |
| cpp | batch | 85.77 | 83.81–107.40 | 3/3 | 1403 | 3377 | 0 | 54.8% |

| Server | Policy | Server µs/op | Server kernel µs/op | Client µs/op | Server cores | Client cores | End RSS MiB | Throttled ms | Steal % |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed-wheel | other | 170.363 | 165.737 | 172.821 | 1.66 | 1.72 | 6.24 | 0.0 | 1.8 |
| tokio | other | 170.103 | 164.877 | 187.253 | 1.63 | 1.90 | 4.39 | 0.0 | 1.1 |
| cpp | other | 166.609 | 164.879 | 164.978 | 1.68 | 1.67 | 4.61 | 0.0 | 2.5 |
| aot-speed-wheel | batch | 206.631 | 200.603 | 164.193 | 2.23 | 1.73 | 6.26 | 0.6 | 0.8 |
| tokio | batch | 234.435 | 223.866 | 145.254 | 2.42 | 1.52 | 4.39 | 1.0 | 2.0 |
| cpp | batch | 237.404 | 234.653 | 144.783 | 2.37 | 1.57 | 4.61 | 15.2 | 1.9 |

## Redis, 16 GETs per pipeline

| Server | Policy | M GET/s | Range | Runs over 4 | p99 µs | p99.9 µs | Total ≥50 ms | Slowest / fastest |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| aot-speed-wheel | other | 6.50 | 6.44–7.51 | 3/3 | 109 | 304 | 1 | 97.1% |
| tokio | other | 6.44 | 6.37–6.55 | 3/3 | 108 | 341 | 0 | 98.3% |
| cpp | other | 6.48 | 6.29–7.24 | 3/3 | 125 | 370 | 0 | 95.4% |
| aot-speed-wheel | batch | 6.83 | 6.80–6.89 | 3/3 | 103 | 265 | 0 | 97.9% |
| tokio | batch | 6.71 | 6.70–6.92 | 3/3 | 122 | 394 | 6 | 97.9% |
| cpp | batch | 7.36 | 7.18–7.73 | 3/3 | 98 | 233 | 0 | 96.8% |

| Server | Policy | Server µs/op | Server kernel µs/op | Client µs/op | Server cores | Client cores | End RSS MiB | Throttled ms | Steal % |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-speed-wheel | other | 0.284 | 0.243 | 0.330 | 1.85 | 2.14 | 5.32 | 52.4 | 1.3 |
| tokio | other | 0.289 | 0.240 | 0.332 | 1.86 | 2.14 | 3.54 | 0.6 | 1.5 |
| cpp | other | 0.273 | 0.250 | 0.344 | 1.77 | 2.22 | 3.70 | 23.1 | 2.0 |
| aot-speed-wheel | batch | 0.283 | 0.239 | 0.299 | 1.92 | 2.06 | 5.33 | 68.1 | 1.5 |
| tokio | batch | 0.286 | 0.236 | 0.305 | 1.92 | 2.05 | 3.54 | 68.4 | 2.4 |
| cpp | batch | 0.251 | 0.232 | 0.292 | 1.85 | 2.15 | 3.70 | 0.0 | 1.3 |

Server and client CPU are process totals divided by verified operations. HTTP counts whole objects and Redis counts individual GETs. Latency covers one object or one complete pipeline, including client verification. Slowest / fastest is the ratio of per-client completion counts within each trial. The slow exchange count sums all trials. Throttling covers the whole cgroup. Steal is the guest-wide Linux statistic.
