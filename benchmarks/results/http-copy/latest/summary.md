# Ordinary HTTP sends

Eight rounds per source. Each source runs once at each position and follows each other source once within rounds. The same four logical CPUs host the server and eight verifying clients. Throughput counts the 1 MiB body. CPU is µs per verified response. Each trial follows two seconds of warm-up.

The table reports medians and the rate range over four-second trials. The final three columns compare each source with the ordinary Rill array within each round. A positive rate change means a faster transfer. Negative system CPU means less server kernel time per response. Joint wins count rounds with both higher throughput and lower system CPU.

| Source | Gbit/s | Range | Over 80 | Server µs | System µs | Client µs | p99 µs | Progress | RSS MiB | Rate change | System change | Joint wins |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 69.28 | 68.67–69.42 | 0/8 | 228.27 | 225.51 | 252.44 | 1924 | 95.1% | 6.27 | — | — | — |
| Rill 64-byte alignment | 69.30 | 68.23–69.54 | 0/8 | 227.60 | 224.64 | 253.01 | 1922 | 96.5% | 6.26 | 0.14% | -0.22% | 4/8 |
| Rill offset 8 | 69.07 | 66.66–69.30 | 0/8 | 228.33 | 225.56 | 253.09 | 1951 | 95.4% | 6.29 | -0.23% | 0.01% | 2/8 |
| Rill offset 16 | 69.26 | 67.63–69.44 | 0/8 | 227.86 | 224.99 | 252.94 | 1928 | 96.5% | 6.31 | 0.01% | -0.16% | 3/8 |
| Rill offset 32 | 69.24 | 68.70–69.34 | 0/8 | 228.14 | 225.41 | 253.99 | 1926 | 96.3% | 6.27 | -0.06% | -0.08% | 1/8 |
| Rill offset 88 | 69.18 | 68.76–69.45 | 0/8 | 228.29 | 225.47 | 253.28 | 1923 | 96.9% | 6.33 | -0.12% | -0.07% | 3/8 |
| C++ epoll | 69.48 | 69.27–69.75 | 0/8 | 227.35 | 225.70 | 251.96 | 1916 | 96.7% | 5.00 | 0.43% | 0.14% | 3/8 |
| Tokio | 69.23 | 67.49–69.45 | 0/8 | 228.66 | 225.46 | 252.17 | 1924 | 96.9% | 4.14 | -0.01% | 0.15% | 2/8 |

## Separate socket diagnostics

Offsets are the start of the entire response modulo 4,096. The first column of offsets comes from the eight untraced Rill processes at startup. The tracer samples sendto on all server threads for 0.8 seconds in a separate process. All captured calls must use MSG_NOSIGNAL. An initial send requests all 1,048,660 bytes. A continuation requests a smaller remainder. Tracing changes timing.

| Source | Untraced offsets | Traced offset | Initial | Full initial | Continuation | Partial | Failed |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 88 | 88 | 5569 | 5569 | 0 | 0 | 0 |
| Rill 64-byte alignment | 128 | 128 | 5586 | 5586 | 0 | 0 | 0 |
| Rill offset 8 | 8 | 8 | 5602 | 5602 | 0 | 0 | 0 |
| Rill offset 16 | 16 | 16 | 5495 | 5495 | 0 | 0 | 0 |
| Rill offset 32 | 32 | 32 | 5531 | 5531 | 0 | 0 | 0 |
| Rill offset 88 | 88 | 88 | 5551 | 5551 | 0 | 0 | 0 |
| C++ epoll | — | 16 | 5375 | 5375 | 0 | 0 | 0 |
| Tokio | — | 32 | 5588 | 5588 | 0 | 0 | 0 |

## CPU samples

Each process was sampled at 997 Hz for three seconds before tracing. Shares use all CPU samples for that process. Sendto requires a matching kernel stack frame. The last column shows the most frequent kernel instruction symbol in the server.

| Source | Server samples | Kernel | Sendto | Client samples | Client kernel | Top server kernel symbol |
|---|---:|---:|---:|---:|---:|---:|
| Rill array | 5568 | 98.8% | 96.6% | 6168 | 61.8% | `_copy_from_iter` (28.8%) |
| Rill 64-byte alignment | 5547 | 99.2% | 96.9% | 6197 | 61.9% | `_copy_from_iter` (30.0%) |
| Rill offset 8 | 5567 | 98.8% | 96.3% | 6184 | 59.5% | `_copy_from_iter` (28.7%) |
| Rill offset 16 | 5508 | 98.9% | 96.5% | 6245 | 61.8% | `_copy_from_iter` (29.2%) |
| Rill offset 32 | 5558 | 99.1% | 96.8% | 6187 | 58.1% | `_copy_from_iter` (29.7%) |
| Rill offset 88 | 5579 | 98.6% | 96.3% | 6183 | 58.7% | `_copy_from_iter` (28.6%) |
| C++ epoll | 5524 | 99.4% | 97.3% | 6189 | 60.0% | `_copy_from_iter` (29.8%) |
| Tokio | 5546 | 97.9% | 96.0% | 6126 | 60.2% | `_copy_from_iter` (29.3%) |
