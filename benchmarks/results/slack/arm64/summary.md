# Linux sender timer slack

Three trials per row at 315K arrivals/s over 4,096 WebSockets. Each of four pinned sender threads sets its own timer slack before warm-up. All use the same reservation and sleep policy. Loaded cases add at least 1 µs of measured sender CPU per active update.

Rates count replies verified by four seconds. CPU per update and p99 times are in µs through the final drain. Each cell is a median except the range and pass count. Passes require over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs together.

| Server | Slack, ns | Extra work | Verified k/s | Server CPU | Client CPU | Dispatch p99 | Send p99 | Scheduled p99 | Scheduled range | Late % | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill | 50000 | 0.000 | 314.988 | 2.90 | 3.34 | 104 | 95 | 198 | 198–202 | 0.05 | 98.4% | 3/3 |
| Rill | 1 | 0.000 | 314.992 | 2.87 | 3.22 | 54 | 93 | 146 | 144–149 | 0.06 | 98.7% | 3/3 |
| Rill | 50000 | 1.015 | 314.984 | 2.91 | 4.37 | 121 | 95 | 215 | 213–216 | 0.04 | 98.4% | 3/3 |
| Rill | 1 | 1.015 | 314.988 | 2.91 | 4.38 | 71 | 94 | 165 | 160–168 | 0.05 | 98.4% | 3/3 |
| C++ epoll | 50000 | 0.000 | 314.988 | 2.72 | 3.32 | 104 | 92 | 195 | 195–202 | 0.04 | 98.7% | 3/3 |
| C++ epoll | 1 | 0.000 | 314.992 | 2.67 | 3.19 | 54 | 87 | 143 | 140–146 | 0.04 | 98.4% | 3/3 |
| C++ epoll | 50000 | 1.014 | 314.984 | 2.68 | 4.31 | 121 | 90 | 210 | 208–216 | 0.06 | 98.7% | 3/3 |
| C++ epoll | 1 | 1.014 | 314.988 | 2.72 | 4.35 | 71 | 92 | 162 | 157–163 | 0.04 | 98.7% | 3/3 |
| Tokio | 50000 | 0.000 | 314.988 | 3.02 | 3.35 | 104 | 97 | 200 | 197–201 | 0.05 | 99.0% | 3/3 |
| Tokio | 1 | 0.000 | 314.989 | 2.98 | 3.25 | 53 | 94 | 147 | 145–153 | 0.04 | 99.0% | 3/3 |
| Tokio | 50000 | 1.016 | 314.984 | 3.01 | 4.37 | 121 | 96 | 216 | 212–220 | 0.05 | 98.4% | 3/3 |
| Tokio | 1 | 1.016 | 314.988 | 3.02 | 4.37 | 72 | 99 | 169 | 166–172 | 0.07 | 98.1% | 3/3 |
