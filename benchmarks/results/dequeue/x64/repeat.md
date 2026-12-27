# Repeating the x64 dequeue comparison

Eight rounds per load, two fresh servers per round. Order alternates across rounds and loads. Each cell is a median. Wins count strict improvements by the candidate within rounds. Negative paired change favors the candidate for CPU and latency.

## Saturation

| Measurement | Original | Candidate | Wins | Median paired change |
|---|---:|---:|---:|---:|
| Verified k/s | 604.120 | 605.964 | 4/8 | 0.44% |
| Server µs/update | 2.849 | 2.849 | 4/8 | 0.28% |
| Server user µs/update | 0.483 | 0.449 | 4/8 | -0.46% |
| Client µs/update | 3.760 | 3.747 | 4/8 | -0.32% |
| Send p99 µs | 210.000 | 210.500 | 4/8 | -1.32% |

## 300K scheduled arrivals/s

| Measurement | Original | Candidate | Wins | Median paired change |
|---|---:|---:|---:|---:|
| Verified by cutoff, k/s | 299.986 | 299.987 | 4/8 | 0.00% |
| Server µs/update | 3.121 | 2.996 | 4/8 | -3.31% |
| Server user µs/update | 0.546 | 0.517 | 5/8 | -9.83% |
| Client µs/update | 10.156 | 10.329 | 3/8 | 2.18% |
| Send p99 µs | 326.500 | 310.000 | 5/8 | -6.54% |
| Dispatch p99 ms | 6.582 | 2.405 | 5/8 | -71.37% |
| Scheduled p99 ms | 6.795 | 2.612 | 5/8 | -68.92% |
