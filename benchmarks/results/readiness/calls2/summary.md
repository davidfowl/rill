# Diagnostic call costs

Median of 3 runs. Estimates are µs per verified update, summed across the indicated threads. Poll includes calls with and without a timeout. The acceptor and control threads are excluded.

| Mode | k updates/s | Server CPU, all threads | Server kernel CPU | Worker send CPU | Worker receive CPU | Worker poll CPU | Sender send CPU | Sender receive CPU |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 231.44 | 5.93 | 4.57 | 3.66 | 0.70 | 0.99 | 7.31 | 0.98 |
| match-limit | 200.64 | 6.60 | 5.05 | 4.17 | 0.82 | 0.98 | 7.36 | 0.99 |
| match-batch | 223.83 | 6.01 | 4.63 | 3.67 | 0.71 | 0.89 | 7.29 | 0.96 |

## Elapsed time including waits

| Mode | Worker send | Worker receive | Worker poll | Sender send | Sender receive |
|---|---:|---:|---:|---:|---:|
| match-rill | 3.92 | 0.98 | 3.57 | 9.29 | 3.51 |
| match-limit | 4.57 | 1.20 | 4.84 | 9.26 | 3.57 |
| match-batch | 4.01 | 1.06 | 3.47 | 9.62 | 3.66 |

The probe samples about 1/64 calls. Subtract each thread’s mean clock-pair cost and multiply the sampled total by 64 before dividing by verified updates. These estimates include native interop and userspace work within the timed boundary. Only the process kernel column isolates kernel CPU. Elapsed times overlap across threads. Sampling noise and independent medians preclude exact sums.
