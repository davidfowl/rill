# Native poller diagnostics on macOS

Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.

| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |
|---|---:|---:|---:|---:|---:|---:|---:|
| idle | 0 | 21.915 | 22.021 | 19.782 | 21.915 | 34.809 | 0 |
| idle | 1 | 22.441 | 22.408 | 21.993 | 22.408 | 38.012 | 0 |
| idle | 64 | 23.141 | 22.348 | 23.122 | 23.122 | 39.759 | 0 |
| idle | 512 | 24.900 | 28.913 | 21.748 | 24.900 | 75.962 | 0 |
| wake | 0 | 4.167 | 6.416 | 5.708 | 5.708 | 39.792 | 0 |
| wake | 1 | 7.437 | 4.416 | 7.417 | 7.417 | 43.500 | 0 |
| wake | 64 | 8.875 | 5.146 | 6.500 | 6.500 | 36.292 | 0 |
| wake | 512 | 8.416 | 7.979 | 6.458 | 7.979 | 41.666 | 0 |
| socket | 1 | 23.520 | 18.729 | 25.271 | 23.520 | 92.709 | 0 |
| socket | 64 | 28.021 | 21.041 | 18.791 | 21.041 | 88.625 | 0 |
| socket | 512 | 35.000 | 28.188 | 19.063 | 28.188 | 117.375 | 0 |
| kevent-single | 64 | 0.658 | 0.646 | 0.477 | 0.646 | 2.476 | 0 |
| kevent-batch | 64 | 0.353 | 0.294 | 0.256 | 0.294 | 1.740 | 0 |
| kevent-zero | 0 | 24.674 | 19.882 | 21.803 | 21.803 | 47.921 | 0 |
| kevent64-zero | 0 | 24.996 | 20.404 | 21.739 | 21.739 | 47.704 | 0 |
| kevent64-now | 0 | 0.314 | 0.296 | 0.292 | 0.296 | 0.763 | 0 |

Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.
