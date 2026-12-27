# Native poller diagnostics on Windows

Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.

| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |
|---|---:|---:|---:|---:|---:|---:|---:|
| idle | 0 | 0.013 | 0.019 | 0.016 | 0.016 | 0.019 | 0 |
| idle | 1 | 1.556 | 1.525 | 1.527 | 1.527 | 2.559 | 0 |
| idle | 64 | 15.700 | 15.216 | 15.327 | 15.327 | 29.400 | 0 |
| idle | 512 | 218.084 | 216.267 | 216.180 | 216.267 | 315.087 | 0 |
| wake | 0 | 16.600 | 13.300 | 13.200 | 13.300 | 32.300 | 0 |
| wake | 1 | 15104.750 | 15547.850 | 15498.450 | 15498.450 | 16156.600 | 0 |
| wake | 64 | 15501.400 | 15535.650 | 15531.200 | 15531.200 | 16095.900 | 0 |
| wake | 512 | 15291.950 | 15300.400 | 15282.050 | 15291.950 | 15874.700 | 0 |
| socket | 1 | 27.700 | 20.200 | 20.200 | 20.200 | 54.600 | 0 |
| socket | 64 | 28.600 | 21.800 | 21.050 | 21.800 | 41.600 | 1 |
| socket | 512 | 49.800 | 45.750 | 24.500 | 45.750 | 134.400 | 0 |
| iocp | 0 | 16.850 | 12.500 | 12.800 | 12.800 | 41.100 | 0 |
| iocp | 1 | 15.500 | 12.600 | 12.700 | 12.700 | 30.300 | 0 |
| iocp | 64 | 15.300 | 12.800 | 12.900 | 12.900 | 28.100 | 0 |
| iocp | 512 | 15.300 | 15.200 | 14.600 | 15.200 | 39.200 | 0 |

Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.
