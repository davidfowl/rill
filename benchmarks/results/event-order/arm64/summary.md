# Publication within an epoll batch

[Measured revision](https://github.com/davidfowl/rill/commit/2f97073cd6f8190096075e3c3e3565e3fc821874) · [Builds](manifest.txt) · [WebSocket](pressure.csv) · [Task snapshots](tasks.csv) · [HTTP and Redis](network.csv)

The reverse build changes only how the worker visits the events returned from one poll. Neither build reorders work already queued.

Four alternating pairs per workload. Each row reports medians. CPU includes user and system time. All 4,092 active sessions progressed and four silent sessions expired in every WebSocket trial.

## Saturation on one server CPU

Two senders have 24 slots each. Three senders have 16 each. Rolling refills one slot after each reply. The other cases refill whole groups. Tail checks the final position first. Switches count all voluntary client switches per thousand replies. Progress divides minimum by maximum session count.

| Read | Server | k/s | Server µs | Kernel µs | Client µs | Switches/1K | Reply p99 µs | Progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| rolling | forward | 130.16 | 7.70 | 7.08 | 10.81 | 385.5 | 453 | 98.4% |
| rolling | reverse | 157.91 | 6.34 | 5.83 | 9.25 | 89.4 | 356 | 98.4% |
| two | forward | 119.52 | 8.37 | 7.70 | 10.07 | 577.1 | 327 | 99.1% |
| two | reverse | 150.99 | 6.25 | 5.66 | 9.20 | 74.5 | 209 | 99.3% |
| three | forward | 114.90 | 8.70 | 8.00 | 10.58 | 610.8 | 429 | 98.7% |
| three | reverse | 150.51 | 6.49 | 5.91 | 8.99 | 117.8 | 277 | 98.6% |
| tail | forward | 166.01 | 6.02 | 5.49 | 7.86 | 63.0 | 296 | 98.4% |
| tail | reverse | 151.44 | 6.48 | 5.97 | 8.96 | 114.4 | 344 | 98.0% |

## Scheduled FIFO at 315K updates/s

Split uses two sender CPUs and two server CPUs. Shared pairs four workers with four senders. Rate counts replies verified by cutoff. A pass requires over 300K/s, less than 4.5 µs server CPU and scheduled p99 under 500 µs together. All latency columns are µs.

| Layout | Server | k/s | Server µs | Client µs | Dispatch p99 | Reply p99 | Scheduled p99 | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| split | forward | 218.145 | 7.34 | 8.98 | 1744250 | 138 | 1744350 | 0/4 |
| split | reverse | 232.317 | 7.10 | 8.54 | 1463650 | 134 | 1463750 | 0/4 |
| shared | forward | 269.543 | 6.00 | 8.75 | 661900 | 237 | 662100 | 0/4 |
| shared | reverse | 259.372 | 6.20 | 9.06 | 828000 | 245 | 828150 | 0/4 |

## Ordinary 1 MiB HTTP and pipelined Redis

Rates are body Gbit/s or millions of verified GETs/s. Four workers share CPUs with the client. CPU is µs per response or GET. Redis latency covers a group of 16.

| Workload | Server | Rate | Server CPU | Client CPU | p99 µs | Rate passes |
|---|---:|---:|---:|---:|---:|---:|
| http | forward | 96.995 | 167.318 | 176.471 | 1673 | 4/4 |
| http | reverse | 98.930 | 164.684 | 172.894 | 1744 | 4/4 |
| redis | forward | 3.165 | 0.564 | 0.695 | 742 | 0/4 |
| redis | reverse | 3.235 | 0.551 | 0.679 | 205 | 0/4 |

## Strict improvements in four pairs

Counts compare reverse with forward in the same round. Scheduled rate uses the four-second cutoff.

| Workload | Higher rate | Lower server CPU | Lower client CPU | Lower p99 |
|---|---:|---:|---:|---:|
| rolling | 4 | 4 | 4 | 4 |
| split | 3 | 2 | 3 | 3 |
| http | 4 | 4 | 4 | 0 |
| three | 4 | 4 | 4 | 4 |
| tail | 0 | 0 | 1 | 0 |
| shared | 1 | 0 | 1 | 1 |
| redis | 4 | 4 | 4 | 4 |
| two | 4 | 4 | 4 | 4 |
