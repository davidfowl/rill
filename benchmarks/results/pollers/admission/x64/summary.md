# Native poller diagnostics on Linux

Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.

| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |
|---|---:|---:|---:|---:|---:|---:|---:|
| idle | 0 | 0.292 | 0.285 | 0.286 | 0.286 | 0.696 | 0 |
| idle | 1 | 0.425 | 0.285 | 0.408 | 0.408 | 1.054 | 0 |
| idle | 64 | 0.286 | 0.286 | 0.425 | 0.286 | 0.503 | 0 |
| idle | 512 | 0.419 | 0.286 | 0.285 | 0.286 | 0.929 | 0 |
| wake | 0 | 22.929 | 21.338 | 12.317 | 21.338 | 36.365 | 0 |
| wake | 1 | 22.649 | 12.379 | 12.377 | 12.379 | 27.478 | 0 |
| wake | 64 | 12.395 | 20.503 | 20.790 | 20.503 | 35.871 | 0 |
| wake | 512 | 20.835 | 12.402 | 12.332 | 12.402 | 28.514 | 0 |
| socket | 1 | 26.755 | 21.076 | 19.282 | 21.076 | 36.338 | 0 |
| socket | 64 | 18.727 | 19.425 | 18.866 | 18.866 | 35.763 | 0 |
| socket | 512 | 18.846 | 18.705 | 18.520 | 18.705 | 37.457 | 0 |
| accept | 16 | 3.774 | 3.782 | 3.774 | 3.774 | 7.862 | 0 |
| accept4 | 16 | 3.011 | 3.013 | 3.010 | 3.011 | 6.630 | 0 |

Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.
