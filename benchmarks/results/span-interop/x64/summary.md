# Spans at the native boundary

[Measured revision](https://github.com/davidfowl/rill/commit/6962618410d2b26e16087746eb3775ddc1f2d7cc) · [Builds](manifest.txt) · [WebSocket](pressure.csv) · [Task snapshots](tasks.csv) · [HTTP and Redis](network.csv)

The pointer build uses [the earlier revision](https://github.com/davidfowl/rill/commit/2f97073cd6f8190096075e3c3e3565e3fc821874). Both versions use the original forward scheduler.

Four alternating pairs per workload. Each row reports medians. CPU includes user and system time. All 4,092 active sessions progressed and four silent sessions expired in every WebSocket trial.

## Saturation on one server CPU

Two senders have 24 slots each. Three senders have 16 each. Rolling refills one slot after each reply. The other cases refill whole groups. Tail checks the final position first. Switches count all voluntary client switches per thousand replies. Progress divides minimum by maximum session count.

| Read | Server | k/s | Server µs | Kernel µs | Client µs | Switches/1K | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| rolling | pointer | 151.87 | 6.59 | 5.79 | 6.83 | 451.3 | 430 | 98.3% |
| rolling | span | 159.11 | 6.29 | 5.59 | 6.61 | 433.5 | 355 | 98.7% |
| two | pointer | 180.50 | 5.30 | 4.90 | 7.15 | 304.5 | 182 | 99.4% |
| two | span | 183.53 | 5.21 | 4.80 | 7.26 | 272.7 | 172 | 99.2% |
| three | pointer | 145.25 | 6.89 | 6.19 | 8.47 | 642.2 | 342 | 98.2% |
| three | span | 157.09 | 6.37 | 5.70 | 7.21 | 638.2 | 281 | 98.6% |
| tail | pointer | 221.38 | 4.51 | 4.10 | 4.75 | 62.8 | 254 | 96.0% |
| tail | span | 222.92 | 4.48 | 4.08 | 4.82 | 62.8 | 241 | 96.0% |

## Scheduled FIFO at 315K updates/s

Split uses two sender CPUs and two server CPUs. Shared pairs four workers with four senders. Rate counts replies verified by cutoff. A pass requires over 300K/s, less than 4.5 µs server CPU and scheduled p99 under 500 µs together. All latency columns are µs.

| Layout | Server | k/s | Server µs | Client µs | Dispatch p99 | Reply p99 | Scheduled p99 | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| split | pointer | 264.827 | 6.38 | 7.09 | 755750 | 110 | 755800 | 0/4 |
| split | span | 272.226 | 6.15 | 6.88 | 617150 | 106 | 617200 | 0/4 |
| shared | pointer | 314.988 | 3.31 | 3.94 | 170 | 141 | 298 | 3/4 |
| shared | span | 314.988 | 3.23 | 3.94 | 84 | 129 | 201 | 4/4 |

## Ordinary 1 MiB HTTP and pipelined Redis

Rates are body Gbit/s or millions of verified GETs/s. Four workers share CPUs with the client. CPU is µs per response or GET. Redis latency covers a group of 16.

| Workload | Server | Rate | Server CPU | Client CPU | p99 µs | Rate passes |
|---|---:|---:|---:|---:|---:|---:|
| http | pointer | 84.371 | 183.552 | 212.216 | 1750 | 4/4 |
| http | span | 83.585 | 187.261 | 213.081 | 1779 | 4/4 |
| redis | pointer | 7.122 | 0.268 | 0.290 | 178 | 4/4 |
| redis | span | 7.073 | 0.271 | 0.291 | 173 | 4/4 |

## Strict improvements in four pairs

Counts compare span with pointer in the same round. Scheduled rate uses the four-second cutoff.

| Workload | Higher rate | Lower server CPU | Lower client CPU | Lower p99 |
|---|---:|---:|---:|---:|
| rolling | 4 | 4 | 4 | 4 |
| split | 3 | 3 | 3 | 3 |
| http | 1 | 0 | 2 | 1 |
| three | 2 | 2 | 2 | 3 |
| tail | 2 | 2 | 3 | 3 |
| shared | 2 | 3 | 2 | 3 |
| redis | 1 | 1 | 1 | 2 |
| two | 3 | 3 | 1 | 3 |

## Native AOT and separate allocation controls

Sizes are bytes from the Native AOT symbols. An absent symbol can be inlined. Allocation counts use separate JIT processes with two Server GC workers, eight clients and a positive control per worker.

| Build | Executable | recv | send | Epoll.Wait | Epoll.WaitNative | HTTP B | Redis B | WS B |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [pointer](pointer.asm) | 2218528 | 256 | 256 | 244 | 475 | 0 | 0 | 0 |
| [span](span.asm) | 2218560 | 273 | 273 | 310 | 423 | 0 | 0 | 0 |
