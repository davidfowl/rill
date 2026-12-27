# WebSocket resident memory and client wakeups

Linux smaps medians over 3 fresh servers per setting. Ranges include all runs. The last column counts runs below 7 MiB at 4,096 sessions. Growth divides each process’s RSS change by 4,095 additional sessions.

## No deadline

| Server | RSS MiB at 1 | At 1,024 | At 4,096 | Range at 4,096 | Anonymous MiB | Crypto mappings MiB | Growth B/session | Below 7 MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-reference | 6.12 | 6.45 | 7.45 | 7.44–7.45 | 3.05 | 2.46 | 339 | 0/3 |
| aot | 6.12 | 6.27 | 6.71 | 6.71–6.77 | 2.32 | 2.46 | 152 | 3/3 |
| aot-small | 5.84 | 6.00 | 6.44 | 6.43–6.50 | 2.30 | 2.46 | 152 | 3/3 |
| match-aot | 5.89 | 6.19 | 7.11 | 7.05–7.11 | 2.88 | 2.23 | 311 | 0/3 |
| match-aot-small | 5.68 | 5.98 | 6.90 | 6.89–6.90 | 2.86 | 2.23 | 311 | 3/3 |
| match-tokio | 4.14 | 5.64 | 10.14 | 10.08–10.24 | 6.97 | 2.23 | 1536 | 0/3 |
| match-cpp | 4.34 | 5.15 | 7.57 | 7.57–7.57 | 4.23 | 2.23 | 827 | 0/3 |

## Five-minute deadline per connection

| Server | RSS MiB at 1 | At 1,024 | At 4,096 | Range at 4,096 | Anonymous MiB | Crypto mappings MiB | Growth B/session | Below 7 MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| aot-reference | 6.18 | 6.60 | 7.87 | 7.81–7.88 | 3.42 | 2.46 | 433 | 0/3 |
| aot | 6.12 | 6.38 | 7.10 | 7.09–7.10 | 2.71 | 2.46 | 250 | 0/3 |
| aot-small | 5.90 | 6.16 | 6.88 | 6.85–6.88 | 2.67 | 2.46 | 250 | 3/3 |
| match-aot | 5.90 | 6.31 | 7.51 | 7.50–7.52 | 3.28 | 2.23 | 413 | 0/3 |
| match-aot-small | 5.68 | 6.09 | 7.30 | 7.29–7.30 | 3.25 | 2.23 | 413 | 0/3 |
| match-tokio | 4.17 | 5.79 | 10.67 | 10.63–10.74 | 7.47 | 2.23 | 1664 | 0/3 |
| match-cpp | 4.34 | 5.16 | 7.57 | 7.57–7.58 | 4.23 | 2.23 | 828 | 0/3 |

## Diagnostic build with 1 server worker

| Client retries | k updates/s | Range | p99 µs | Server µs/update | Kernel µs/update | Send µs/update | Client cores | Client µs/update | Voluntary client switches/1k | Empty reads/update | Fallback % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 0 | 90.9 | 90.4–103.1 | 4302 | 9.82 | 7.57 | 5.73 | 1.17 | 12.89 | 198 | 0.00 | — |
| 8 | 97.9 | 83.0–100.1 | 3900 | 9.51 | 7.59 | 5.98 | 1.15 | 11.70 | 209 | 1.79 | 21.33 |
| 64 | 132.3 | 109.4–133.3 | 2304 | 7.37 | 5.82 | 4.50 | 1.47 | 11.13 | 123 | 12.64 | 12.55 |

Medians over 3 trials. The send column estimates worker CPU inside the send call, including interop. The kernel column covers the whole server process. These columns overlap. Fallback counts clients exhausting all probes before a blocking read. A blocking read may return immediately.

## Diagnostic build with 2 server workers

| Client retries | k updates/s | Range | p99 µs | Server µs/update | Kernel µs/update | Send µs/update | Client cores | Client µs/update | Voluntary client switches/1k | Empty reads/update | Fallback % |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 0 | 190.9 | 105.1–216.2 | 2032 | 6.72 | 5.12 | 4.12 | 1.80 | 9.41 | 4 | 0.00 | — |
| 8 | 180.0 | 165.5–189.0 | 2108 | 6.93 | 5.35 | 4.17 | 1.78 | 9.88 | 4 | 0.04 | 0.44 |
| 64 | 220.8 | 189.2–225.7 | 1107 | 6.19 | 4.68 | 3.72 | 1.91 | 8.73 | 1 | 0.12 | 0.13 |

Medians over 3 trials. The send column estimates worker CPU inside the send call, including interop. The kernel column covers the whole server process. These columns overlap. Fallback counts clients exhausting all probes before a blocking read. A blocking read may return immediately.
