# Ordinary HTTP sends

Eight rounds per source. Each source runs once at each position and follows each other source once within rounds. The same four logical CPUs host the server and eight verifying clients. Throughput counts the 1 MiB body. CPU is µs per verified response. Each trial follows two seconds of warm-up.

The table reports medians and the rate range over four-second trials. The final three columns compare each source with the ordinary Rill array within each round. A positive rate change means a faster transfer. Negative system CPU means less server kernel time per response. Joint wins count rounds with both higher throughput and lower system CPU.

| Source | Gbit/s | Range | Over 80 | Server µs | System µs | Client µs | p99 µs | Progress | RSS MiB | Rate change | System change | Joint wins |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 99.59 | 97.06–101.46 | 8/8 | 164.15 | 160.76 | 170.76 | 1598 | 95.4% | 5.75 | — | — | — |
| Rill 64-byte alignment | 98.95 | 96.89–101.21 | 8/8 | 164.44 | 160.83 | 171.43 | 1612 | 94.8% | 5.73 | -0.32% | 0.02% | 3/8 |
| Rill offset 8 | 99.53 | 97.16–101.48 | 8/8 | 164.20 | 160.42 | 171.64 | 1604 | 94.9% | 5.74 | -0.37% | -0.21% | 2/8 |
| Rill offset 16 | 99.48 | 96.84–102.16 | 8/8 | 164.51 | 160.61 | 171.36 | 1599 | 94.9% | 5.75 | -0.33% | -0.20% | 3/8 |
| Rill offset 32 | 99.53 | 97.89–101.36 | 8/8 | 164.43 | 160.95 | 171.56 | 1594 | 94.5% | 5.75 | -0.04% | -0.08% | 4/8 |
| Rill offset 88 | 99.38 | 97.04–100.91 | 8/8 | 165.21 | 160.87 | 171.35 | 1602 | 94.2% | 5.74 | -0.10% | 0.09% | 3/8 |
| C++ epoll | 100.37 | 98.58–102.84 | 8/8 | 162.33 | 160.55 | 170.77 | 1590 | 94.5% | 4.57 | 1.61% | -0.79% | 7/8 |
| Tokio | 99.56 | 96.79–101.45 | 8/8 | 164.99 | 159.66 | 169.94 | 1580 | 95.3% | 3.46 | 0.25% | -1.07% | 4/8 |

## Separate socket diagnostics

Offsets are the start of the entire response modulo 4,096. The first column of offsets comes from the eight untraced Rill processes at startup. The tracer samples sendto on all server threads for 0.8 seconds in a separate process. All captured calls must use MSG_NOSIGNAL. An initial send requests all 1,048,660 bytes. A continuation requests a smaller remainder. Tracing changes timing.

| Source | Untraced offsets | Traced offset | Initial | Full initial | Continuation | Partial | Failed |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill array | 88 | 88 | 5584 | 5584 | 0 | 0 | 0 |
| Rill 64-byte alignment | 128 | 128 | 5953 | 5953 | 0 | 0 | 0 |
| Rill offset 8 | 8 | 8 | 5898 | 5898 | 0 | 0 | 0 |
| Rill offset 16 | 16 | 16 | 6285 | 6285 | 0 | 0 | 0 |
| Rill offset 32 | 32 | 32 | 6307 | 6307 | 0 | 0 | 0 |
| Rill offset 88 | 88 | 88 | 6262 | 6262 | 0 | 0 | 0 |
| C++ epoll | — | 16 | 6364 | 6364 | 0 | 0 | 0 |
| Tokio | — | 32 | 6127 | 6127 | 0 | 0 | 0 |

## CPU samples

Each process was sampled at 997 Hz for three seconds before tracing. Shares use all CPU samples for that process. Sendto requires a matching kernel stack frame. The last column shows the most frequent kernel instruction symbol in the server.

| Source | Server samples | Kernel | Sendto | Client samples | Client kernel | Top server kernel symbol |
|---|---:|---:|---:|---:|---:|---:|
| Rill array | 5751 | 97.7% | 92.6% | 5963 | 69.5% | `__arch_copy_from_user` (31.6%) |
| Rill 64-byte alignment | 5736 | 97.8% | 93.1% | 5975 | 69.1% | `__arch_copy_from_user` (33.7%) |
| Rill offset 8 | 5700 | 97.8% | 93.1% | 6008 | 70.2% | `__arch_copy_from_user` (35.2%) |
| Rill offset 16 | 5695 | 97.9% | 92.9% | 5975 | 70.6% | `__arch_copy_from_user` (32.7%) |
| Rill offset 32 | 5779 | 97.4% | 92.9% | 5928 | 70.6% | `__arch_copy_from_user` (34.2%) |
| Rill offset 88 | 5726 | 98.2% | 93.0% | 5996 | 69.8% | `__arch_copy_from_user` (32.6%) |
| C++ epoll | 5721 | 98.7% | 94.2% | 5995 | 71.3% | `__arch_copy_from_user` (34.1%) |
| Tokio | 5745 | 96.0% | 90.9% | 5938 | 70.2% | `__arch_copy_from_user` (31.9%) |
