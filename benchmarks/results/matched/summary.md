# Matched Linux loopback trials

Medians of 3 runs per configuration. Ranges span all runs. Each p99 is the median of the run percentiles. CPU time includes all process threads.

## Connection order

| Server | Setting | k updates/s | Range | p99 µs | Server µs/update | Client µs/update | Server cores | Client cores | Server voluntary switches/1k updates | Throttled ms/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | linear | 231.0 | 194–264 | 723 | 5.66 | 8.29 | 1.31 | 1.91 | 204 | 0.0 |
| match-tokio | linear | 287.4 | 262–309 | 540 | 5.81 | 6.05 | 1.67 | 1.74 | 65 | 0.0 |
| match-cpp | linear | 283.3 | 282–288 | 491 | 4.71 | 6.70 | 1.33 | 1.91 | 155 | 0.0 |
| match-rill | shuffle | 233.4 | 230–260 | 741 | 5.77 | 8.13 | 1.35 | 1.90 | 150 | 0.0 |
| match-tokio | shuffle | 255.9 | 256–275 | 529 | 6.31 | 6.78 | 1.62 | 1.77 | 81 | 0.5 |
| match-cpp | shuffle | 248.9 | 231–255 | 593 | 4.96 | 7.74 | 1.22 | 1.94 | 197 | 0.0 |

## Sender count

| Server | Setting | k updates/s | Range | p99 µs | Server µs/update | Client µs/update | Server cores | Client cores | Server voluntary switches/1k updates | Throttled ms/run |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 1 | 80.2 | 72–81 | 2589 | 7.56 | 12.24 | 0.59 | 0.98 | 646 | 0.0 |
| match-tokio | 1 | 105.7 | 91–116 | 2825 | 7.74 | 9.15 | 0.82 | 0.96 | 303 | 0.0 |
| match-cpp | 1 | 88.0 | 64–91 | 2113 | 6.27 | 10.96 | 0.52 | 0.96 | 705 | 0.0 |
| match-rill | 2 | 242.0 | 223–261 | 525 | 5.77 | 8.06 | 1.36 | 1.95 | 153 | 0.0 |
| match-tokio | 2 | 263.1 | 261–283 | 717 | 6.30 | 7.26 | 1.66 | 1.91 | 60 | 0.8 |
| match-cpp | 2 | 240.7 | 217–246 | 493 | 5.26 | 8.15 | 1.29 | 1.98 | 189 | 0.2 |
| match-rill | 4 | 247.8 | 240–263 | 1056 | 6.53 | 8.10 | 1.63 | 2.05 | 68 | 3.2 |
| match-tokio | 4 | 233.6 | 225–255 | 1039 | 7.53 | 7.96 | 1.77 | 1.93 | 22 | 37.6 |
| match-cpp | 4 | 302.5 | 262–304 | 1243 | 5.40 | 7.62 | 1.62 | 2.26 | 56 | 284.8 |
| match-rill | 8 | 212.7 | 201–224 | 1082 | 7.32 | 9.30 | 1.51 | 1.98 | 90 | 2.6 |
| match-tokio | 8 | 204.9 | 183–242 | 1105 | 8.61 | 9.42 | 1.76 | 1.93 | 18 | 146.0 |
| match-cpp | 8 | 227.2 | 185–250 | 1424 | 6.43 | 9.51 | 1.46 | 2.10 | 80 | 59.2 |

## Scheduled updates per second

| Server | Setting | k updates/s | Range | p99 µs | Server µs/update | Client µs/update | Server cores | Client cores | Server voluntary switches/1k updates | Throttled ms/run | Dispatch p99 µs | Scheduled p99 µs | Elapsed s |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 150000 | 149.3 | 149–149 | 358 | 6.40 | 13.13 | 0.96 | 1.96 | 365 | 0.0 | 21169 | 21382 | 4.019 |
| match-tokio | 150000 | 149.6 | 150–150 | 621 | 7.92 | 12.61 | 1.19 | 1.89 | 245 | 0.0 | 32067 | 32280 | 4.010 |
| match-cpp | 150000 | 149.2 | 123–150 | 1256 | 6.42 | 12.89 | 0.96 | 1.70 | 274 | 0.0 | 214000 | 214200 | 4.021 |
| match-rill | 200000 | 181.3 | 155–199 | 1006 | 6.63 | 9.47 | 1.20 | 1.72 | 163 | 0.0 | 436600 | 436800 | 4.413 |
| match-tokio | 200000 | 199.7 | 192–200 | 375 | 7.13 | 9.63 | 1.42 | 1.92 | 155 | 0.0 | 42735 | 42895 | 4.006 |
| match-cpp | 200000 | 195.3 | 192–197 | 668 | 5.78 | 9.56 | 1.11 | 1.86 | 232 | 0.0 | 141600 | 141800 | 4.096 |
| match-rill | 300000 | 176.0 | 150–224 | 1300 | 6.80 | 9.55 | 1.20 | 1.68 | 164 | 0.0 | 2796300 | 2796400 | 6.819 |
| match-tokio | 300000 | 252.4 | 205–254 | 452 | 6.47 | 7.31 | 1.63 | 1.81 | 70 | 0.0 | 731700 | 731800 | 4.754 |
| match-cpp | 300000 | 217.8 | 142–228 | 428 | 5.40 | 8.62 | 1.18 | 1.88 | 219 | 0.0 | 1452500 | 1452700 | 5.509 |

## HTTP, Redis and idle WebSockets

| Server | HTTP Gbit/s | CPU µs/object | p99 ms | M GET/s | CPU µs/GET | Batch p99 µs | Idle MiB at 1 | At 1,024 | At 4,096 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| match-rill | 61.41 | 263.58 | 4.16 | 3.31 | 0.541 | 400 | 34.75 | 35.49 | 36.41 |
| match-tokio | 55.73 | 290.37 | 4.70 | 2.32 | 0.734 | 903 | 4.14 | 5.64 | 10.14 |
| match-cpp | 64.20 | 254.75 | 3.67 | 2.63 | 0.634 | 1303 | 4.33 | 5.15 | 7.57 |
