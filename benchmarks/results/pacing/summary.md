# Paced WebSocket arrivals

Medians of 3 fresh processes per row. Each sender retains its share of the original four-second schedule until it verifies every reply. The window holds at most 72 updates across all senders.

## Timing and backlog

| Server | Target k/s | Senders | Reader | Verified in 4 s, k/s | Range | Verified by end | Drain ms | Dispatch p99 ms | Scheduled p99 ms | Late at dispatch | Late at verification |
|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 100 | 2 | fixed | 100.0 | 60.3–100.0 | 99.982% | 0.37 | 79.280 | 80.000 | 14.265% | 99.989% |
| match-rill | 100 | 2 | eager | 100.0 | 100.0–100.0 | 99.999% | 0.10 | 10.349 | 11.069 | 7.742% | 9.111% |
| match-rill | 300 | 2 | fixed | 207.8 | 108.9–228.0 | 69.276% | 2305.12 | 2257.900 | 2258.200 | 100.000% | 100.000% |
| match-tokio | 300 | 2 | fixed | 234.6 | 174.9–234.7 | 78.198% | 978.28 | 962.300 | 962.600 | 100.000% | 100.000% |
| match-cpp | 300 | 2 | fixed | 196.5 | 129.7–227.7 | 65.487% | 2135.89 | 2074.400 | 2074.700 | 100.000% | 100.000% |
| match-rill | 300 | 3 | fixed | 245.9 | 146.5–247.3 | 81.954% | 945.51 | 944.400 | 944.800 | 100.000% | 100.000% |
| match-tokio | 300 | 3 | fixed | 223.8 | 148.9–268.2 | 74.598% | 1315.58 | 1345.400 | 1345.600 | 100.000% | 100.000% |
| match-cpp | 300 | 3 | fixed | 268.2 | 245.4–283.1 | 89.415% | 673.74 | 678.600 | 678.800 | 100.000% | 100.000% |
| match-rill | 300 | 2 | eager | 229.0 | 186.2–230.8 | 76.346% | 1318.66 | 1289.500 | 1290.100 | 100.000% | 100.000% |

## From dispatch to verification

| Server | Target k/s | Senders | Reader | p50 µs | p99 µs | Early reads | Server µs/update | Client µs/update | Server cores | Client cores | Throttled ms |
|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 100 | 2 | fixed | 709 | 1869 | 0.000% | 7.45 | 19.46 | 0.74 | 1.94 | 0.0 |
| match-rill | 100 | 2 | eager | 33 | 705 | 91.318% | 6.67 | 19.72 | 0.67 | 1.97 | 0.0 |
| match-rill | 300 | 2 | fixed | 308 | 1689 | 0.000% | 6.47 | 9.50 | 1.23 | 1.81 | 0.0 |
| match-tokio | 300 | 2 | fixed | 250 | 1255 | 0.000% | 6.56 | 7.64 | 1.56 | 1.81 | 0.0 |
| match-cpp | 300 | 2 | fixed | 309 | 1394 | 0.000% | 5.97 | 9.60 | 1.17 | 1.88 | 0.0 |
| match-rill | 300 | 3 | fixed | 251 | 1383 | 0.000% | 6.53 | 8.42 | 1.59 | 2.01 | 8.9 |
| match-tokio | 300 | 3 | fixed | 240 | 1727 | 0.000% | 7.78 | 8.46 | 1.76 | 1.91 | 2.7 |
| match-cpp | 300 | 3 | fixed | 196 | 1646 | 0.000% | 5.92 | 8.50 | 1.52 | 2.26 | 181.2 |
| match-rill | 300 | 2 | eager | 288 | 885 | 0.000% | 6.03 | 8.42 | 1.33 | 1.90 | 0.0 |

Late means at least 500 µs from the scheduled arrival. Dispatch is the start of the client update. Scheduled latency ends after full reply verification. Early reads are replies verified while waiting for a subsequent send. CPU and throttling include catch-up. The paced generator spins between arrivals, so client CPU includes intentional waiting.
