# C# WebSocket counter over TCP with .NET SDK 10.0.405

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 174.50 | 172.87–178.38 | 5.36 | 5.70 | 84.5 | 8.63 | 2/4 |
| 1 | candidate | 175.06 | 173.57–175.41 | 5.33 | 5.67 | 84.5 | 8.64 | 2/4 |
| 4 | baseline | 512.89 | 510.64–515.31 | 2.59 | 1.91 | 81.5 | 8.64 | 0/4 |
| 4 | candidate | 703.28 | 678.94–713.11 | 1.34 | 1.42 | 84.5 | 8.63 | 4/4 |
| 7 | baseline | 574.80 | 574.15–575.86 | 2.48 | 1.50 | 182.5 | 8.64 | 0/4 |
| 7 | candidate | 1190.19 | 1177.75–1230.99 | 0.77 | 0.84 | 87.5 | 8.63 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 15155120 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 24860864 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 443.87 | 439.89–447.26 | 4.32 | 4.36 | 100.0 | — | 4/4 |
| Continuous | candidate | 436.89 | 426.09–446.13 | 4.37 | 4.41 | 123.5 | — | 0/4 |
| 315K/s | baseline | 314.99 | 314.99–314.99 | 4.80 | 5.84 | 71.5 | 3.91 | 2/4 |
| 315K/s | candidate | 314.99 | 311.84–314.99 | 4.82 | 5.86 | 73.0 | 20.78 | 0/4 |

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
