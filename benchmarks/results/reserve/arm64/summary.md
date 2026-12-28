# WebSocket sender capacity

All rows are medians of three trials with 4,096 connections, four idle expirations and 16 slots per sender. The client drains the full group before refilling. Rates count verified replies before four seconds. CPU and latency include the drain. All p99s are in µs. Worst lane is the median of the largest sender p99 in each trial.

A pass requires over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same trial. The progress ratio compares the least and most updated active sessions. Sender cores count the sending threads alone. Client cores include the rest of their process.

## Four sender and worker pairs

Each sender talks to its local worker. Fixed assigns every fourth arrival. Spin and park pool consecutive arrival groups. Park sleeps when early. All other modes spin.

| Offer and mode | Server | Verified k/s | Sender cores | Client cores | Server µs | User µs | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane | Misses | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| fixed315 | Rill | 271.771 | 2.35 | 2.36 | 5.85 | 0.74 | 595200 | 244 | 595300 | 602100 | 99.99% | 99.7% | 0/3 |
| fixed315 | C++ epoll | 283.899 | 2.35 | 2.36 | 5.63 | 0.36 | 479800 | 230 | 479900 | 501300 | 99.99% | 99.7% | 0/3 |
| fixed315 | Tokio | 273.996 | 2.29 | 2.30 | 6.06 | 0.99 | 609300 | 249 | 609400 | 626300 | 99.99% | 99.7% | 0/3 |
| spin315 | Rill | 264.749 | 2.38 | 2.39 | 5.96 | 0.68 | 741500 | 243 | 741700 | 741700 | 99.99% | 97.7% | 0/3 |
| spin315 | C++ epoll | 277.128 | 2.39 | 2.40 | 5.75 | 0.39 | 577500 | 240 | 577700 | 577700 | 99.99% | 98.4% | 0/3 |
| spin315 | Tokio | 255.079 | 2.36 | 2.37 | 6.30 | 1.11 | 904200 | 250 | 904400 | 904500 | 99.99% | 98.1% | 0/3 |
| park315 | Rill | 270.324 | 2.35 | 2.36 | 5.97 | 0.69 | 616000 | 242 | 616200 | 616200 | 100.00% | 98.1% | 0/3 |
| park315 | C++ epoll | 283.375 | 2.39 | 2.39 | 5.63 | 0.38 | 441700 | 234 | 441900 | 442000 | 100.00% | 98.4% | 0/3 |
| park315 | Tokio | 269.065 | 2.35 | 2.35 | 6.08 | 1.13 | 686400 | 248 | 686600 | 686700 | 100.00% | 97.4% | 0/3 |
| spin360 | Rill | 286.551 | 2.34 | 2.35 | 5.72 | 0.69 | 1018800 | 232 | 1019000 | 1019100 | 99.99% | 98.3% | 0/3 |
| spin360 | C++ epoll | 283.846 | 2.38 | 2.38 | 5.51 | 0.35 | 970600 | 231 | 970700 | 970800 | 99.99% | 98.0% | 0/3 |
| spin360 | Tokio | 272.138 | 2.33 | 2.34 | 6.06 | 1.07 | 1235600 | 243 | 1235800 | 1235800 | 99.99% | 98.9% | 0/3 |
| park360 | Rill | 277.121 | 2.36 | 2.37 | 5.83 | 0.70 | 1169100 | 236 | 1169200 | 1169200 | 100.00% | 98.0% | 0/3 |
| park360 | C++ epoll | 287.827 | 2.39 | 2.39 | 5.51 | 0.33 | 990800 | 228 | 990900 | 991000 | 100.00% | 97.8% | 0/3 |
| park360 | Tokio | 270.572 | 2.34 | 2.34 | 6.01 | 1.06 | 1255000 | 246 | 1255100 | 1255200 | 100.00% | 97.5% | 0/3 |

## Disjoint CPU pairs, six servers

Two pinned senders use pooled arrivals with spinning and shuffled connections. The server has a separate pair of CPUs.

| Offer and mode | Server | Verified k/s | Sender cores | Client cores | Server µs | User µs | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane | Misses | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| separate315 | Rill | 202.430 | 1.86 | 1.86 | 7.58 | 0.69 | 2257500 | 145 | 2257600 | 2257700 | 100.00% | 98.1% | 0/3 |
| separate315 | C++ epoll | 211.721 | 1.89 | 1.90 | 7.16 | 0.45 | 1891800 | 141 | 1891900 | 1892200 | 100.00% | 98.7% | 0/3 |
| separate315 | Tokio | 167.416 | 1.59 | 1.59 | 9.18 | 1.56 | 3309400 | 139 | 3309500 | 3311100 | 100.00% | 99.4% | 0/3 |
| separate315 | libuv | 202.970 | 1.84 | 1.84 | 7.64 | 0.64 | 2132700 | 141 | 2132800 | 2132800 | 100.00% | 99.4% | 0/3 |
| separate315 | Netty | 130.006 | 1.34 | 1.34 | 13.42 | 2.96 | 5531200 | 286 | 5531300 | 5531500 | 100.00% | 98.7% | 0/3 |
| separate315 | Kestrel | 95.397 | 1.21 | 1.21 | 19.84 | 7.23 | 8999000 | 384 | 8999200 | 8999400 | 100.00% | 98.7% | 0/3 |
| separate360 | Rill | 188.093 | 1.89 | 1.89 | 7.99 | 0.79 | 3570000 | 155 | 3570100 | 3570300 | 100.00% | 98.0% | 0/3 |
| separate360 | C++ epoll | 192.081 | 1.91 | 1.92 | 7.66 | 0.49 | 3349400 | 152 | 3349500 | 3350300 | 100.00% | 98.3% | 0/3 |
| separate360 | Tokio | 161.806 | 1.58 | 1.59 | 9.65 | 1.61 | 4855700 | 144 | 4855800 | 4855800 | 100.00% | 99.4% | 0/3 |
| separate360 | libuv | 200.044 | 1.86 | 1.86 | 7.90 | 0.74 | 3316500 | 148 | 3316600 | 3316900 | 100.00% | 98.3% | 0/3 |
| separate360 | Netty | 130.627 | 1.34 | 1.34 | 13.17 | 2.92 | 6783700 | 233 | 6783800 | 6783800 | 100.00% | 98.9% | 0/3 |
| separate360 | Kestrel | 91.743 | 1.27 | 1.27 | 20.74 | 7.67 | 11702947 | 384 | 11703148 | 11703148 | 100.00% | 98.6% | 0/3 |
