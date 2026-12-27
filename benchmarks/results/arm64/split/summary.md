# Separating sender and server CPU budgets

One Linux runner, four senders, four workers, 4,096 sockets, 16 requests in flight per sender. Each row is a single trial. The second pass reverses the order. Masks name logical CPUs. The two disjoint 2+2 layouts separate adjacent and alternating CPUs. See the manifest for reported core topology.

Server and client cores are process CPU time divided by elapsed wall time. Wait is the mean fraction of wall time spent runnable on the scheduler queue for the four named threads on each side. Wait uses a two-second sample during measurement. TCP retransmissions cover the network namespace.

## Saturation

| Run | Client CPUs | Server CPUs | Verified k/s | Client cores | Server cores | Client wait | Server wait | Server µs/update | Send p99 µs | Dispatch p99 ms | Scheduled p99 ms | Retransmits |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0,1,2,3 | 0,1,2,3 | 342.47 | 1.53 | 1.56 | 32.2% | 37.7% | 4.57 | 473 | — | — | 0 |
| 2 | 0,1,2,3 | 0,1,2,3 | 349.12 | 1.56 | 1.60 | 31.7% | 37.5% | 4.59 | 436 | — | — | 0 |
| 1 | 0 | 1,2,3 | 179.89 | 1.00 | 1.05 | 75.1% | 0.2% | 5.82 | 9095 | — | — | 0 |
| 2 | 0 | 1,2,3 | 176.05 | 1.00 | 1.04 | 75.0% | 0.2% | 5.92 | 9096 | — | — | 0 |
| 1 | 0,1 | 2,3 | 421.61 | 1.79 | 1.92 | 31.3% | 40.4% | 4.56 | 397 | — | — | 0 |
| 2 | 0,1 | 2,3 | 426.60 | 1.79 | 1.92 | 31.7% | 40.2% | 4.50 | 411 | — | — | 0 |
| 1 | 0,2 | 1,3 | 424.12 | 1.75 | 1.91 | 31.2% | 39.9% | 4.52 | 386 | — | — | 0 |
| 2 | 0,2 | 1,3 | 420.86 | 1.79 | 1.91 | 31.6% | 40.1% | 4.55 | 396 | — | — | 0 |
| 1 | 0,1,2 | 3 | 215.43 | 1.00 | 1.00 | 3.0% | 62.1% | 4.64 | 448 | — | — | 0 |
| 2 | 0,1,2 | 3 | 218.46 | 0.95 | 1.00 | 2.8% | 62.2% | 4.58 | 440 | — | — | 0 |

## 300K arrivals/s

The verified rate counts only replies received and checked inside four seconds. Latency and CPU include catch-up. Each client keeps the original arrival clock.

| Run | Client CPUs | Server CPUs | Verified k/s | Client cores | Server cores | Client wait | Server wait | Server µs/update | Send p99 µs | Dispatch p99 ms | Scheduled p99 ms | Retransmits |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 0,1,2,3 | 0,1,2,3 | 299.94 | 1.88 | 1.43 | 32.0% | 38.0% | 4.77 | 601 | 8.385 | 8.598 | 0 |
| 2 | 0,1,2,3 | 0,1,2,3 | 299.98 | 1.96 | 1.42 | 32.0% | 38.2% | 4.72 | 653 | 6.938 | 7.150 | 0 |
| 1 | 0 | 1,2,3 | 167.41 | 1.00 | 1.02 | 75.1% | 0.1% | 5.92 | 9102 | 2985.700 | 2986.000 | 0 |
| 2 | 0 | 1,2,3 | 171.13 | 1.00 | 1.03 | 75.3% | 0.1% | 5.92 | 9100 | 2862.800 | 2863.100 | 0 |
| 1 | 0,1 | 2,3 | 299.49 | 1.92 | 1.51 | 43.8% | 24.7% | 5.04 | 2866 | 21.057 | 21.270 | 0 |
| 2 | 0,1 | 2,3 | 297.79 | 1.94 | 1.55 | 45.0% | 24.3% | 5.18 | 3031 | 65.459 | 65.672 | 0 |
| 1 | 0,2 | 1,3 | 299.26 | 1.94 | 1.53 | 45.1% | 24.6% | 5.11 | 2950 | 49.219 | 49.432 | 0 |
| 2 | 0,2 | 1,3 | 299.44 | 1.93 | 1.54 | 46.0% | 23.2% | 5.15 | 2974 | 86.562 | 86.775 | 0 |
| 1 | 0,1,2 | 3 | 217.89 | 0.97 | 1.00 | 3.0% | 62.0% | 4.58 | 443 | 1484.600 | 1484.900 | 0 |
| 2 | 0,1,2 | 3 | 217.32 | 0.97 | 1.00 | 3.3% | 62.2% | 4.59 | 444 | 1492.900 | 1493.200 | 0 |
