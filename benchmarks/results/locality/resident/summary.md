# Resident memory of matched WebSocket hosts

One listener and four pinned workers per process. Each session completed a handshake and an update before the snapshot, then verified a second update after the last snapshot.

Linux smaps medians over 3 fresh servers per setting. Ranges include all runs. The last column counts runs below 7 MiB at 4,096 sessions. Growth divides each process’s RSS change by 4,095 additional sessions.

## No deadline

| Server | RSS MiB at 1 | At 1,024 | At 4,096 | Range at 4,096 | Anonymous MiB | Crypto mappings MiB | Growth B/session | Below 7 MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot-speed-wheel | 6.43 | 6.71 | 7.64 | 7.64–7.66 | 3.08 | 2.23 | 310 | 0/3 |
| match-tokio | 4.29 | 5.80 | 10.30 | 10.29–10.32 | 7.05 | 2.23 | 1539 | 0/3 |
| match-cpp | 4.35 | 5.19 | 7.61 | 7.61–7.61 | 4.27 | 2.23 | 834 | 0/3 |

## Five-minute deadline per connection

| Server | RSS MiB at 1 | At 1,024 | At 4,096 | Range at 4,096 | Anonymous MiB | Crypto mappings MiB | Growth B/session | Below 7 MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-aot-speed-wheel | 6.44 | 6.85 | 8.07 | 7.95–8.13 | 3.50 | 2.23 | 419 | 0/3 |
| match-tokio | 4.29 | 5.93 | 10.80 | 10.76–10.82 | 7.55 | 2.23 | 1667 | 0/3 |
| match-cpp | 4.36 | 5.20 | 7.62 | 7.61–7.62 | 4.27 | 2.23 | 833 | 0/3 |
