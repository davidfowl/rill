# WebSocket sender capacity

All rows are medians of three trials with 4,096 connections, four idle expirations and 16 slots per sender. The client drains the full group before refilling. Rates count verified replies before four seconds. CPU and latency include the drain. All p99s are in µs. Worst lane is the median of the largest sender p99 in each trial.

A pass requires over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same trial. The progress ratio compares the least and most updated active sessions. Sender cores count the sending threads alone. Client cores include the rest of their process.

## Four sender and worker pairs

Each sender talks to its local worker. Fixed assigns every fourth arrival. Spin and park pool consecutive arrival groups. Park sleeps when early. All other modes spin.

| Offer and mode | Server | Verified k/s | Sender cores | Client cores | Server µs | User µs | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane | Misses | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| fixed315 | Rill | 314.988 | 2.93 | 2.94 | 3.33 | 0.45 | 190 | 114 | 307 | 1259 | 0.55% | 99.7% | 3/3 |
| fixed315 | C++ epoll | 314.988 | 3.00 | 3.01 | 3.10 | 0.29 | 190 | 111 | 304 | 1324 | 0.56% | 99.7% | 3/3 |
| fixed315 | Tokio | 314.988 | 2.88 | 2.89 | 3.48 | 0.69 | 190 | 117 | 311 | 1189 | 0.70% | 99.7% | 3/3 |
| spin315 | Rill | 314.990 | 3.02 | 3.03 | 3.02 | 0.43 | 60 | 109 | 157 | 159 | 0.05% | 98.1% | 3/3 |
| spin315 | C++ epoll | 314.992 | 3.10 | 3.11 | 2.79 | 0.26 | 59 | 103 | 153 | 154 | 0.07% | 98.1% | 3/3 |
| spin315 | Tokio | 314.991 | 2.97 | 2.98 | 3.21 | 0.66 | 60 | 112 | 161 | 162 | 0.05% | 98.4% | 3/3 |
| park315 | Rill | 314.985 | 1.10 | 1.10 | 2.66 | 0.44 | 121 | 99 | 210 | 211 | 0.04% | 98.4% | 3/3 |
| park315 | C++ epoll | 314.985 | 1.12 | 1.13 | 2.56 | 0.25 | 121 | 97 | 209 | 210 | 0.07% | 98.7% | 3/3 |
| park315 | Tokio | 314.988 | 1.11 | 1.12 | 2.87 | 0.65 | 122 | 101 | 214 | 215 | 0.04% | 98.7% | 3/3 |
| spin360 | Rill | 359.988 | 2.89 | 2.90 | 3.03 | 0.44 | 57 | 108 | 151 | 153 | 0.05% | 98.3% | 3/3 |
| spin360 | C++ epoll | 359.988 | 2.96 | 2.97 | 2.85 | 0.27 | 58 | 106 | 150 | 151 | 0.07% | 98.6% | 3/3 |
| spin360 | Tokio | 359.988 | 2.81 | 2.82 | 3.25 | 0.65 | 59 | 114 | 158 | 158 | 0.08% | 98.3% | 3/3 |
| park360 | Rill | 359.984 | 1.26 | 1.27 | 2.73 | 0.41 | 120 | 102 | 209 | 209 | 0.05% | 98.3% | 3/3 |
| park360 | C++ epoll | 359.984 | 1.30 | 1.30 | 2.56 | 0.26 | 120 | 98 | 205 | 207 | 0.03% | 98.6% | 3/3 |
| park360 | Tokio | 359.984 | 1.21 | 1.22 | 2.68 | 0.61 | 112 | 98 | 200 | 200 | 0.03% | 98.6% | 3/3 |

## Disjoint CPU pairs, six servers

Two pinned senders use pooled arrivals with spinning and shuffled connections. The server has a separate pair of CPUs.

| Offer and mode | Server | Verified k/s | Sender cores | Client cores | Server µs | User µs | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane | Misses | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| separate315 | Rill | 314.992 | 1.95 | 1.96 | 4.69 | 0.58 | 4159 | 71 | 4199 | 4985 | 2.12% | 98.7% | 0/3 |
| separate315 | C++ epoll | 314.992 | 1.96 | 1.96 | 4.48 | 0.35 | 2665 | 69 | 2716 | 3340 | 2.64% | 98.7% | 0/3 |
| separate315 | Tokio | 314.992 | 1.85 | 1.86 | 5.67 | 1.45 | 4861 | 71 | 4908 | 5118 | 5.10% | 98.7% | 0/3 |
| separate315 | libuv | 314.992 | 1.94 | 1.94 | 4.79 | 0.50 | 3488 | 73 | 3530 | 4495 | 3.29% | 98.7% | 0/3 |
| separate315 | Netty | 307.232 | 1.56 | 1.57 | 5.74 | 1.80 | 177300 | 115 | 177400 | 177400 | 97.72% | 97.4% | 0/3 |
| separate315 | Kestrel | 192.344 | 1.08 | 1.09 | 9.90 | 5.02 | 2384200 | 163 | 2384300 | 2384800 | 99.99% | 98.7% | 0/3 |
| separate360 | Rill | 359.992 | 1.91 | 1.91 | 4.55 | 0.55 | 10234 | 68 | 10276 | 10381 | 7.35% | 98.9% | 0/3 |
| separate360 | C++ epoll | 359.992 | 1.93 | 1.94 | 4.36 | 0.34 | 4770 | 67 | 4811 | 5339 | 3.92% | 98.9% | 0/3 |
| separate360 | Tokio | 331.124 | 1.59 | 1.59 | 5.28 | 1.10 | 341500 | 72 | 341600 | 341600 | 99.99% | 98.9% | 0/3 |
| separate360 | libuv | 359.992 | 1.90 | 1.90 | 4.63 | 0.45 | 6563 | 69 | 6601 | 6890 | 5.63% | 98.9% | 0/3 |
| separate360 | Netty | 302.864 | 1.52 | 1.53 | 5.78 | 1.81 | 706800 | 115 | 706900 | 706900 | 99.99% | 98.3% | 0/3 |
| separate360 | Kestrel | 194.627 | 1.10 | 1.11 | 10.07 | 5.01 | 3329600 | 156 | 3329700 | 3329700 | 100.00% | 98.9% | 0/3 |
