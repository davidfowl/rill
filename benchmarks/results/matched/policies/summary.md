# Matched Linux loopback trials

Medians of 3 runs per configuration. Ranges span all runs. Each p99 is the median of the run percentiles. CPU time includes all process threads.

## Scheduling and timer controls

| Server | Setting | k updates/s | Range | p99 µs | Server µs/update | Client µs/update | Server cores | Client cores | Server voluntary switches/1k updates | Throttled ms/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | rolling | 231.3 | 209–235 | 798 | 5.91 | 8.35 | 1.34 | 1.93 | 161 | 0.0 |
| match-edge | rolling | 252.1 | 237–284 | 420 | 5.93 | 7.80 | 1.46 | 1.97 | 141 | 0.6 |
| match-oneshot | rolling | 238.2 | 235–260 | 715 | 6.14 | 8.01 | 1.48 | 1.92 | 113 | 10.5 |
| match-steal | rolling | 274.8 | 272–285 | 547 | 6.53 | 7.00 | 1.80 | 1.93 | 36 | 25.3 |
| match-wheel | rolling | 222.2 | 169–246 | 856 | 5.84 | 8.66 | 1.30 | 1.93 | 177 | 0.0 |
| match-tokio | rolling | 292.7 | 274–303 | 418 | 5.90 | 6.71 | 1.69 | 1.95 | 52 | 0.0 |
| match-cpp | rolling | 232.8 | 162–244 | 573 | 5.07 | 8.38 | 1.18 | 1.95 | 210 | 0.0 |

## CPU and scheduler events

| Server | Server user µs/update | Server kernel µs/update | Client user µs/update | Client kernel µs/update | Polls/update | Would-block/update | Rearms/update | Steals/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 1.41 | 4.50 | 1.00 | 7.43 | 0.57 | 0.00 | 0.00 | 0 |
| match-edge | 1.35 | 4.58 | 0.89 | 6.91 | 0.55 | 1.00 | 0.00 | 0 |
| match-oneshot | 1.34 | 4.85 | 0.90 | 7.05 | 0.50 | 0.00 | 1.00 | 0 |
| match-steal | 1.63 | 4.87 | 0.85 | 6.15 | 0.54 | 1.00 | 1.00 | 2 |
| match-wheel | 1.21 | 4.62 | 1.06 | 7.85 | 0.56 | 0.00 | 0.00 | 0 |
| match-tokio | 1.61 | 4.28 | 0.81 | 5.91 | — | — | — | — |
| match-cpp | 0.66 | 4.43 | 0.88 | 7.49 | — | — | — | — |
