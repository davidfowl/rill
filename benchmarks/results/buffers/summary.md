# Resident memory of matched WebSocket hosts

Linux smaps medians over 4 fresh servers per setting. Ranges include all runs. The last column counts runs below 7 MiB at 4,096 sessions. Growth divides each process’s RSS change by 4,095 additional sessions.

## No deadline

| Server | RSS MiB at 1 | At 1,024 | At 4,096 | Range at 4,096 | Anonymous MiB | Crypto mappings MiB | Growth B/session | Below 7 MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 5.90 | 6.20 | 7.11 | 7.11–7.12 | 2.88 | 2.23 | 311 | 0/4 |
| match-aot-reuse | 5.90 | 5.99 | 6.27 | 6.21–6.28 | 2.04 | 2.23 | 96 | 4/4 |

## Five-minute deadline per connection

| Server | RSS MiB at 1 | At 1,024 | At 4,096 | Range at 4,096 | Anonymous MiB | Crypto mappings MiB | Growth B/session | Below 7 MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot | 5.89 | 6.30 | 7.51 | 7.50–7.52 | 3.28 | 2.23 | 413 | 0/4 |
| match-aot-reuse | 5.90 | 6.11 | 6.67 | 6.60–6.67 | 2.43 | 2.23 | 197 | 4/4 |
