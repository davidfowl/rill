# Client socket costs by server

Medians of 3 trials in µs per verified update. Only the generator uses call probes. Process totals cover all threads.

| Server | k updates/s | Server CPU | Server kernel CPU | Client CPU | Client kernel CPU | Client send CPU | Client receive CPU |
|---|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 226.78 | 5.95 | 4.53 | 8.59 | 7.63 | 7.34 | 0.91 |
| match-tokio | 255.02 | 6.44 | 4.81 | 7.47 | 6.49 | 6.09 | 1.02 |
| match-cpp | 217.49 | 5.39 | 4.76 | 8.93 | 7.95 | 7.70 | 1.05 |

## Client elapsed time including waits

| Server | Send | Receive | Server voluntary switches per 1k updates | Client cores |
|---|---:|---:|---:|---:|
| match-aot | 7.64 | 1.53 | 167.10 | 1.95 |
| match-tokio | 6.49 | 1.75 | 71.26 | 1.90 |
| match-cpp | 8.16 | 1.56 | 229.66 | 1.94 |

The probe samples about 1/64 calls. Subtract each thread’s mean clock-pair cost and multiply the sampled total by 64 before dividing by verified updates. These estimates include native interop and userspace work within the timed boundary. Only the process kernel columns isolate kernel CPU. Elapsed times overlap across threads. Sampling noise and independent medians preclude exact sums.
