# One listener and four independent listeners

[Measured revision](https://github.com/davidfowl/rill/commit/b2b928d3b981431965efe4d5e9271bb443fc605c) · [Host and binaries](manifest.txt) · [Trial order](setup.csv)

Three trials per cell. Values are medians. Every row uses four logical CPUs and the same client. Each single-process server pins four event loops. Each four-process deployment uses a separate listener and one worker on each CPU. Each client thread runs on the CPU of its corresponding worker. Compare transports within a deployment.

## Verified WebSocket replies

At saturation the client refills one of 16 FIFO slots per sender. The two paced tests offer 315,000 updates/s in groups of up to 16. Throughput counts replies verified by the four-second cutoff. Scheduled latency and CPU include draining every offered request. Loaded trials add at least one microsecond of client thread CPU per update after the group is due. [Process counters](pressure.csv) · [Individual senders](lanes.csv)

A pass requires over 300K/s verified by cutoff, less than 4.5 µs of server CPU per update and scheduled p99 under 500 µs together. The last column requires both the normal and loaded trial in the same round to pass.

| Server | Saturated k/s | Paced k/s | Server µs | Scheduled p99 µs | Passes | Loaded k/s | Loaded server µs | Loaded p99 µs | Loaded passes | Both |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 462.88 | 314.988 | 3.79 | 9791 | 0/3 | 314.984 | 4.13 | 28641 | 0/3 | 0/3 |
| 1 × Tokio | 453.04 | 314.984 | 4.38 | 34965 | 0/3 | 314.984 | 4.46 | 42056 | 0/3 | 0/3 |
| 1 × C++ epoll | 477.78 | 314.988 | 3.56 | 5561 | 0/3 | 314.984 | 3.63 | 12305 | 0/3 | 0/3 |
| 4 × Rill | 484.96 | 314.988 | 3.52 | 2144 | 0/3 | 314.988 | 3.63 | 3312 | 0/3 | 0/3 |
| 4 × Tokio | 483.34 | 314.988 | 4.34 | 1872 | 1/3 | 314.984 | 4.37 | 7622 | 0/3 | 0/3 |
| 4 × C++ epoll | 494.76 | 314.988 | 3.58 | 1237 | 1/3 | 314.988 | 3.59 | 20007 | 0/3 | 0/3 |
| 4 × libuv | 464.97 | 314.984 | 4.14 | 2699 | 0/3 | 314.984 | 4.33 | 4787 | 0/3 | 0/3 |
| 4 × Netty | 362.83 | 314.964 | 6.49 | 31269 | 0/3 | 304.558 | 6.24 | 137700 | 0/3 | 0/3 |
| 4 × Kestrel | 258.01 | 246.455 | 10.36 | 947600 | 0/3 | 235.142 | 10.06 | 1277500 | 0/3 | 0/3 |

## Where time goes

Server and client CPU are microseconds per verified update. Kernel CPU uses process CPU less user CPU. Dispatch p99 measures lateness before encoding. Reply p99 starts at encoding. The last two columns show the share of updates already at least 500 µs late at dispatch and the share that missed by verification. Percentiles are collected independently.

| Server | Load | Server CPU | Kernel CPU | Client CPU | Extra work | Dispatch p99 µs | Reply p99 µs | Late at dispatch | Late at reply |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | scheduled | 3.79 | 3.15 | 6.30 | 0.000 | 9640 | 216 | 4.37% | 4.87% |
| 1 × Rill | loaded | 4.13 | 3.41 | 7.64 | 1.066 | 28506 | 258 | 21.91% | 23.23% |
| 1 × Tokio | scheduled | 4.38 | 3.22 | 6.13 | 0.000 | 34834 | 272 | 10.51% | 11.63% |
| 1 × Tokio | loaded | 4.46 | 3.28 | 7.18 | 1.057 | 41920 | 258 | 30.67% | 31.92% |
| 1 × C++ epoll | scheduled | 3.56 | 3.22 | 6.01 | 0.000 | 5369 | 204 | 2.15% | 2.48% |
| 1 × C++ epoll | loaded | 3.63 | 3.24 | 7.19 | 1.059 | 12218 | 210 | 5.97% | 6.40% |
| 4 × Rill | scheduled | 3.52 | 2.98 | 5.93 | 0.000 | 1950 | 200 | 1.39% | 1.74% |
| 4 × Rill | loaded | 3.63 | 3.05 | 7.11 | 1.057 | 3165 | 228 | 4.06% | 4.78% |
| 4 × Tokio | scheduled | 4.34 | 3.13 | 6.46 | 0.000 | 1742 | 214 | 3.09% | 4.23% |
| 4 × Tokio | loaded | 4.37 | 3.19 | 7.27 | 1.066 | 7469 | 234 | 12.62% | 13.62% |
| 4 × C++ epoll | scheduled | 3.58 | 3.17 | 6.12 | 0.000 | 1078 | 205 | 1.68% | 1.98% |
| 4 × C++ epoll | loaded | 3.59 | 3.14 | 7.45 | 1.069 | 19878 | 226 | 10.05% | 10.74% |
| 4 × libuv | scheduled | 4.14 | 3.48 | 5.77 | 0.000 | 2527 | 223 | 3.46% | 3.81% |
| 4 × libuv | loaded | 4.33 | 3.56 | 6.97 | 1.067 | 4615 | 234 | 12.86% | 14.18% |
| 4 × Netty | scheduled | 6.49 | 3.48 | 5.79 | 0.000 | 31096 | 316 | 60.16% | 62.06% |
| 4 × Netty | loaded | 6.24 | 3.54 | 6.75 | 1.068 | 137500 | 335 | 87.19% | 87.75% |
| 4 × Kestrel | scheduled | 10.36 | 3.46 | 5.35 | 0.000 | 947400 | 456 | 100.00% | 100.00% |
| 4 × Kestrel | loaded | 10.06 | 3.38 | 6.64 | 1.066 | 1277300 | 443 | 99.99% | 100.00% |

## Continuous traffic and fairness

All 4,092 active sessions must make progress. Four silent connections must expire. Progress is the least active session’s verified count divided by the busiest one. At saturation latency starts when encoding begins. The final two columns cover the scheduled trials.

| Server | Server µs | Client µs | Server cores | Client cores | Reply p99 µs | Progress | Paced progress | Loaded progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 3.65 | 4.85 | 1.73 | 2.25 | 264 | 89.0% | 94.6% | 90.1% |
| 1 × Tokio | 3.95 | 4.86 | 1.79 | 2.19 | 327 | 95.8% | 96.2% | 93.7% |
| 1 × C++ epoll | 3.52 | 4.83 | 1.65 | 2.33 | 302 | 86.4% | 93.4% | 91.2% |
| 4 × Rill | 3.32 | 4.80 | 1.66 | 2.33 | 290 | 91.6% | 91.7% | 94.0% |
| 4 × Tokio | 3.68 | 4.46 | 1.78 | 2.19 | 255 | 90.9% | 91.3% | 92.5% |
| 4 × C++ epoll | 3.40 | 4.66 | 1.66 | 2.31 | 284 | 92.7% | 93.7% | 95.3% |
| 4 × libuv | 3.92 | 4.62 | 1.81 | 2.15 | 317 | 89.8% | 93.5% | 95.2% |
| 4 × Netty | 5.86 | 5.15 | 2.13 | 1.87 | 373 | 93.5% | 91.9% | 89.6% |
| 4 × Kestrel | 9.93 | 5.55 | 2.56 | 1.43 | 534 | 92.5% | 89.5% | 92.5% |

## HTTP and Redis

HTTP counts verified 1 MiB bodies on eight connections. Redis counts verified GETs across 24 connections, with 16 requests per pipeline. CPU is per body or per GET. Redis p99 covers the complete pipeline. Passes count rates strictly over 80 Gbit/s or 4M GETs/s. [Network counters](network.csv)

| Server | HTTP Gbit/s | Passes | Server µs | Client µs | p99 µs | Redis M GET/s | Passes | Server µs | Client µs | p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 125.71 | 3/3 | 160.249 | 101.940 | 1343 | 8.317 | 3/3 | 0.233 | 0.249 | 132 |
| 1 × Tokio | 147.13 | 3/3 | 137.527 | 95.002 | 974 | 8.343 | 3/3 | 0.228 | 0.251 | 119 |
| 1 × C++ epoll | 116.94 | 3/3 | 176.269 | 106.206 | 1197 | 7.529 | 3/3 | 0.243 | 0.284 | 118 |
| 4 × Rill | 117.53 | 3/3 | 173.367 | 101.014 | 1258 | 7.762 | 3/3 | 0.243 | 0.268 | 126 |
| 4 × Tokio | 115.93 | 3/3 | 167.263 | 113.284 | 1374 | 8.303 | 3/3 | 0.230 | 0.252 | 121 |
| 4 × C++ epoll | 132.81 | 3/3 | 161.171 | 108.674 | 1175 | 8.849 | 3/3 | 0.204 | 0.246 | 119 |
| 4 × libuv | 133.09 | 3/3 | 143.373 | 102.588 | 1251 | 8.242 | 3/3 | 0.228 | 0.257 | 118 |
| 4 × Netty | 102.47 | 3/3 | 230.188 | 96.276 | 3430 | 6.901 | 3/3 | 0.320 | 0.260 | 143 |
| 4 × Kestrel | 68.48 | 0/3 | 369.214 | 118.986 | 3645 | 3.355 | 0/3 | 0.859 | 0.328 | 292 |

## Idle memory with five-minute timers

The client upgrades 4,096 connections and verifies an update on each. The table sums all server processes in MiB. RSS counts each shared mapping in each process. PSS apportions those pages. The 7 MiB gate uses aggregate RSS. [Memory samples](resident.csv)

| Server | RSS MiB | PSS MiB | Private MiB | Anonymous MiB | Under 7 MiB |
|---|---:|---:|---:|---:|---:|
| 1 × Rill | 4.70 | 3.90 | 3.81 | 1.79 | 3/3 |
| 1 × Tokio | 8.41 | 7.64 | 7.57 | 6.82 | 0/3 |
| 1 × C++ epoll | 5.19 | 4.12 | 3.70 | 3.53 | 3/3 |
| 4 × Rill | 15.58 | 6.31 | 4.02 | 4.02 | 0/3 |
| 4 × Tokio | 13.73 | 8.44 | 7.45 | 7.41 | 0/3 |
| 4 × C++ epoll | 10.89 | 5.17 | 4.25 | 4.25 | 0/3 |
| 4 × libuv | 9.76 | 6.45 | 6.00 | 6.00 | 0/3 |
| 4 × Netty | 310.03 | 259.26 | 243.61 | 243.22 | 0/3 |
| 4 × Kestrel | 249.86 | 120.19 | 91.50 | 64.57 | 0/3 |
