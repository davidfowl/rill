# How often does a worker enter the ring?

Source `f3baef61122a96479bfe35650d7db598347d12cd`. The [blind immediate control](blind/summary.md) met all variation limits in 3/8 pairs. 0/16 runs verified at least 99% by cutoff.
**Calibration failed. Use this run for diagnosis only.**

Medians of three trials with four pinned worker and client pairs on Linux loopback. Each process warms for two seconds. Verified rates count replies checked by the four-second cutoff. CPU and scheduled latency include the drain. The loaded client spends at least one extra microsecond of thread CPU per update. Busy is the busiest sender’s CPU fraction. Late counts replies at least 500 µs after the intended arrival. Met requires over 300K/s, under 4.5 µs of server CPU per update and scheduled p99 below 500 µs.

## 150K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill epoll | Ordinary | 149.989 | 7.70 | 6.93 | 10.07 | 38.6 | 343 | 276 | 601 | 413–2533 | 1.1723 | — |
| Rill immediate | Ordinary | 149.989 | 9.12 | 8.25 | 10.10 | 39.0 | 346 | 302 | 628 | 593–2387 | 1.5175 | — |
| Rill batched | Ordinary | 149.986 | 8.60 | 7.67 | 10.24 | 39.3 | 348 | 293 | 624 | 579–704 | 1.2780 | — |
| Tokio | Ordinary | 149.987 | 8.50 | 7.25 | 10.18 | 39.0 | 241 | 288 | 509 | 494–805 | 1.0315 | — |
| C++ epoll | Ordinary | 149.989 | 7.43 | 6.93 | 10.10 | 38.4 | 383 | 280 | 690 | 449–2095 | 1.3465 | — |
| Rill epoll | Loaded | 149.987 | 7.78 | 7.05 | 11.25 | 42.2 | 1523 | 310 | 1833 | 576–3578 | 3.3638 | — |
| Rill immediate | Loaded | 149.986 | 9.40 | 8.38 | 11.63 | 43.9 | 807 | 319 | 1112 | 982–8419 | 2.9552 | — |
| Rill batched | Loaded | 149.986 | 8.75 | 7.83 | 11.62 | 43.4 | 1040 | 303 | 1372 | 570–2561 | 3.3880 | — |
| Tokio | Loaded | 149.986 | 8.60 | 7.30 | 11.59 | 43.6 | 566 | 295 | 865 | 659–3417 | 2.1535 | — |
| C++ epoll | Loaded | 149.988 | 7.38 | 6.87 | 11.11 | 42.0 | 297 | 271 | 563 | 524–829 | 1.1640 | — |

## 315K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill epoll | Ordinary | 211.202 | 8.47 | 7.61 | 10.40 | 55.2 | 1942700 | 294 | 1942900 | 1923000–2003600 | 99.9987 | 0 |
| Rill immediate | Ordinary | 194.934 | 9.98 | 8.87 | 10.45 | 50.9 | 2448700 | 324 | 2448900 | 2385500–2486000 | 99.9987 | 0 |
| Rill batched | Ordinary | 201.583 | 9.21 | 8.29 | 10.46 | 53.0 | 2205200 | 311 | 2205400 | 2187000–2280900 | 99.9987 | 0 |
| Tokio | Ordinary | 203.960 | 9.09 | 7.58 | 10.39 | 53.3 | 2152200 | 308 | 2152400 | 2078800–2164500 | 100.0000 | 0 |
| C++ epoll | Ordinary | 215.405 | 8.06 | 7.56 | 10.33 | 56.2 | 1834200 | 291 | 1834400 | 1792300–1851900 | 99.9987 | 0 |
| Rill epoll | Loaded | 200.328 | 8.42 | 7.63 | 11.51 | 57.5 | 2275900 | 295 | 2276100 | 1724700–2355500 | 99.9987 | 0 |
| Rill immediate | Loaded | 186.530 | 9.86 | 8.70 | 11.40 | 53.4 | 2736300 | 323 | 2736500 | 2118000–2804000 | 99.9999 | 0 |
| Rill batched | Loaded | 194.107 | 9.10 | 8.18 | 11.40 | 55.5 | 2457100 | 304 | 2457400 | 1980700–2605000 | 99.9987 | 0 |
| Tokio | Loaded | 193.918 | 9.07 | 7.67 | 11.45 | 55.7 | 2457000 | 304 | 2457200 | 2185500–2519400 | 100.0000 | 0 |
| C++ epoll | Loaded | 206.806 | 8.02 | 7.51 | 11.38 | 58.4 | 2111000 | 289 | 2111200 | 1679400–2230400 | 100.0000 | 0 |

Across all four client conditions, batching took less server CPU per update than immediate submission in 12/12 matched runs. Epoll took less than batching in 12/12. Compare within a round and condition.

At 315K/s, 37798150 of 37799692 late replies were already late at dispatch across all five servers and both client loads. At the observed CPU cost the ordinary Rill epoll pair would need 5.94 logical CPUs at the offered rate. This extrapolation assumes unchanged costs.

## Ordinary HTTP, Redis GET and idle WebSockets

HTTP serves 1 MiB bodies to eight clients. Redis has 24 clients issuing groups of 16 verified GETs. Idle RSS includes the whole server process with 4,096 upgraded connections and five-minute idle deadlines.

| Server | HTTP Gbit/s | Server µs/body | Client µs/body | HTTP p99 µs | Redis M/s | Server ns/GET | Client ns/GET | Redis batch p99 µs | Idle RSS MiB | Idle PSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill epoll | 100.79 | 189.37 | 127.76 | 1548 | 3.181 | 611.3 | 641.6 | 339 | 6.22 | 4.18 |
| Rill immediate | 103.35 | 193.70 | 128.87 | 1095 | 2.858 | 752.4 | 642.7 | 209 | 7.25 | 5.24 |
| Rill batched | 101.85 | 192.32 | 127.03 | 1158 | 2.949 | 707.7 | 644.6 | 283 | 7.25 | 5.25 |
| Tokio | 102.94 | 191.01 | 127.55 | 1223 | 3.199 | 604.9 | 640.2 | 490 | 9.68 | 7.68 |
| C++ epoll | 104.30 | 191.52 | 127.28 | 1093 | 3.281 | 575.9 | 638.9 | 464 | 7.23 | 4.10 |

## Diagnostic syscall counts

One separate build at 315K/s. Totals across all four workers include handshakes, warm-up, drain and shutdown. Entries count all io_uring_enter calls including wakes and cancellation. Reads count asynchronous receive requests. The ratio can exceed one. These are independent runs with different amounts of work in warm-up.

| Server | Reads | Enters | Enters/read | ppoll | Reads/group | Max group |
|---|---:|---:|---:|---:|---:|---:|
| Rill immediate | 1682815 | 1686923 | 1.002 | 121073 | 1 | 1 |
| Rill batched | 1707695 | 232784 | 0.136 | 122755 | 7.47 | 8 |
