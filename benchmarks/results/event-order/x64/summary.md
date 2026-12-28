# Publication within an epoll batch

[Measured revision](https://github.com/davidfowl/rill/commit/2f97073cd6f8190096075e3c3e3565e3fc821874) · [Builds](manifest.txt) · [WebSocket](pressure.csv) · [Task snapshots](tasks.csv) · [HTTP and Redis](network.csv)

The reverse build changes only how the worker visits the events returned from one poll. Neither build reorders work already queued.

Four alternating pairs per workload. Each row reports medians. CPU includes user and system time. All 4,092 active sessions progressed and four silent sessions expired in every WebSocket trial.

## Saturation on one server CPU

Two senders have 24 slots each. Three senders have 16 each. Rolling refills one slot after each reply. The other cases refill whole groups. Tail checks the final position first. Switches count all voluntary client switches per thousand replies. Progress divides minimum by maximum session count.

| Read | Server | k/s | Server µs | Kernel µs | Client µs | Switches/1K | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| rolling | forward | 116.81 | 8.55 | 7.88 | 10.97 | 511.0 | 745 | 98.3% |
| rolling | reverse | 137.16 | 7.30 | 6.69 | 9.53 | 87.4 | 604 | 96.3% |
| two | forward | 144.35 | 6.87 | 6.34 | 10.23 | 292.2 | 217 | 99.3% |
| two | reverse | 144.38 | 6.64 | 6.10 | 9.37 | 72.5 | 236 | 99.3% |
| three | forward | 107.81 | 9.25 | 8.59 | 12.89 | 875.5 | 657 | 98.1% |
| three | reverse | 136.32 | 7.30 | 6.68 | 9.93 | 115.2 | 349 | 98.1% |
| tail | forward | 142.86 | 6.99 | 6.40 | 8.40 | 63.0 | 393 | 91.7% |
| tail | reverse | 132.95 | 7.47 | 6.84 | 9.98 | 117.2 | 554 | 98.5% |

## Scheduled FIFO at 315K updates/s

Split uses two sender CPUs and two server CPUs. Shared pairs four workers with four senders. Rate counts replies verified by cutoff. A pass requires over 300K/s, less than 4.5 µs server CPU and scheduled p99 under 500 µs together. All latency columns are µs.

| Layout | Server | k/s | Server µs | Client µs | Dispatch p99 | Reply p99 | Scheduled p99 | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| split | forward | 206.978 | 8.41 | 9.57 | 2083550 | 148 | 2083600 | 0/4 |
| split | reverse | 201.343 | 8.46 | 9.66 | 2147950 | 151 | 2148050 | 0/4 |
| shared | forward | 244.948 | 7.29 | 9.03 | 1163800 | 262 | 1164000 | 0/4 |
| shared | reverse | 233.977 | 7.46 | 9.43 | 1353000 | 295 | 1353200 | 0/4 |

## Ordinary 1 MiB HTTP and pipelined Redis

Rates are body Gbit/s or millions of verified GETs/s. Four workers share CPUs with the client. CPU is µs per response or GET. Redis latency covers a group of 16.

| Workload | Server | Rate | Server CPU | Client CPU | p99 µs | Rate passes |
|---|---:|---:|---:|---:|---:|---:|
| http | forward | 133.421 | 152.604 | 97.157 | 933 | 4/4 |
| http | reverse | 132.586 | 153.642 | 97.434 | 831 | 4/4 |
| redis | forward | 3.588 | 0.529 | 0.578 | 432 | 0/4 |
| redis | reverse | 3.559 | 0.532 | 0.579 | 191 | 0/4 |

## Strict improvements in four pairs

Counts compare reverse with forward in the same round. Scheduled rate uses the four-second cutoff.

| Workload | Higher rate | Lower server CPU | Lower client CPU | Lower p99 |
|---|---:|---:|---:|---:|
| rolling | 4 | 4 | 4 | 3 |
| split | 1 | 1 | 1 | 1 |
| http | 2 | 2 | 2 | 2 |
| three | 4 | 4 | 4 | 4 |
| tail | 0 | 0 | 0 | 2 |
| shared | 1 | 1 | 1 | 1 |
| redis | 1 | 1 | 1 | 4 |
| two | 3 | 3 | 4 | 2 |
