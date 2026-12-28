# C# WebSocket counter over TCP with .NET SDK 11.0.101

Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.

## Buffered updates

One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.

| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | baseline | 129.94 | 108.90–133.81 | 9.32 | 7.59 | 115.5 | 10.56 | 4/4 |
| 1 | candidate | 129.02 | 99.00–131.71 | 9.37 | 7.64 | 116.0 | 10.51 | 0/4 |
| 4 | baseline | 270.61 | 268.78–271.40 | 5.60 | 3.50 | 189.5 | 10.53 | 0/4 |
| 4 | candidate | 474.13 | 392.63–525.32 | 2.35 | 2.11 | 123.0 | 10.51 | 4/4 |
| 7 | baseline | 286.15 | 283.92–288.76 | 5.43 | 3.11 | 372.0 | 10.51 | 0/4 |
| 7 | candidate | 723.76 | 660.55–905.64 | 1.36 | 1.37 | 129.5 | 10.54 | 4/4 |

## Server GC during burst trials

Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.

| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |
|---|---:|---:|---:|---:|---:|---:|---:|
| baseline | 8187328 | 0 | 0 | 0 | 0 | 0 | 4120 |
| candidate | 16106432 | 0 | 0 | 0 | 0 | 0 | 4120 |

## One outstanding update per active connection

Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.

| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Continuous | baseline | 207.18 | 202.47–208.47 | 8.08 | 9.58 | 194.5 | — | 3/4 |
| Continuous | candidate | 205.66 | 197.45–207.09 | 8.19 | 9.63 | 245.5 | — | 1/4 |
| 315K/s | baseline | 193.58 | 192.25–200.02 | 8.14 | 9.60 | 145.5 | 2453.20 | 1/4 |
| 315K/s | candidate | 195.30 | 195.01–195.66 | 8.12 | 9.56 | 144.0 | 2398.10 | 3/4 |

[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)
