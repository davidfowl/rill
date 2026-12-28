# C# WebSocket counter over TCP with .NET SDK 10.0.405

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 113.38 | 106.36–128.55 | 5.56 | 8.00 | 235.5 | 7.13 | 2/4 |
| 1 | candidate | 116.70 | 103.29–124.21 | 5.93 | 7.66 | 241.5 | 7.17 | 2/4 |
| 4 | baseline | 415.26 | 342.71–439.21 | 2.55 | 2.11 | 240.0 | 7.13 | 1/4 |
| 4 | candidate | 429.96 | 343.99–486.08 | 1.59 | 2.10 | 227.0 | 7.14 | 3/4 |
| 7 | baseline | 458.41 | 436.69–488.04 | 2.66 | 1.60 | 375.0 | 7.10 | 0/4 |
| 7 | candidate | 813.79 | 706.77–851.99 | 0.82 | 1.13 | 226.5 | 7.13 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 11747424 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 16012208 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 300.46 | 277.03–343.79 | 5.07 | 5.97 | 263.0 | — | 2/4 |
| Continuous | candidate | 310.47 | 292.50–314.50 | 4.55 | 5.96 | 273.0 | — | 2/4 |
| 315K/s | baseline | 222.63 | 214.25–250.18 | 5.71 | 6.71 | 205.0 | 1422.55 | 0/4 |
| 315K/s | candidate | 259.12 | 244.04–267.34 | 5.06 | 6.31 | 180.5 | 880.70 | 4/4 |

## Separate strace windows at depth seven

One 1.5-second sample per server. Successful sendto calls only. The interval can split a burst. Tracing changes scheduling and these runs are excluded above.

| Build | Sends | 18 B sends | 126 B sends | Bytes sent | Sends per seven replies |
|---|---:|---:|---:|---:|---:|
| baseline | 41691 | 41691 | 0 | 750438 | 7.000 |
| candidate | 25169 | 0 | 25169 | 3171294 | 1.000 |

[System calls](trace.csv) · [Traced runs](traced.csv)

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
