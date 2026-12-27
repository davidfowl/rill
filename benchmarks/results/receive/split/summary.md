# Separating sender and server CPU budgets

One Linux runner, four senders, four workers, 4,096 sockets, 16 requests in flight per sender. Each row is a single trial. The second pass reverses the order. Masks name logical CPUs. The two disjoint 2+2 layouts separate adjacent and alternating CPUs. See the manifest for reported core topology.

Server and client cores are process CPU time divided by elapsed wall time. Wait is the mean fraction of wall time spent runnable on the scheduler queue for the four named threads on each side. Wait uses a two-second sample during measurement. TCP retransmissions cover the network namespace.

## Saturation

| Run | Client CPUs | Server CPUs | Verified k/s | Client cores | Server cores | Client wait | Server wait | Server µs/update | Send p99 µs | Dispatch p99 ms | Scheduled p99 ms | Retransmits |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0,1,2,3 | 0,1,2,3 | 149.05 | 1.86 | 1.73 | 36.2% | 42.1% | 11.59 | 1041 | — | — | 0 |
| 2 | 0,1,2,3 | 0,1,2,3 | 154.47 | 1.90 | 1.77 | 35.3% | 41.6% | 11.44 | 915 | — | — | 0 |
| 1 | 0 | 1,2,3 | 55.82 | 1.00 | 0.85 | 75.0% | 0.6% | 15.27 | 9329 | — | — | 0 |
| 2 | 0 | 1,2,3 | 55.75 | 1.00 | 0.85 | 75.4% | 0.2% | 15.24 | 9331 | — | — | 0 |
| 1 | 0,1 | 2,3 | 156.41 | 1.88 | 1.86 | 38.5% | 38.9% | 11.92 | 1649 | — | — | 0 |
| 2 | 0,1 | 2,3 | 161.96 | 1.93 | 1.90 | 41.3% | 39.1% | 11.73 | 1879 | — | — | 0 |
| 1 | 0,2 | 1,3 | 158.89 | 1.90 | 1.84 | 45.6% | 34.3% | 11.60 | 2969 | — | — | 0 |
| 2 | 0,2 | 1,3 | 164.08 | 1.96 | 1.90 | 45.1% | 36.0% | 11.58 | 2874 | — | — | 0 |
| 1 | 0,1,2 | 3 | 94.88 | 1.55 | 1.00 | 7.4% | 64.4% | 10.54 | 1057 | — | — | 0 |
| 2 | 0,1,2 | 3 | 92.96 | 1.54 | 1.00 | 9.2% | 64.0% | 10.78 | 1106 | — | — | 0 |

## 300K arrivals/s

The verified rate counts only replies received and checked inside four seconds. Latency and CPU include catch-up. Each client keeps the original arrival clock.

| Run | Client CPUs | Server CPUs | Verified k/s | Client cores | Server cores | Client wait | Server wait | Server µs/update | Send p99 µs | Dispatch p99 ms | Scheduled p99 ms | Retransmits |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0,1,2,3 | 0,1,2,3 | 160.20 | 1.91 | 1.79 | 39.2% | 41.1% | 11.38 | 892 | 3584.100 | 3584.500 | 0 |
| 2 | 0,1,2,3 | 0,1,2,3 | 159.88 | 1.93 | 1.80 | 39.9% | 41.2% | 11.47 | 889 | 3611.200 | 3611.600 | 0 |
| 1 | 0 | 1,2,3 | 55.42 | 1.00 | 0.85 | 75.2% | 0.3% | 15.27 | 9329 | 17429.625 | 17429.843 | 0 |
| 2 | 0 | 1,2,3 | 55.44 | 1.00 | 0.86 | 75.4% | 0.1% | 15.25 | 9326 | 17326.167 | 17326.380 | 0 |
| 1 | 0,1 | 2,3 | 160.32 | 1.95 | 1.94 | 42.0% | 38.4% | 11.88 | 1601 | 3329.500 | 3329.700 | 0 |
| 2 | 0,1 | 2,3 | 161.12 | 1.94 | 1.94 | 37.5% | 39.9% | 11.88 | 1232 | 3301.800 | 3302.300 | 0 |
| 1 | 0,2 | 1,3 | 162.22 | 1.96 | 1.91 | 46.0% | 35.1% | 11.66 | 2949 | 3267.500 | 3267.700 | 0 |
| 2 | 0,2 | 1,3 | 165.43 | 1.96 | 1.92 | 46.5% | 34.9% | 11.43 | 2446 | 3099.300 | 3099.500 | 0 |
| 1 | 0,1,2 | 3 | 95.21 | 1.56 | 1.00 | 7.3% | 64.7% | 10.46 | 1020 | 8472.400 | 8472.900 | 0 |
| 2 | 0,1,2 | 3 | 94.72 | 1.56 | 1.00 | 7.4% | 64.4% | 10.51 | 1029 | 8526.500 | 8527.100 | 0 |
