# WebSocket sender capacity

All rows are medians of three trials with 4,096 connections, four idle expirations and 16 slots per sender. The client drains the full group before refilling. Rates count verified replies before four seconds. CPU and latency include the drain. All p99s are in µs. Worst lane is the median of the largest sender p99 in each trial.

A pass requires over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same trial. The progress ratio compares the least and most updated active sessions. Sender cores count the sending threads alone. Client cores include the rest of their process.

## Four sender and worker pairs

Each sender talks to its local worker. Fixed assigns every fourth arrival. Spin and park pool consecutive arrival groups. Park sleeps when early. All other modes spin.

| Offer and mode | Server | Verified k/s | Sender cores | Client cores | Server µs | User µs | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane | Misses | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| fixed315 | Rill | 314.988 | 2.84 | 2.85 | 3.54 | 0.58 | 10263 | 211 | 10415 | 23417 | 6.40% | 99.7% | 0/3 |
| fixed315 | C++ epoll | 314.980 | 2.82 | 2.83 | 3.66 | 0.40 | 8239 | 228 | 8380 | 12378 | 6.60% | 99.7% | 0/3 |
| fixed315 | Tokio | 314.986 | 2.71 | 2.72 | 4.05 | 1.15 | 14041 | 223 | 14204 | 22339 | 6.93% | 99.7% | 0/3 |
| spin315 | Rill | 314.988 | 2.81 | 2.82 | 3.71 | 0.63 | 614 | 229 | 792 | 836 | 2.04% | 96.5% | 0/3 |
| spin315 | C++ epoll | 314.988 | 2.87 | 2.88 | 3.53 | 0.42 | 762 | 216 | 978 | 1086 | 1.88% | 95.6% | 0/3 |
| spin315 | Tokio | 314.984 | 2.70 | 2.71 | 4.07 | 1.14 | 513 | 226 | 712 | 842 | 1.50% | 96.2% | 0/3 |
| park315 | Rill | 314.984 | 1.87 | 1.88 | 3.83 | 0.62 | 1580 | 213 | 1762 | 2186 | 2.14% | 96.8% | 0/3 |
| park315 | C++ epoll | 314.984 | 1.85 | 1.86 | 3.67 | 0.41 | 307 | 191 | 467 | 530 | 0.91% | 95.3% | 2/3 |
| park315 | Tokio | 314.980 | 1.76 | 1.77 | 4.32 | 1.19 | 381 | 213 | 539 | 662 | 1.15% | 94.3% | 0/3 |
| spin360 | Rill | 359.987 | 2.68 | 2.69 | 3.62 | 0.63 | 15433 | 224 | 15558 | 16104 | 7.55% | 94.8% | 0/3 |
| spin360 | C++ epoll | 359.984 | 2.66 | 2.67 | 3.64 | 0.42 | 8035 | 231 | 8191 | 9782 | 7.68% | 94.4% | 0/3 |
| spin360 | Tokio | 359.988 | 2.43 | 2.44 | 4.28 | 1.13 | 16316 | 254 | 16434 | 16854 | 13.73% | 94.0% | 0/3 |
| park360 | Rill | 359.984 | 1.85 | 1.86 | 3.66 | 0.56 | 2716 | 195 | 2885 | 3056 | 3.47% | 93.9% | 0/3 |
| park360 | C++ epoll | 359.980 | 1.95 | 1.96 | 3.55 | 0.41 | 2376 | 199 | 2510 | 2513 | 4.97% | 97.2% | 1/3 |
| park360 | Tokio | 359.980 | 1.89 | 1.90 | 4.20 | 1.13 | 5269 | 211 | 5406 | 5455 | 13.48% | 96.1% | 0/3 |

## Disjoint CPU pairs, six servers

Two pinned senders use pooled arrivals with spinning and shuffled connections. The server has a separate pair of CPUs.

| Offer and mode | Server | Verified k/s | Sender cores | Client cores | Server µs | User µs | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane | Misses | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| separate315 | Rill | 254.935 | 1.48 | 1.49 | 5.36 | 0.66 | 918700 | 192 | 918800 | 919000 | 100.00% | 96.8% | 0/3 |
| separate315 | C++ epoll | 233.087 | 1.59 | 1.60 | 5.51 | 0.58 | 1304800 | 192 | 1304800 | 1304800 | 100.00% | 96.5% | 0/3 |
| separate315 | Tokio | 214.990 | 1.22 | 1.22 | 7.40 | 1.53 | 1857900 | 189 | 1857900 | 1857900 | 99.99% | 98.7% | 0/3 |
| separate315 | libuv | 206.118 | 1.38 | 1.38 | 7.07 | 0.77 | 2013000 | 204 | 2013000 | 2014300 | 100.00% | 99.4% | 0/3 |
| separate315 | Netty | 167.914 | 1.17 | 1.17 | 8.52 | 2.71 | 3046500 | 283 | 3046500 | 3046900 | 100.00% | 97.4% | 0/3 |
| separate315 | Kestrel | 117.198 | 0.91 | 0.91 | 14.46 | 6.48 | 6246000 | 416 | 6246100 | 6247400 | 100.00% | 99.0% | 0/3 |
| separate360 | Rill | 240.653 | 1.56 | 1.57 | 5.35 | 0.72 | 1777900 | 186 | 1778000 | 1778300 | 100.00% | 98.6% | 0/3 |
| separate360 | C++ epoll | 224.014 | 1.54 | 1.54 | 6.24 | 0.49 | 2402000 | 188 | 2402100 | 2402400 | 100.00% | 98.3% | 0/3 |
| separate360 | Tokio | 208.570 | 1.29 | 1.30 | 7.48 | 1.60 | 2687500 | 195 | 2687600 | 2688500 | 100.00% | 98.0% | 0/3 |
| separate360 | libuv | 212.232 | 1.49 | 1.50 | 6.72 | 0.86 | 2580300 | 209 | 2580400 | 2582000 | 100.00% | 97.8% | 0/3 |
| separate360 | Netty | 176.320 | 1.18 | 1.18 | 8.50 | 2.86 | 3905400 | 283 | 3905500 | 3913300 | 100.00% | 99.2% | 0/3 |
| separate360 | Kestrel | 115.959 | 0.93 | 0.94 | 14.02 | 6.58 | 7658400 | 437 | 7658800 | 7661200 | 100.00% | 99.4% | 0/3 |
