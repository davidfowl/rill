# One listener and four independent listeners

[Measured revision](https://github.com/davidfowl/rill/commit/b2b928d3b981431965efe4d5e9271bb443fc605c) · [Host and binaries](manifest.txt) · [Trial order](setup.csv)

Three trials per cell. Values are medians. Every row uses four logical CPUs and the same client. Each single-process server pins four event loops. Each four-process deployment uses a separate listener and one worker on each CPU. Each client thread runs on the CPU of its corresponding worker. Compare transports within a deployment.

## Verified WebSocket replies

At saturation the client refills one of 16 FIFO slots per sender. The two paced tests offer 315,000 updates/s in groups of up to 16. Throughput counts replies verified by the four-second cutoff. Scheduled latency and CPU include draining every offered request. Loaded trials add at least one microsecond of client thread CPU per update after the group is due. [Process counters](pressure.csv) · [Individual senders](lanes.csv)

A pass requires over 300K/s verified by cutoff, less than 4.5 µs of server CPU per update and scheduled p99 under 500 µs together. The last column requires both the normal and loaded trial in the same round to pass.

| Server | Saturated k/s | Paced k/s | Server µs | Scheduled p99 µs | Passes | Loaded k/s | Loaded server µs | Loaded p99 µs | Loaded passes | Both |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 262.65 | 258.858 | 6.98 | 850000 | 0/3 | 226.251 | 7.25 | 1490200 | 0/3 | 0/3 |
| 1 × Tokio | 254.14 | 250.643 | 7.39 | 981400 | 0/3 | 225.591 | 7.71 | 1587400 | 0/3 | 0/3 |
| 1 × C++ epoll | 252.77 | 255.561 | 6.95 | 943100 | 0/3 | 226.095 | 7.13 | 1553700 | 0/3 | 0/3 |
| 4 × Rill | 249.95 | 280.234 | 6.72 | 478600 | 0/3 | 233.064 | 7.20 | 1420500 | 0/3 | 0/3 |
| 4 × Tokio | 244.66 | 267.582 | 7.17 | 688700 | 0/3 | 213.203 | 7.98 | 1859000 | 0/3 | 0/3 |
| 4 × C++ epoll | 247.76 | 273.844 | 6.68 | 578000 | 0/3 | 230.247 | 7.18 | 1560300 | 0/3 | 0/3 |
| 4 × libuv | 238.53 | 245.972 | 7.48 | 1083100 | 0/3 | 221.084 | 7.79 | 1742800 | 0/3 | 0/3 |
| 4 × Netty | 219.64 | 231.158 | 8.60 | 1437000 | 0/3 | 205.072 | 9.02 | 2055500 | 0/3 | 0/3 |
| 4 × Kestrel | 155.71 | 160.352 | 15.05 | 3642500 | 0/3 | 149.300 | 15.92 | 4429000 | 0/3 | 0/3 |

## Where time goes

Server and client CPU are microseconds per verified update. Kernel CPU uses process CPU less user CPU. Dispatch p99 measures lateness before encoding. Reply p99 starts at encoding. The last two columns show the share of updates already at least 500 µs late at dispatch and the share that missed by verification. Percentiles are collected independently.

| Server | Load | Server CPU | Kernel CPU | Client CPU | Extra work | Dispatch p99 µs | Reply p99 µs | Late at dispatch | Late at reply |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | scheduled | 6.98 | 6.40 | 8.40 | 0.000 | 849800 | 251 | 99.99% | 100.00% |
| 1 × Rill | loaded | 7.25 | 6.63 | 10.09 | 1.033 | 1489900 | 268 | 99.99% | 100.00% |
| 1 × Tokio | scheduled | 7.39 | 6.38 | 8.36 | 0.000 | 981200 | 256 | 99.99% | 100.00% |
| 1 × Tokio | loaded | 7.71 | 6.57 | 9.97 | 1.034 | 1587200 | 274 | 100.00% | 100.00% |
| 1 × C++ epoll | scheduled | 6.95 | 6.52 | 8.68 | 0.000 | 942800 | 249 | 99.99% | 100.00% |
| 1 × C++ epoll | loaded | 7.13 | 6.70 | 10.47 | 1.030 | 1553500 | 259 | 99.99% | 100.00% |
| 4 × Rill | scheduled | 6.72 | 6.17 | 7.34 | 0.000 | 478400 | 225 | 99.99% | 100.00% |
| 4 × Rill | loaded | 7.20 | 6.62 | 9.94 | 1.033 | 1420300 | 271 | 99.99% | 100.00% |
| 4 × Tokio | scheduled | 7.17 | 6.20 | 7.70 | 0.000 | 688500 | 240 | 99.99% | 100.00% |
| 4 × Tokio | loaded | 7.98 | 6.71 | 10.55 | 1.035 | 1858800 | 283 | 100.00% | 100.00% |
| 4 × C++ epoll | scheduled | 6.68 | 6.32 | 7.82 | 0.000 | 577800 | 240 | 99.99% | 100.00% |
| 4 × C++ epoll | loaded | 7.18 | 6.79 | 10.41 | 1.035 | 1560100 | 262 | 100.00% | 100.00% |
| 4 × libuv | scheduled | 7.48 | 6.87 | 8.62 | 0.000 | 1082900 | 265 | 99.99% | 100.00% |
| 4 × libuv | loaded | 7.79 | 7.11 | 10.31 | 1.028 | 1742600 | 276 | 99.99% | 100.00% |
| 4 × Netty | scheduled | 8.60 | 6.42 | 8.55 | 0.000 | 1436800 | 280 | 99.99% | 100.00% |
| 4 × Netty | loaded | 9.02 | 6.63 | 10.15 | 1.033 | 2055300 | 308 | 100.00% | 100.00% |
| 4 × Kestrel | scheduled | 15.05 | 7.40 | 9.16 | 0.000 | 3642200 | 571 | 99.99% | 100.00% |
| 4 × Kestrel | loaded | 15.92 | 7.60 | 10.82 | 1.035 | 4428700 | 625 | 100.00% | 100.00% |

## Continuous traffic and fairness

All 4,092 active sessions must make progress. Four silent connections must expire. Progress is the least active session’s verified count divided by the busiest one. At saturation latency starts when encoding begins. The final two columns cover the scheduled trials.

| Server | Server µs | Client µs | Server cores | Client cores | Reply p99 µs | Progress | Paced progress | Loaded progress |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 6.92 | 8.17 | 1.82 | 2.15 | 279 | 97.7% | 97.4% | 97.7% |
| 1 × Tokio | 7.32 | 8.33 | 1.86 | 2.12 | 358 | 97.0% | 97.7% | 97.4% |
| 1 × C++ epoll | 6.93 | 8.82 | 1.76 | 2.22 | 289 | 97.6% | 97.7% | 97.7% |
| 4 × Rill | 7.02 | 8.87 | 1.75 | 2.22 | 299 | 95.5% | 97.1% | 97.4% |
| 4 × Tokio | 7.63 | 8.58 | 1.87 | 2.10 | 391 | 96.9% | 98.1% | 98.7% |
| 4 × C++ epoll | 7.06 | 8.98 | 1.75 | 2.22 | 297 | 97.0% | 97.8% | 98.1% |
| 4 × libuv | 7.66 | 8.91 | 1.85 | 2.13 | 309 | 98.0% | 97.7% | 97.1% |
| 4 × Netty | 9.00 | 9.02 | 1.98 | 1.98 | 486 | 95.9% | 98.1% | 97.1% |
| 4 × Kestrel | 15.93 | 9.62 | 2.48 | 1.50 | 845 | 95.9% | 94.6% | 94.6% |

## HTTP and Redis

HTTP counts verified 1 MiB bodies on eight connections. Redis counts verified GETs across 24 connections, with 16 requests per pipeline. CPU is per body or per GET. Redis p99 covers the complete pipeline. Passes count rates strictly over 80 Gbit/s or 4M GETs/s. [Network counters](network.csv)

| Server | HTTP Gbit/s | Passes | Server µs | Client µs | p99 µs | Redis M GET/s | Passes | Server µs | Client µs | p99 µs |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 × Rill | 137.18 | 3/3 | 149.322 | 93.801 | 796 | 3.606 | 0/3 | 0.528 | 0.576 | 408 |
| 1 × Tokio | 134.96 | 3/3 | 151.951 | 96.081 | 760 | 3.596 | 0/3 | 0.525 | 0.581 | 513 |
| 1 × C++ epoll | 136.66 | 3/3 | 149.521 | 94.259 | 804 | 3.623 | 0/3 | 0.518 | 0.582 | 462 |
| 4 × Rill | 132.10 | 3/3 | 155.551 | 98.033 | 1067 | 3.601 | 0/3 | 0.530 | 0.579 | 417 |
| 4 × Tokio | 128.33 | 3/3 | 158.328 | 101.628 | 852 | 3.609 | 0/3 | 0.524 | 0.579 | 230 |
| 4 × C++ epoll | 127.08 | 3/3 | 162.203 | 100.541 | 908 | 3.667 | 0/3 | 0.513 | 0.574 | 480 |
| 4 × libuv | 125.14 | 3/3 | 164.544 | 100.531 | 806 | 3.574 | 0/3 | 0.532 | 0.582 | 439 |
| 4 × Netty | 119.64 | 3/3 | 183.842 | 94.627 | 3133 | 3.426 | 0/3 | 0.573 | 0.586 | 318 |
| 4 × Kestrel | 63.15 | 0/3 | 411.368 | 116.995 | 3860 | 1.586 | 0/3 | 1.854 | 0.664 | 1741 |

## Idle memory with five-minute timers

The client upgrades 4,096 connections and verifies an update on each. The table sums all server processes in MiB. RSS counts each shared mapping in each process. PSS apportions those pages. The 7 MiB gate uses aggregate RSS. [Memory samples](resident.csv)

| Server | RSS MiB | PSS MiB | Private MiB | Anonymous MiB | Under 7 MiB |
|---|---:|---:|---:|---:|---:|
| 1 × Rill | 6.05 | 4.02 | 3.89 | 1.96 | 3/3 |
| 1 × Tokio | 9.69 | 7.67 | 7.54 | 6.81 | 0/3 |
| 1 × C++ epoll | 7.25 | 4.10 | 3.74 | 3.54 | 0/3 |
| 4 × Rill | 21.37 | 7.19 | 4.78 | 4.72 | 0/3 |
| 4 × Tokio | 19.55 | 8.55 | 7.38 | 7.37 | 0/3 |
| 4 × C++ epoll | 19.12 | 5.45 | 4.30 | 4.29 | 0/3 |
| 4 × libuv | 15.10 | 6.80 | 6.20 | 6.05 | 0/3 |
| 4 × Netty | 349.29 | 281.84 | 262.57 | 262.19 | 0/3 |
| 4 × Kestrel | 262.85 | 117.09 | 92.07 | 65.20 | 0/3 |
