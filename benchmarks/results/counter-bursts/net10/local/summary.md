# C# WebSocket counter over TCP with .NET SDK 10.0.405

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 111.49 | 97.97–135.30 | 6.32 | 8.21 | 250.5 | 7.20 | 1/4 |
| 1 | candidate | 112.10 | 101.79–120.32 | 6.25 | 8.03 | 261.0 | 7.14 | 3/4 |
| 4 | baseline | 381.61 | 355.75–410.03 | 2.85 | 2.21 | 260.5 | 7.13 | 1/4 |
| 4 | candidate | 438.73 | 395.22–523.80 | 1.48 | 2.09 | 232.0 | 7.20 | 3/4 |
| 7 | baseline | 487.80 | 352.82–542.83 | 2.58 | 1.53 | 342.0 | 7.19 | 0/4 |
| 7 | candidate | 816.37 | 704.00–821.13 | 0.89 | 1.11 | 208.5 | 7.15 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 11569936 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 16203328 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 279.40 | 260.20–305.50 | 5.87 | 6.06 | 287.5 | — | 1/4 |
| Continuous | candidate | 276.04 | 259.80–328.83 | 5.96 | 6.03 | 307.5 | — | 3/4 |
| 315K/s | baseline | 234.32 | 216.30–247.74 | 5.85 | 6.51 | 207.5 | 1343.65 | 2/4 |
| 315K/s | candidate | 238.90 | 219.06–264.64 | 5.63 | 6.44 | 195.0 | 1210.10 | 2/4 |

## Separate strace windows at depth seven

One 1.5-second sample per server. Successful sendto calls only. The interval can split a burst. Tracing changes scheduling and these runs are excluded above.

| Build | Sends | 18 B sends | 126 B sends | Bytes sent | Sends per seven replies |
|---|---:|---:|---:|---:|---:|
| baseline | 36304 | 36304 | 0 | 653472 | 7.000 |
| candidate | 19501 | 0 | 19501 | 2457126 | 1.000 |

[System calls](trace.csv) · [Traced runs](traced.csv)

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
