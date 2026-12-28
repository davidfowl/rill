# C# WebSocket counter over TCP with .NET SDK 11.0.101

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 74.04 | 70.22–97.40 | 8.94 | 13.49 | 163.0 | 8.69 | 1/4 |
| 1 | candidate | 78.49 | 78.16–107.13 | 8.87 | 12.71 | 153.0 | 8.69 | 3/4 |
| 4 | baseline | 289.35 | 267.79–343.26 | 3.73 | 3.46 | 149.5 | 8.69 | 3/4 |
| 4 | candidate | 287.39 | 263.05–314.86 | 2.28 | 3.49 | 163.5 | 8.68 | 1/4 |
| 7 | baseline | 426.35 | 416.00–431.49 | 3.26 | 2.28 | 214.5 | 8.69 | 0/4 |
| 7 | candidate | 518.97 | 487.80–646.50 | 1.30 | 1.93 | 160.5 | 8.69 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 9617312 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 11002064 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 223.58 | 206.79–230.87 | 7.02 | 8.90 | 180.0 | — | 0/4 |
| Continuous | candidate | 227.80 | 219.66–239.28 | 6.87 | 8.74 | 169.0 | — | 4/4 |
| 315K/s | baseline | 218.09 | 203.96–232.03 | 6.91 | 8.67 | 132.5 | 1759.55 | 1/4 |
| 315K/s | candidate | 218.59 | 208.28–230.91 | 6.88 | 8.56 | 127.5 | 1727.60 | 3/4 |

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
