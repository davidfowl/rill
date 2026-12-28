# Spans at the native boundary

[Measured revision](https://github.com/davidfowl/rill/commit/6962618410d2b26e16087746eb3775ddc1f2d7cc) · [Builds](manifest.txt) · [WebSocket](pressure.csv) · [Task snapshots](tasks.csv) · [HTTP and Redis](network.csv)

The pointer build uses [the earlier revision](https://github.com/davidfowl/rill/commit/2f97073cd6f8190096075e3c3e3565e3fc821874). Both versions use the original forward scheduler.

Four alternating pairs per workload. Each row reports medians. CPU includes user and system time. All 4,092 active sessions progressed and four silent sessions expired in every WebSocket trial.

## Saturation on one server CPU

Two senders have 24 slots each. Three senders have 16 each. Rolling refills one slot after each reply. The other cases refill whole groups. Tail checks the final position first. Switches count all voluntary client switches per thousand replies. Progress divides minimum by maximum session count.

| Read | Server | k/s | Server µs | Kernel µs | Client µs | Switches/1K | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| rolling | pointer | 188.14 | 5.32 | 4.81 | 5.64 | 359.4 | 359 | 98.4% |
| rolling | span | 190.37 | 5.25 | 4.80 | 5.60 | 348.4 | 288 | 98.9% |
| two | pointer | 187.96 | 5.32 | 4.85 | 5.26 | 501.1 | 172 | 99.5% |
| two | span | 187.48 | 5.33 | 4.89 | 5.26 | 501.1 | 172 | 99.2% |
| three | pointer | 188.33 | 5.31 | 4.83 | 5.19 | 503.1 | 212 | 98.6% |
| three | span | 186.14 | 5.37 | 4.88 | 5.33 | 503.7 | 214 | 98.6% |
| tail | pointer | 216.74 | 4.61 | 4.17 | 4.66 | 62.9 | 222 | 98.4% |
| tail | span | 219.51 | 4.56 | 4.09 | 4.61 | 62.9 | 218 | 98.8% |

## Scheduled FIFO at 315K updates/s

Split uses two sender CPUs and two server CPUs. Shared pairs four workers with four senders. Rate counts replies verified by cutoff. A pass requires over 300K/s, less than 4.5 µs server CPU and scheduled p99 under 500 µs together. All latency columns are µs.

| Layout | Server | k/s | Server µs | Client µs | Dispatch p99 | Reply p99 | Scheduled p99 | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| split | pointer | 314.992 | 4.63 | 4.71 | 2821 | 67 | 2867 | 0/4 |
| split | span | 314.992 | 4.65 | 4.75 | 3445 | 67 | 3491 | 0/4 |
| shared | pointer | 314.988 | 3.16 | 4.35 | 67 | 116 | 170 | 4/4 |
| shared | span | 314.988 | 3.19 | 4.35 | 67 | 117 | 172 | 4/4 |

## Ordinary 1 MiB HTTP and pipelined Redis

Rates are body Gbit/s or millions of verified GETs/s. Four workers share CPUs with the client. CPU is µs per response or GET. Redis latency covers a group of 16.

| Workload | Server | Rate | Server CPU | Client CPU | p99 µs | Rate passes |
|---|---:|---:|---:|---:|---:|---:|
| http | pointer | 138.900 | 153.081 | 87.456 | 675 | 4/4 |
| http | span | 139.416 | 152.887 | 87.530 | 701 | 4/4 |
| redis | pointer | 8.997 | 0.215 | 0.229 | 208 | 4/4 |
| redis | span | 9.031 | 0.213 | 0.229 | 189 | 4/4 |

## Strict improvements in four pairs

Counts compare span with pointer in the same round. Scheduled rate uses the four-second cutoff.

| Workload | Higher rate | Lower server CPU | Lower client CPU | Lower p99 |
|---|---:|---:|---:|---:|
| rolling | 3 | 3 | 3 | 3 |
| split | 0 | 1 | 0 | 2 |
| http | 3 | 4 | 1 | 2 |
| three | 1 | 1 | 1 | 1 |
| tail | 4 | 4 | 2 | 4 |
| shared | 1 | 1 | 2 | 1 |
| redis | 2 | 2 | 3 | 2 |
| two | 2 | 2 | 2 | 1 |

## Native AOT and separate allocation controls

Sizes are bytes from the Native AOT symbols. An absent symbol can be inlined. Allocation counts use separate JIT processes with two Server GC workers, eight clients and a positive control per worker.

| Build | Executable | recv | send | Epoll.Wait | Epoll.WaitNative | HTTP B | Redis B | WS B |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [pointer](pointer.asm) | 2242936 | 316 | 316 | 328 | 540 | 0 | 0 | 0 |
| [span](span.asm) | 2242952 | 324 | 324 | 420 | 476 | 0 | 0 | 0 |
