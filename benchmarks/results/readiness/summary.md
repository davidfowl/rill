# Readiness and fairness controls

Medians of 3 trials per row. Ranges span all runs. Repeat counts and missed probes are totals.

| Mode | Workers | Senders | k updates/s | Range | p99 µs | CPU µs/update | Server cores | Client cores | Polls/update | Repeat events |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 1 | 2 | 112.6 | 98–116 | 2623 | 8.54 | 0.96 | 1.06 | 0.157 | 7327886 |
| match-limit | 1 | 2 | 127.4 | 120–128 | 1991 | 7.83 | 0.97 | 1.05 | 0.145 | 8 |
| match-batch | 1 | 2 | 125.2 | 102–130 | 2107 | 7.73 | 0.97 | 1.09 | 0.052 | 8 |
| match-rill | 1 | 3 | 96.8 | 96–101 | 3240 | 9.90 | 0.98 | 1.13 | 0.136 | 7259340 |
| match-rill | 2 | 2 | 224.7 | 213–244 | 730 | 6.09 | 1.37 | 1.92 | 0.573 | 281034 |
| match-limit | 2 | 2 | 221.3 | 207–250 | 769 | 5.99 | 1.32 | 1.96 | 0.602 | 3 |
| match-batch | 2 | 2 | 234.2 | 221–238 | 645 | 5.80 | 1.38 | 1.94 | 0.580 | 3 |

## One worker, 32 bulk HTTP clients and four probe clients

| Mode | Gbit/s | Download p99 ms | Probe RTT p99 ms | Scheduled probe p99 ms | Probes ≥50 ms | Probes |
|---|---:|---:|---:|---:|---:|---:|
| match-rill | 26.20 | 30.82 | 17.91 | 1706.70 | 8887 | 9000 |
| match-limit | 30.10 | 21.11 | 17.35 | 1609.50 | 8905 | 9000 |
| match-batch | 28.02 | 24.09 | 18.00 | 1643.60 | 8913 | 9000 |
