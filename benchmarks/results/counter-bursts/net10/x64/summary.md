# C# WebSocket counter over TCP with .NET SDK 10.0.405

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 176.59 | 175.50–180.64 | 6.73 | 5.26 | 82.5 | 10.63 | 0/4 |
| 1 | candidate | 184.80 | 182.24–194.40 | 6.48 | 4.99 | 76.5 | 10.62 | 4/4 |
| 4 | baseline | 411.67 | 410.79–414.75 | 3.47 | 2.03 | 133.0 | 10.67 | 0/4 |
| 4 | candidate | 691.39 | 663.01–764.07 | 1.71 | 1.35 | 86.0 | 10.65 | 4/4 |
| 7 | baseline | 448.36 | 445.04–450.92 | 3.26 | 1.76 | 238.5 | 10.65 | 0/4 |
| 7 | candidate | 1227.16 | 1141.10–1251.00 | 0.96 | 0.76 | 95.5 | 10.66 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 12453056 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 25207984 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 346.59 | 341.77–350.85 | 5.43 | 5.55 | 144.0 | — | 2/4 |
| Continuous | candidate | 345.74 | 329.21–352.70 | 5.45 | 5.66 | 138.5 | — | 2/4 |
| 315K/s | baseline | 261.71 | 256.86–268.24 | 5.78 | 6.06 | 89.0 | 816.40 | 2/4 |
| 315K/s | candidate | 259.34 | 258.43–267.31 | 5.80 | 6.12 | 88.5 | 837.80 | 2/4 |

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
