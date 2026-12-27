# Native poller diagnostics on Windows

Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.

| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |
|---|---:|---:|---:|---:|---:|---:|---:|
| idle | 0 | 0.009 | 0.009 | 0.009 | 0.009 | 0.022 | 0 |
| idle | 1 | 1.191 | 1.200 | 1.498 | 1.200 | 3.044 | 0 |
| idle | 64 | 12.341 | 12.414 | 12.400 | 12.400 | 18.747 | 0 |
| idle | 512 | 148.427 | 147.834 | 149.050 | 148.427 | 196.213 | 0 |
| wake | 0 | 11.400 | 10.850 | 10.500 | 10.850 | 90.200 | 0 |
| wake | 1 | 15409.350 | 15485.400 | 15495.850 | 15485.400 | 16093.600 | 0 |
| wake | 64 | 15411.650 | 15328.400 | 5689.850 | 15328.400 | 15963.300 | 1 |
| wake | 512 | 15084.400 | 15031.100 | 5517.900 | 15031.100 | 15457.800 | 0 |
| socket | 1 | 13.200 | 13.100 | 16.500 | 13.200 | 43.400 | 0 |
| socket | 64 | 13.700 | 14.000 | 13.850 | 13.850 | 28.900 | 7 |
| socket | 512 | 16.600 | 16.800 | 21.300 | 16.800 | 42.300 | 2 |

Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.
