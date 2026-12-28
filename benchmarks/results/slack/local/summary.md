# Linux sender timer slack

Three trials per row at 315K arrivals/s over 4,096 WebSockets. Each of four pinned sender threads sets its own timer slack before warm-up. All use the same reservation and sleep policy. Loaded cases add at least 1 µs of measured sender CPU per active update.

Rates count replies verified by four seconds. CPU per update and p99 times are in µs through the final drain. Each cell is a median except the range and pass count. Passes require over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs together.

| Server | Slack, ns | Extra work | Verified k/s | Server CPU | Client CPU | Dispatch p99 | Send p99 | Scheduled p99 | Scheduled range | Late % | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 50000 | 0.000 | 314.984 | 3.51 | 5.57 | 1574 | 191 | 1745 | 347–3795 | 1.63 | 92.5% | 1/3 |
| Rill | 1 | 0.000 | 314.988 | 3.63 | 5.78 | 311 | 199 | 476 | 457–605 | 0.94 | 94.3% | 2/3 |
| Rill | 50000 | 1.057 | 314.980 | 3.75 | 6.58 | 633 | 204 | 775 | 492–13405 | 2.72 | 95.2% | 1/3 |
| Rill | 1 | 1.049 | 314.984 | 3.60 | 6.86 | 1160 | 199 | 1287 | 519–4620 | 2.70 | 96.8% | 0/3 |
| C++ epoll | 50000 | 0.000 | 314.981 | 3.46 | 5.61 | 222 | 188 | 385 | 352–477 | 0.47 | 96.8% | 3/3 |
| C++ epoll | 1 | 0.000 | 314.984 | 3.37 | 5.70 | 235 | 191 | 396 | 305–432 | 0.69 | 96.8% | 3/3 |
| C++ epoll | 50000 | 1.050 | 314.984 | 3.29 | 6.43 | 940 | 187 | 1101 | 611–2670 | 2.35 | 96.2% | 0/3 |
| C++ epoll | 1 | 1.054 | 314.980 | 3.37 | 6.92 | 954 | 197 | 1175 | 1089–1901 | 3.00 | 94.0% | 0/3 |
| Tokio | 50000 | 0.000 | 314.984 | 4.13 | 5.79 | 1568 | 209 | 1756 | 556–1871 | 3.73 | 95.6% | 0/3 |
| Tokio | 1 | 0.000 | 314.988 | 3.98 | 5.55 | 312 | 207 | 475 | 358–669 | 0.94 | 95.0% | 2/3 |
| Tokio | 50000 | 1.051 | 314.983 | 4.04 | 6.56 | 2949 | 207 | 3112 | 1027–5827 | 7.67 | 96.2% | 0/3 |
| Tokio | 1 | 1.062 | 314.988 | 3.99 | 6.68 | 1386 | 214 | 1545 | 1282–5542 | 5.49 | 96.2% | 0/3 |
