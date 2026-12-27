# Native poller diagnostics on Linux

Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.

| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |
|---|---:|---:|---:|---:|---:|---:|---:|
| idle | 0 | 0.377 | 0.488 | 0.374 | 0.377 | 0.892 | 0 |
| idle | 1 | 0.377 | 0.365 | 0.496 | 0.377 | 0.919 | 0 |
| idle | 64 | 0.386 | 0.500 | 0.371 | 0.386 | 0.960 | 0 |
| idle | 512 | 0.480 | 0.489 | 0.374 | 0.480 | 1.065 | 0 |
| wake | 0 | 11.111 | 16.976 | 19.959 | 16.976 | 27.346 | 0 |
| wake | 1 | 16.630 | 12.383 | 13.085 | 13.085 | 30.251 | 0 |
| wake | 64 | 14.898 | 11.713 | 20.500 | 14.898 | 31.873 | 0 |
| wake | 512 | 16.201 | 20.130 | 12.023 | 16.201 | 39.265 | 0 |
| socket | 1 | 14.717 | 15.388 | 14.377 | 14.717 | 28.778 | 0 |
| socket | 64 | 14.146 | 21.974 | 23.877 | 21.974 | 39.795 | 0 |
| socket | 512 | 23.802 | 25.363 | 14.707 | 23.802 | 41.597 | 0 |
| accept | 16 | 3.994 | 3.939 | 3.966 | 3.966 | 7.959 | 0 |
| accept4 | 16 | 2.908 | 2.937 | 2.914 | 2.914 | 6.048 | 0 |

Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.
