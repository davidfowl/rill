# C# WebSocket counter over TCP with .NET SDK 11.0.101

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 118.53 | 110.79–128.95 | 5.94 | 7.82 | 219.5 | 7.13 | 3/4 |
| 1 | candidate | 113.36 | 106.73–122.93 | 6.62 | 8.04 | 228.0 | 7.17 | 1/4 |
| 4 | baseline | 374.61 | 364.56–411.12 | 2.95 | 2.28 | 275.5 | 7.13 | 0/4 |
| 4 | candidate | 428.73 | 407.90–454.15 | 1.55 | 2.03 | 277.0 | 7.13 | 4/4 |
| 7 | baseline | 490.74 | 390.79–516.42 | 2.57 | 1.53 | 336.0 | 7.13 | 0/4 |
| 7 | candidate | 758.62 | 751.42–826.17 | 0.94 | 1.17 | 227.0 | 7.13 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 11672160 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 15812768 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 275.70 | 268.45–318.90 | 6.03 | 5.80 | 276.0 | — | 2/4 |
| Continuous | candidate | 282.85 | 258.33–285.70 | 5.96 | 6.03 | 274.0 | — | 2/4 |
| 315K/s | baseline | 227.38 | 201.61–234.14 | 6.29 | 6.41 | 199.5 | 1518.95 | 2/4 |
| 315K/s | candidate | 236.47 | 207.89–246.00 | 6.30 | 6.29 | 187.0 | 1412.05 | 2/4 |

## Separate strace windows at depth seven

One 1.5-second sample per server. Successful sendto calls only. The interval can split a burst. Tracing changes scheduling and these runs are excluded above.

| Build | Sends | 18 B sends | 126 B sends | Bytes sent | Sends per seven replies |
|---|---:|---:|---:|---:|---:|
| baseline | 42431 | 42431 | 0 | 763758 | 7.000 |
| candidate | 26191 | 0 | 26191 | 3300066 | 1.000 |

[System calls](trace.csv) · [Traced runs](traced.csv)

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
