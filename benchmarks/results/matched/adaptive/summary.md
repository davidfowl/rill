# Matched Linux loopback trials

Medians of 3 runs per configuration. Ranges span all runs. Each p99 is the median of the run percentiles. CPU time includes all process threads.

## Scheduling and timer controls

| Server | Setting | k updates/s | Range | p99 µs | Server µs/update | Client µs/update | Server cores | Client cores | Server voluntary switches/1k updates | Throttled ms/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | rolling | 232.3 | 198–245 | 715 | 5.96 | 8.36 | 1.38 | 1.94 | 162 | 6.8 |
| match-adaptive | rolling | 245.2 | 227–280 | 914 | 6.47 | 7.69 | 1.59 | 1.88 | 81 | 9.6 |
| match-steal | rolling | 249.2 | 248–269 | 790 | 6.79 | 7.45 | 1.74 | 1.91 | 50 | 4.0 |

## CPU and scheduler events

| Server | Server user µs/update | Server kernel µs/update | Client user µs/update | Client kernel µs/update | Polls/update | Would-block/update | Rearms/update | Steals/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 1.41 | 4.57 | 0.91 | 7.49 | 0.56 | 0.00 | 0.00 | 0 |
| match-adaptive | 1.55 | 4.92 | 0.91 | 6.78 | 0.57 | 1.00 | 1.00 | 0 |
| match-steal | 1.66 | 5.12 | 0.89 | 6.47 | 0.56 | 1.00 | 1.00 | 4 |
