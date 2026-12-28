# How often does a worker enter the ring?

Source `f3baef61122a96479bfe35650d7db598347d12cd`. The [blind immediate control](blind/summary.md) met all variation limits in 5/8 pairs. 0/16 runs verified at least 99% by cutoff.
**Calibration failed. Use this run for diagnosis only.**

Medians of three trials with four pinned worker and client pairs on Linux loopback. Each process warms for two seconds. Verified rates count replies checked by the four-second cutoff. CPU and scheduled latency include the drain. The loaded client spends at least one extra microsecond of thread CPU per update. Busy is the busiest sender’s CPU fraction. Late counts replies at least 500 µs after the intended arrival. Met requires over 300K/s, under 4.5 µs of server CPU per update and scheduled p99 below 500 µs.

## 150K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill epoll | Ordinary | 149.988 | 6.65 | 5.80 | 10.84 | 40.9 | 191 | 275 | 419 | 386–445 | 0.5553 | — |
| Rill immediate | Ordinary | 149.989 | 7.65 | 6.38 | 10.82 | 40.8 | 196 | 294 | 447 | 434–462 | 0.7812 | — |
| Rill batched | Ordinary | 149.987 | 7.38 | 6.18 | 10.80 | 40.7 | 193 | 289 | 439 | 406–450 | 0.7018 | — |
| Tokio | Ordinary | 149.989 | 7.08 | 5.77 | 10.85 | 40.8 | 198 | 287 | 437 | 429–452 | 0.7047 | — |
| C++ epoll | Ordinary | 149.989 | 6.40 | 5.95 | 10.65 | 40.3 | 181 | 268 | 407 | 407–416 | 0.4272 | — |
| Rill epoll | Loaded | 149.988 | 6.65 | 5.77 | 11.99 | 44.9 | 212 | 277 | 441 | 440–454 | 0.7880 | — |
| Rill immediate | Loaded | 149.986 | 7.62 | 6.42 | 11.96 | 44.8 | 237 | 294 | 487 | 473–491 | 0.9582 | — |
| Rill batched | Loaded | 149.989 | 7.18 | 6.15 | 11.74 | 44.2 | 214 | 283 | 456 | 449–606 | 0.8513 | — |
| Tokio | Loaded | 149.987 | 7.03 | 5.77 | 12.06 | 45.1 | 251 | 282 | 485 | 446–502 | 0.9192 | — |
| C++ epoll | Loaded | 149.987 | 6.38 | 5.93 | 11.55 | 43.3 | 204 | 261 | 429 | 417–434 | 0.7343 | — |

## 315K offered updates/s

| Server | Client | Verified K/s | Server µs | Kernel µs | Client µs | Busy % | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Scheduled range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill epoll | Ordinary | 254.192 | 6.32 | 5.60 | 9.29 | 59.4 | 930400 | 260 | 930600 | 921800–1068800 | 99.9975 | 0 |
| Rill immediate | Ordinary | 236.720 | 7.21 | 6.17 | 9.47 | 56.5 | 1273700 | 283 | 1273900 | 1252700–1311600 | 99.9975 | 0 |
| Rill batched | Ordinary | 245.734 | 6.73 | 5.82 | 9.29 | 57.9 | 1065200 | 273 | 1065300 | 869100–1213400 | 99.9975 | 0 |
| Tokio | Ordinary | 242.411 | 6.75 | 5.59 | 9.53 | 58.0 | 1170000 | 281 | 1170200 | 599700–1209900 | 99.9978 | 0 |
| C++ epoll | Ordinary | 254.063 | 6.18 | 5.78 | 9.43 | 60.1 | 932200 | 265 | 932300 | 851900–939600 | 99.9975 | 0 |
| Rill epoll | Loaded | 234.750 | 6.32 | 5.64 | 10.67 | 62.9 | 1348500 | 267 | 1348700 | 1233500–1543400 | 99.9975 | 0 |
| Rill immediate | Loaded | 223.961 | 7.16 | 6.14 | 10.58 | 59.0 | 1623800 | 283 | 1624000 | 1445100–1641500 | 99.9981 | 0 |
| Rill batched | Loaded | 236.353 | 6.93 | 5.93 | 10.16 | 60.1 | 1306900 | 272 | 1307000 | 1239700–1613400 | 99.9987 | 0 |
| Tokio | Loaded | 226.934 | 6.79 | 5.52 | 10.65 | 60.8 | 1500800 | 270 | 1501000 | 1344300–1555300 | 99.9987 | 0 |
| C++ epoll | Loaded | 240.095 | 6.22 | 5.82 | 10.47 | 62.8 | 1246300 | 258 | 1246500 | 866600–1337100 | 99.9987 | 0 |

Across all four client conditions, batching took less server CPU per update than immediate submission in 12/12 matched runs. Epoll took less than batching in 12/12. Compare within a round and condition.

At 315K/s, 37797811 of 37799247 late replies were already late at dispatch across all five servers and both client loads. At the observed CPU cost the ordinary Rill epoll pair would need 4.92 logical CPUs at the offered rate. This extrapolation assumes unchanged costs.

## Ordinary HTTP, Redis GET and idle WebSockets

HTTP serves 1 MiB bodies to eight clients. Redis has 24 clients issuing groups of 16 verified GETs. Idle RSS includes the whole server process with 4,096 upgraded connections and five-minute idle deadlines.

| Server | HTTP Gbit/s | Server µs/body | Client µs/body | HTTP p99 µs | Redis M/s | Server ns/GET | Client ns/GET | Redis batch p99 µs | Idle RSS MiB | Idle PSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill epoll | 89.68 | 186.35 | 184.82 | 1746 | 3.122 | 570.7 | 705.0 | 631 | 5.66 | 4.11 |
| Rill immediate | 89.02 | 190.78 | 183.84 | 1731 | 2.807 | 693.5 | 722.3 | 803 | 6.73 | 5.18 |
| Rill batched | 91.44 | 184.59 | 179.90 | 1706 | 2.844 | 678.6 | 716.0 | 868 | 6.73 | 5.19 |
| Tokio | 91.20 | 182.32 | 183.53 | 1709 | 3.095 | 575.8 | 721.1 | 708 | 9.14 | 7.59 |
| C++ epoll | 91.73 | 180.82 | 183.43 | 1685 | 3.179 | 542.5 | 711.7 | 616 | 6.78 | 4.08 |

## Diagnostic syscall counts

One separate build at 315K/s. Totals across all four workers include handshakes, warm-up, drain and shutdown. Entries count all io_uring_enter calls including wakes and cancellation. Reads count asynchronous receive requests. The ratio can exceed one. These are independent runs with different amounts of work in warm-up.

| Server | Reads | Enters | Enters/read | ppoll | Reads/group | Max group |
|---|---:|---:|---:|---:|---:|---:|
| Rill immediate | 1754031 | 1758139 | 1.002 | 127023 | 1 | 1 |
| Rill batched | 1827951 | 247563 | 0.135 | 130695 | 7.51 | 8 |
