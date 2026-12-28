# C# WebSocket counter over TCP with .NET SDK 10.0.405

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 71.44 | 70.13–84.54 | 9.34 | 13.99 | 179.0 | 8.64 | 2/4 |
| 1 | candidate | 72.24 | 71.43–86.21 | 9.15 | 13.82 | 177.5 | 8.63 | 2/4 |
| 4 | baseline | 294.72 | 281.84–327.41 | 3.90 | 3.39 | 160.0 | 8.64 | 3/4 |
| 4 | candidate | 286.57 | 262.64–337.34 | 2.42 | 3.49 | 179.0 | 8.64 | 1/4 |
| 7 | baseline | 408.18 | 405.68–409.32 | 3.35 | 2.40 | 211.0 | 8.64 | 0/4 |
| 7 | candidate | 481.31 | 469.12–594.80 | 1.33 | 2.08 | 186.0 | 8.64 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 9383216 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 10505744 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 206.07 | 198.47–213.97 | 7.55 | 9.66 | 193.5 | — | 1/4 |
| Continuous | candidate | 208.88 | 198.14–218.91 | 7.46 | 9.53 | 190.5 | — | 3/4 |
| 315K/s | baseline | 194.42 | 191.06–205.81 | 7.63 | 9.81 | 154.0 | 2463.95 | 1/4 |
| 315K/s | candidate | 199.95 | 193.78–207.46 | 7.58 | 9.27 | 144.5 | 2264.20 | 3/4 |

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
