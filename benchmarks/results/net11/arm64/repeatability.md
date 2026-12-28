# Repeated runs of one Rill binary

Source `e57dc0eccb7b4e1129d8a9f3bea563e2973faf65` · Native AOT SHA-256 `b406cbee43df4808f86428d7081efaf8259a936fcb82f73da2f48085b18683ab`

Each trial offered 315,000 updates/s for four seconds. Verified/s counts replies checked before cutoff. CPU and all latency measurements include drain. Times are in µs.

| Run | Verified by cutoff | Verified/s | Left to drain | Server CPU/update | Dispatch delay p99 | Dispatch to verification p99 | Scheduled p99 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1239652 | 309913 | 20348 | 5.056 | 65271 | 85 | 65320 |
| 2 | 1259968 | 314992 | 32 | 5.008 | 39259 | 84 | 39305 |
| 3 | 1259968 | 314992 | 32 | 4.968 | 10255 | 77 | 10301 |

A miss takes at least 500 µs from scheduled arrival to verified reply. Each run checks all 1,260,000 arrivals.

| Run | Late at dispatch | Newly late after dispatch | Total misses | Miss share |
|---|---:|---:|---:|---:|
| 1 | 1259900 | 17 | 1259917 | 99.993% |
| 2 | 941867 | 2240 | 944107 | 74.929% |
| 3 | 513603 | 6265 | 519868 | 41.259% |

## Pairwise spread

These are all pairings of the archived trials. The comparisons share runs. The limits below were chosen after these measurements.

| Runs | Verified/s % | Server CPU % | Scheduled p99 % | Miss share pp | Outside budget |
|---|---:|---:|---:|---:|---:|
| Limit | 1 | 3 | 10 | 1 |  |
| 1 vs 2 | 1.626 | 0.946 | 49.730 | 25.064 | verified, scheduled, late |
| 1 vs 3 | 1.626 | 1.742 | 145.512 | 58.734 | verified, scheduled, late |
| 2 vs 3 | 0.000 | 0.796 | 116.937 | 33.670 | scheduled, late |

**Outside the repeatability budget.**
Relative spread divides the absolute difference by the pair mean. Miss share uses absolute percentage points. Checks use unrounded values.
