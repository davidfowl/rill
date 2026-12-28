# Ordinary HTTP sends

Eight rounds per source. Each source runs once at each position and follows each other source once within rounds. The same four logical CPUs host the server and eight verifying clients. Throughput counts the 1 MiB body. CPU is µs per verified response. Each trial follows two seconds of warm-up.

The table reports medians and the rate range over four-second trials. The final three columns compare each source with the ordinary Rill array within each round. A positive rate change means a faster transfer. Negative system CPU means less server kernel time per response. Joint wins count rounds with both higher throughput and lower system CPU.

| Source | Gbit/s | Range | Over 80 | Server µs | System µs | Client µs | p99 µs | Progress | RSS MiB | Rate change | System change | Joint wins |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 48.12 | 47.49–49.37 | 0/8 | 528.84 | 527.10 | 161.65 | 1807 | 95.4% | 6.40 | — | — | — |
| Rill 64-byte alignment | 85.48 | 78.82–86.97 | 7/8 | 245.47 | 243.41 | 145.22 | 1208 | 96.4% | 6.38 | 75.58% | -53.97% | 8/8 |
| Rill offset 8 | 84.69 | 81.08–86.82 | 8/8 | 246.06 | 243.98 | 147.68 | 1257 | 95.1% | 6.41 | 75.47% | -53.99% | 8/8 |
| Rill offset 16 | 84.45 | 80.49–86.91 | 8/8 | 247.05 | 244.97 | 148.49 | 1219 | 96.2% | 6.38 | 74.60% | -53.39% | 8/8 |
| Rill offset 32 | 85.07 | 78.11–86.28 | 7/8 | 246.08 | 243.94 | 146.29 | 1204 | 96.5% | 6.39 | 76.66% | -53.51% | 8/8 |
| Rill offset 88 | 48.66 | 48.04–48.97 | 0/8 | 528.63 | 527.12 | 158.61 | 1779 | 96.2% | 6.37 | 1.23% | 0.18% | 3/8 |
| C++ epoll | 84.88 | 82.11–87.35 | 8/8 | 245.74 | 244.77 | 144.31 | 1202 | 96.5% | 4.93 | 76.20% | -53.54% | 8/8 |
| Tokio | 85.79 | 79.21–86.68 | 6/8 | 245.19 | 242.69 | 143.22 | 1183 | 96.5% | 4.19 | 77.16% | -53.83% | 8/8 |

## Separate socket diagnostics

Offsets are the start of the entire response modulo 4,096. The first column of offsets comes from the eight untraced Rill processes at startup. The tracer samples sendto on all server threads for 0.8 seconds in a separate process. All captured calls must use MSG_NOSIGNAL. An initial send requests all 1,048,660 bytes. A continuation requests a smaller remainder. Tracing changes timing.

| Source | Untraced offsets | Traced offset | Initial | Full initial | Continuation | Partial | Failed |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 88 | 88 | 4712 | 4712 | 0 | 0 | 0 |
| Rill 64-byte alignment | 128 | 128 | 6064 | 6064 | 0 | 0 | 0 |
| Rill offset 8 | 8 | 8 | 6049 | 6049 | 0 | 0 | 0 |
| Rill offset 16 | 16 | 16 | 6039 | 6039 | 0 | 0 | 0 |
| Rill offset 32 | 32 | 32 | 6065 | 6065 | 0 | 0 | 0 |
| Rill offset 88 | 88 | 88 | 6061 | 6061 | 0 | 0 | 0 |
| C++ epoll | — | 16 | 5472 | 5472 | 0 | 0 | 0 |
| Tokio | — | 32 | 5765 | 5765 | 0 | 0 | 0 |

## CPU samples

Each process was sampled at 997 Hz for three seconds before tracing. Shares use all CPU samples for that process. Sendto requires a matching kernel stack frame. The last column shows the most frequent kernel instruction symbol in the server.

| Source | Server samples | Kernel | Sendto | Client samples | Client kernel | Top server kernel symbol |
|---|---:|---:|---:|---:|---:|---:|
| Rill array | 9127 | 99.7% | 98.8% | 2629 | 70.9% | `_copy_from_iter` (62.5%) |
| Rill 64-byte alignment | 7419 | 99.2% | 97.0% | 4245 | 71.9% | `_copy_from_iter` (17.2%) |
| Rill offset 8 | 7431 | 99.2% | 97.0% | 4256 | 70.0% | `_copy_from_iter` (17.8%) |
| Rill offset 16 | 7512 | 99.3% | 97.2% | 4170 | 71.2% | `_copy_from_iter` (18.2%) |
| Rill offset 32 | 7487 | 99.1% | 96.6% | 4209 | 72.1% | `_copy_from_iter` (17.0%) |
| Rill offset 88 | 9151 | 99.6% | 98.6% | 2620 | 70.3% | `_copy_from_iter` (62.6%) |
| C++ epoll | 7255 | 99.4% | 97.2% | 4204 | 68.4% | `_copy_from_iter` (18.0%) |
| Tokio | 7338 | 98.7% | 96.9% | 4149 | 69.5% | `_copy_from_iter` (17.9%) |
