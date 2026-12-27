# Diagnostic call costs

Median of 3 runs. Estimates are µs per verified update, summed across the indicated threads. Poll includes calls with and without a timeout. The acceptor and control threads are excluded.

| Mode | k updates/s | Server CPU, all threads | Server kernel CPU | Worker send CPU | Worker receive CPU | Worker poll CPU | Sender send CPU | Sender receive CPU |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 98.91 | 9.37 | 7.54 | 5.78 | 1.13 | 1.54 | 7.07 | 2.87 |
| match-limit | 112.36 | 8.61 | 7.19 | 5.73 | 1.00 | 1.01 | 7.02 | 2.52 |
| match-batch | 122.99 | 7.90 | 6.53 | 5.63 | 0.92 | 0.58 | 7.42 | 2.23 |

## Elapsed time including waits

| Mode | Worker send | Worker receive | Worker poll | Sender send | Sender receive |
|---|---:|---:|---:|---:|---:|
| match-rill | 6.34 | 1.54 | 2.21 | 8.32 | 13.86 |
| match-limit | 6.13 | 1.27 | 1.38 | 7.93 | 10.88 |
| match-batch | 6.44 | 1.21 | 0.87 | 8.75 | 11.36 |

The probe samples about 1/64 calls. Subtract each thread’s mean clock-pair cost and multiply the sampled total by 64 before dividing by verified updates. These estimates include native interop and userspace work within the timed boundary. Only the process kernel column isolates kernel CPU. Elapsed times overlap across threads. Sampling noise and independent medians preclude exact sums.
