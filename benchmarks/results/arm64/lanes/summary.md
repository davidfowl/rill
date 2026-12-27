# One WebSocket sender per core

The client and server have two separate CPUs each. Each step changes one variable. Two senders keep the same total window of 64 until the last two steps. The pinned worker tests keep both senders pinned. Paired order aligns sender and worker by connection index. The second pass reverses the layout order.

Wait is average runnable time divided by wall time for each group of named threads in the two-second sample. CPU per update covers the whole server process.

## Saturation

| Run | Layout | Senders × window | Workers | Verified k/s | Client cores | Server cores | Client wait | Server wait | Server µs/update | Send p99 µs | Dispatch p99 ms | Scheduled p99 ms | Retransmits |
| ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | blocks | 4 × 16 | 4 | 203.46 | 1.95 | 1.57 | 47.7% | 25.1% | 7.73 | 3178 | — | — | 0 |
| 2 | blocks | 4 × 16 | 4 | 210.68 | 1.96 | 1.62 | 47.3% | 26.6% | 7.68 | 3173 | — | — | 0 |
| 1 | two_clients | 2 × 32 | 4 | 206.60 | 1.97 | 1.62 | 1.0% | 22.3% | 7.84 | 416 | — | — | 0 |
| 2 | two_clients | 2 × 32 | 4 | 285.70 | 1.95 | 1.89 | 1.7% | 34.0% | 6.62 | 354 | — | — | 0 |
| 1 | pin_clients | 2 × 32 | 4 | 226.45 | 1.94 | 1.70 | 0.8% | 27.3% | 7.51 | 434 | — | — | 0 |
| 2 | pin_clients | 2 × 32 | 4 | 233.98 | 1.95 | 1.69 | 1.0% | 26.4% | 7.23 | 395 | — | — | 0 |
| 1 | two_workers | 2 × 32 | 2 | 212.22 | 1.97 | 1.54 | 0.9% | 1.0% | 7.28 | 411 | — | — | 0 |
| 2 | two_workers | 2 × 32 | 2 | 240.07 | 1.98 | 1.65 | 0.6% | 0.9% | 6.89 | 400 | — | — | 0 |
| 1 | pin_both | 2 × 32 | 2 | 238.24 | 1.95 | 1.65 | 0.9% | 0.8% | 6.94 | 331 | — | — | 0 |
| 2 | pin_both | 2 × 32 | 2 | 238.92 | 1.96 | 1.66 | 0.8% | 0.7% | 6.94 | 331 | — | — | 0 |
| 1 | paired | 2 × 32 | 2 | 244.74 | 1.96 | 1.77 | 0.8% | 1.0% | 7.23 | 328 | — | — | 0 |
| 2 | paired | 2 × 32 | 2 | 253.75 | 1.98 | 1.79 | 0.8% | 1.2% | 7.04 | 336 | — | — | 0 |
| 1 | paired16 | 2 × 16 | 2 | 239.28 | 1.93 | 1.72 | 0.8% | 3.2% | 7.18 | 170 | — | — | 0 |
| 2 | paired16 | 2 × 16 | 2 | 243.72 | 1.98 | 1.78 | 0.8% | 1.2% | 7.32 | 170 | — | — | 0 |
| 1 | paired8 | 2 × 8 | 2 | 301.79 | 1.97 | 1.94 | 0.8% | 0.9% | 6.43 | 82 | — | — | 0 |
| 2 | paired8 | 2 × 8 | 2 | 241.43 | 1.97 | 1.77 | 0.8% | 1.1% | 7.34 | 87 | — | — | 0 |

## 300K arrivals/s

The verified rate counts only replies received and checked inside four seconds. Latency and CPU include catch-up. Each client keeps the original arrival clock.

| Run | Layout | Senders × window | Workers | Verified k/s | Client cores | Server cores | Client wait | Server wait | Server µs/update | Send p99 µs | Dispatch p99 ms | Scheduled p99 ms | Retransmits |
| ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | blocks | 4 × 16 | 4 | 206.64 | 1.96 | 1.61 | 47.5% | 25.7% | 7.74 | 3176 | 1770.300 | 1770.600 | 0 |
| 2 | blocks | 4 × 16 | 4 | 229.60 | 1.92 | 1.69 | 45.0% | 30.3% | 7.39 | 3152 | 1277.600 | 1277.900 | 0 |
| 1 | two_clients | 2 × 32 | 4 | 229.34 | 1.94 | 1.69 | 1.1% | 25.1% | 7.46 | 417 | 1258.500 | 1258.800 | 0 |
| 2 | two_clients | 2 × 32 | 4 | 212.37 | 1.96 | 1.63 | 1.0% | 23.7% | 7.75 | 404 | 1674.800 | 1675.100 | 0 |
| 1 | pin_clients | 2 × 32 | 4 | 202.37 | 1.96 | 1.59 | 0.8% | 22.4% | 7.94 | 420 | 1950.400 | 1950.800 | 0 |
| 2 | pin_clients | 2 × 32 | 4 | 207.30 | 1.97 | 1.59 | 1.0% | 21.1% | 7.65 | 387 | 1740.200 | 1740.500 | 0 |
| 1 | two_workers | 2 × 32 | 2 | 276.90 | 1.97 | 1.82 | 0.9% | 0.8% | 6.58 | 398 | 322.800 | 323.100 | 0 |
| 2 | two_workers | 2 × 32 | 2 | 239.56 | 1.94 | 1.66 | 0.6% | 1.4% | 6.95 | 409 | 997.100 | 997.500 | 0 |
| 1 | pin_both | 2 × 32 | 2 | 206.46 | 1.97 | 1.57 | 0.7% | 0.8% | 7.55 | 386 | 1760.000 | 1760.400 | 0 |
| 2 | pin_both | 2 × 32 | 2 | 216.16 | 1.94 | 1.57 | 0.7% | 2.1% | 7.36 | 377 | 1572.500 | 1572.800 | 0 |
| 1 | paired | 2 × 32 | 2 | 209.00 | 1.98 | 1.65 | 0.8% | 1.7% | 7.86 | 362 | 1699.300 | 1699.700 | 0 |
| 2 | paired | 2 × 32 | 2 | 212.87 | 1.98 | 1.67 | 0.9% | 1.2% | 7.92 | 376 | 1665.500 | 1665.700 | 0 |
| 1 | paired16 | 2 × 16 | 2 | 285.64 | 1.97 | 1.91 | 1.2% | 0.7% | 6.69 | 151 | 198.600 | 198.700 | 0 |
| 2 | paired16 | 2 × 16 | 2 | 228.38 | 1.95 | 1.72 | 0.7% | 1.2% | 7.52 | 181 | 1239.100 | 1239.300 | 0 |
| 1 | paired8 | 2 × 8 | 2 | 209.13 | 1.96 | 1.64 | 0.7% | 1.0% | 7.88 | 97 | 1735.600 | 1735.700 | 0 |
| 2 | paired8 | 2 × 8 | 2 | 232.73 | 1.97 | 1.75 | 0.7% | 1.2% | 7.54 | 90 | 1151.800 | 1151.900 | 0 |
