# C# WebSocket counter over TCP with .NET SDK 10.0.405

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 81.34 | 81.22–82.00 | 13.03 | 12.26 | 145.0 | 10.63 | 3/4 |
| 1 | candidate | 81.14 | 75.65–81.56 | 13.06 | 12.30 | 150.5 | 10.62 | 1/4 |
| 4 | baseline | 177.43 | 176.90–179.70 | 8.68 | 4.93 | 297.5 | 10.61 | 0/4 |
| 4 | candidate | 323.08 | 321.94–323.54 | 3.29 | 3.09 | 142.5 | 10.63 | 4/4 |
| 7 | baseline | 118.30 | 117.87–118.47 | 13.71 | 3.58 | 937.5 | 10.66 | 0/4 |
| 7 | candidate | 563.59 | 450.28–565.55 | 1.89 | 1.77 | 145.0 | 10.62 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 4531312 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 11262624 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 169.23 | 166.83–170.58 | 11.21 | 11.59 | 291.0 | — | 2/4 |
| Continuous | candidate | 169.85 | 167.18–170.27 | 11.19 | 11.52 | 285.5 | — | 2/4 |
| 315K/s | baseline | 131.00 | 130.28–133.03 | 12.08 | 12.63 | 194.0 | 5417.60 | 1/4 |
| 315K/s | candidate | 132.54 | 128.47–133.62 | 12.17 | 12.72 | 221.0 | 5533.50 | 3/4 |

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
