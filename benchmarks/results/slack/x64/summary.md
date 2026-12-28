# Linux sender timer slack

Three trials per row at 315K arrivals/s over 4,096 WebSockets. Each of four pinned sender threads sets its own timer slack before warm-up. All use the same reservation and sleep policy. Loaded cases add at least 1 µs of measured sender CPU per active update.

Rates count replies verified by four seconds. CPU per update and p99 times are in µs through the final drain. Each cell is a median except the range and pass count. Passes require over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs together.

| Server | Slack, ns | Extra work | Verified k/s | Server CPU | Client CPU | Dispatch p99 | Send p99 | Scheduled p99 | Scheduled range | Late % | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 50000 | 0.000 | 257.224 | 7.10 | 8.35 | 887500 | 254 | 887600 | 666400–1374500 | 100.00 | 97.1% | 0/3 |
| Rill | 1 | 0.000 | 243.034 | 7.26 | 9.07 | 1167200 | 261 | 1167400 | 1088100–1273900 | 100.00 | 98.1% | 0/3 |
| Rill | 50000 | 1.028 | 229.827 | 7.24 | 9.88 | 1436000 | 261 | 1436200 | 1387200–1540100 | 100.00 | 97.7% | 0/3 |
| Rill | 1 | 1.028 | 226.123 | 7.22 | 10.23 | 1516500 | 277 | 1516700 | 1513400–1568100 | 100.00 | 98.1% | 0/3 |
| C++ epoll | 50000 | 0.000 | 245.352 | 7.08 | 9.06 | 1106200 | 264 | 1106400 | 1103400–1207100 | 100.00 | 97.1% | 0/3 |
| C++ epoll | 1 | 0.000 | 245.428 | 7.16 | 8.86 | 1074400 | 256 | 1074600 | 472500–1204400 | 100.00 | 97.1% | 0/3 |
| C++ epoll | 50000 | 1.029 | 229.312 | 7.17 | 10.25 | 1502700 | 267 | 1503000 | 1213400–1658300 | 100.00 | 97.7% | 0/3 |
| C++ epoll | 1 | 1.033 | 252.505 | 6.85 | 9.20 | 1041200 | 247 | 1041300 | 1040900–1566400 | 100.00 | 97.4% | 0/3 |
| Tokio | 50000 | 0.000 | 249.384 | 7.54 | 8.31 | 1014000 | 274 | 1014200 | 981200–1247600 | 100.00 | 96.2% | 0/3 |
| Tokio | 1 | 0.000 | 237.224 | 7.66 | 9.15 | 1307300 | 274 | 1307500 | 906200–1500400 | 100.00 | 97.8% | 0/3 |
| Tokio | 50000 | 1.029 | 218.898 | 7.78 | 10.35 | 1748200 | 273 | 1748400 | 1555100–1758700 | 100.00 | 96.8% | 0/3 |
| Tokio | 1 | 1.028 | 221.284 | 7.71 | 10.36 | 1710200 | 283 | 1710400 | 1148200–1757500 | 100.00 | 96.5% | 0/3 |
