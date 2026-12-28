# One listener and four independent listeners

[Measured revision](https://github.com/davidfowl/rill/commit/b2b928d3b981431965efe4d5e9271bb443fc605c) · [Host and binaries](manifest.txt) · [Trial order](setup.csv)

Three trials per cell. Values are medians. Every row uses four logical CPUs and the same client. Each single-process server pins four event loops. Each four-process deployment uses a separate listener and one worker on each CPU. Each client thread runs on the CPU of its corresponding worker. Compare transports within a deployment.

## Verified WebSocket replies

At saturation the client refills one of 16 FIFO slots per sender. The two paced tests offer 315,000 updates/s in groups of up to 16. Throughput counts replies verified by the four-second cutoff. Scheduled latency and CPU include draining every offered request. Loaded trials add at least one microsecond of client thread CPU per update after the group is due. [Process counters](pressure.csv) · [Individual senders](lanes.csv)

A pass requires over 300K/s verified by cutoff, less than 4.5 µs of server CPU per update and scheduled p99 under 500 µs together. The last column requires both the normal and loaded trial in the same round to pass.

| Server | Saturated k/s | Paced k/s | Server µs | Scheduled p99 µs | Passes | Loaded k/s | Loaded server µs | Loaded p99 µs | Loaded passes | Both |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 250.49 | 275.303 | 5.94 | 564600 | 0/3 | 243.878 | 6.11 | 1143700 | 0/3 | 0/3 |
| 1 × Tokio | 242.48 | 272.476 | 6.18 | 605600 | 0/3 | 252.314 | 6.07 | 975300 | 0/3 | 0/3 |
| 1 × C++ epoll | 252.65 | 282.210 | 5.72 | 472500 | 0/3 | 264.398 | 5.77 | 768200 | 0/3 | 0/3 |
| 4 × Rill | 252.65 | 272.817 | 5.80 | 565500 | 0/3 | 254.707 | 5.75 | 926500 | 0/3 | 0/3 |
| 4 × Tokio | 237.54 | 268.314 | 6.33 | 714800 | 0/3 | 267.115 | 6.29 | 680200 | 0/3 | 0/3 |
| 4 × C++ epoll | 260.51 | 284.765 | 5.55 | 423100 | 0/3 | 262.192 | 5.64 | 804600 | 0/3 | 0/3 |
| 4 × libuv | 248.97 | 272.739 | 6.03 | 573900 | 0/3 | 246.891 | 6.20 | 1051400 | 0/3 | 0/3 |
| 4 × Netty | 186.35 | 190.098 | 11.42 | 2613400 | 0/3 | 196.919 | 11.26 | 2321300 | 0/3 | 0/3 |
| 4 × Kestrel | 136.39 | 153.922 | 17.49 | 4055700 | 0/3 | 144.075 | 17.78 | 4521200 | 0/3 | 0/3 |

## Where time goes

Server and client CPU are microseconds per verified update. Kernel CPU uses process CPU less user CPU. Dispatch p99 measures lateness before encoding. Reply p99 starts at encoding. The last two columns show the share of updates already at least 500 µs late at dispatch and the share that missed by verification. Percentiles are collected independently.

| Server | Load | Server CPU | Kernel CPU | Client CPU | Extra work | Dispatch p99 µs | Reply p99 µs | Late at dispatch | Late at reply |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | scheduled | 5.94 | 5.27 | 8.51 | 0.000 | 564500 | 243 | 99.99% | 100.00% |
| 1 × Rill | loaded | 6.11 | 5.40 | 10.05 | 1.029 | 1143500 | 258 | 99.99% | 100.00% |
| 1 × Tokio | scheduled | 6.18 | 5.11 | 8.51 | 0.000 | 605400 | 249 | 99.99% | 100.00% |
| 1 × Tokio | loaded | 6.07 | 5.05 | 9.60 | 1.028 | 975200 | 248 | 100.00% | 100.00% |
| 1 × C++ epoll | scheduled | 5.72 | 5.40 | 8.44 | 0.000 | 472300 | 239 | 99.99% | 100.00% |
| 1 × C++ epoll | loaded | 5.77 | 5.40 | 9.37 | 1.027 | 768000 | 239 | 99.99% | 100.00% |
| 4 × Rill | scheduled | 5.80 | 5.13 | 8.64 | 0.000 | 565400 | 242 | 99.99% | 100.00% |
| 4 × Rill | loaded | 5.75 | 5.10 | 9.87 | 1.029 | 926300 | 243 | 99.99% | 100.00% |
| 4 × Tokio | scheduled | 6.33 | 5.12 | 8.72 | 0.000 | 714600 | 248 | 99.99% | 100.00% |
| 4 × Tokio | loaded | 6.29 | 5.13 | 8.50 | 1.030 | 680000 | 234 | 99.99% | 100.00% |
| 4 × C++ epoll | scheduled | 5.55 | 5.16 | 8.41 | 0.000 | 423000 | 237 | 99.99% | 100.00% |
| 4 × C++ epoll | loaded | 5.64 | 5.27 | 9.57 | 1.028 | 804500 | 240 | 99.99% | 100.00% |
| 4 × libuv | scheduled | 6.03 | 5.47 | 8.39 | 0.000 | 573700 | 243 | 99.99% | 100.00% |
| 4 × libuv | loaded | 6.20 | 5.57 | 9.87 | 1.029 | 1051300 | 250 | 100.00% | 100.00% |
| 4 × Netty | scheduled | 11.42 | 8.25 | 9.51 | 0.000 | 2613100 | 369 | 99.99% | 100.00% |
| 4 × Netty | loaded | 11.26 | 8.17 | 8.77 | 1.028 | 2321000 | 334 | 100.00% | 100.00% |
| 4 × Kestrel | scheduled | 17.49 | 9.18 | 8.18 | 0.000 | 4055400 | 471 | 100.00% | 100.00% |
| 4 × Kestrel | loaded | 17.78 | 9.42 | 9.24 | 1.030 | 4520800 | 482 | 100.00% | 100.00% |

## Continuous traffic and fairness

All 4,092 active sessions must make progress. Four silent connections must expire. Progress is the least active session’s verified count divided by the busiest one. At saturation latency starts when encoding begins. The final two columns cover the scheduled trials.

| Server | Server µs | Client µs | Server cores | Client cores | Reply p99 µs | Progress | Paced progress | Loaded progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 6.07 | 9.81 | 1.54 | 2.44 | 323 | 97.2% | 96.8% | 96.8% |
| 1 × Tokio | 6.36 | 9.99 | 1.54 | 2.42 | 332 | 96.3% | 98.1% | 98.1% |
| 1 × C++ epoll | 5.85 | 9.89 | 1.48 | 2.49 | 314 | 97.4% | 97.4% | 97.1% |
| 4 × Rill | 5.92 | 9.85 | 1.49 | 2.49 | 325 | 98.8% | 97.1% | 97.1% |
| 4 × Tokio | 6.56 | 10.18 | 1.56 | 2.41 | 339 | 96.7% | 97.1% | 97.4% |
| 4 × C++ epoll | 5.70 | 9.54 | 1.48 | 2.49 | 314 | 98.5% | 97.4% | 96.8% |
| 4 × libuv | 6.19 | 9.79 | 1.55 | 2.43 | 332 | 96.7% | 96.5% | 96.8% |
| 4 × Netty | 11.12 | 10.16 | 2.09 | 1.88 | 435 | 96.2% | 96.2% | 97.4% |
| 4 × Kestrel | 18.57 | 10.33 | 2.54 | 1.43 | 739 | 95.6% | 96.8% | 95.2% |

## HTTP and Redis

HTTP counts verified 1 MiB bodies on eight connections. Redis counts verified GETs across 24 connections, with 16 requests per pipeline. CPU is per body or per GET. Redis p99 covers the complete pipeline. Passes count rates strictly over 80 Gbit/s or 4M GETs/s. [Network counters](network.csv)

| Server | HTTP Gbit/s | Passes | Server µs | Client µs | p99 µs | Redis M GET/s | Passes | Server µs | Client µs | p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 93.65 | 3/3 | 174.197 | 180.607 | 1699 | 3.117 | 0/3 | 0.578 | 0.701 | 778 |
| 1 × Tokio | 96.58 | 3/3 | 169.547 | 175.314 | 1660 | 3.132 | 0/3 | 0.572 | 0.695 | 691 |
| 1 × C++ epoll | 96.68 | 3/3 | 167.205 | 176.538 | 1694 | 3.351 | 0/3 | 0.531 | 0.651 | 610 |
| 4 × Rill | 99.56 | 3/3 | 160.482 | 174.978 | 1610 | 3.153 | 0/3 | 0.562 | 0.699 | 752 |
| 4 × Tokio | 99.57 | 3/3 | 161.925 | 173.725 | 1730 | 3.211 | 0/3 | 0.565 | 0.681 | 554 |
| 4 × C++ epoll | 98.29 | 3/3 | 161.473 | 177.818 | 1649 | 3.228 | 0/3 | 0.547 | 0.685 | 734 |
| 4 × libuv | 97.77 | 3/3 | 162.359 | 178.941 | 1692 | 3.277 | 0/3 | 0.544 | 0.670 | 621 |
| 4 × Netty | 86.76 | 3/3 | 209.290 | 176.531 | 3140 | 2.821 | 0/3 | 0.717 | 0.691 | 484 |
| 4 × Kestrel | 57.72 | 0/3 | 394.130 | 184.063 | 3323 | 1.275 | 0/3 | 2.211 | 0.908 | 1944 |

## Idle memory with five-minute timers

The client upgrades 4,096 connections and verifies an update on each. The table sums all server processes in MiB. RSS counts each shared mapping in each process. PSS apportions those pages. The 7 MiB gate uses aggregate RSS. [Memory samples](resident.csv)

| Server | RSS MiB | PSS MiB | Private MiB | Anonymous MiB | Under 7 MiB |
|---|---:|---:|---:|---:|---:|
| 1 × Rill | 5.65 | 4.11 | 4.00 | 2.00 | 3/3 |
| 1 × Tokio | 9.14 | 7.60 | 7.48 | 6.78 | 0/3 |
| 1 × C++ epoll | 6.78 | 4.09 | 3.75 | 3.52 | 3/3 |
| 4 × Rill | 19.36 | 7.00 | 4.71 | 4.71 | 0/3 |
| 4 × Tokio | 17.17 | 8.27 | 7.25 | 7.25 | 0/3 |
| 4 × C++ epoll | 17.23 | 5.31 | 4.19 | 4.19 | 0/3 |
| 4 × libuv | 13.59 | 6.72 | 6.13 | 5.98 | 0/3 |
| 4 × Netty | 313.95 | 251.90 | 233.52 | 233.13 | 0/3 |
| 4 × Kestrel | 267.96 | 119.09 | 92.44 | 65.18 | 0/3 |
