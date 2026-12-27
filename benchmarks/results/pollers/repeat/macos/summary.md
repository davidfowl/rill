# Native poller diagnostics on macOS

Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.

| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |
|---|---:|---:|---:|---:|---:|---:|---:|
| idle | 0 | 26.273 | 21.492 | 29.730 | 26.273 | 72.285 | 0 |
| idle | 1 | 26.008 | 27.105 | 24.699 | 26.008 | 107.426 | 0 |
| idle | 64 | 25.652 | 24.016 | 24.510 | 24.510 | 62.522 | 0 |
| idle | 512 | 26.251 | 24.582 | 25.435 | 25.435 | 110.990 | 0 |
| wake | 0 | 9.729 | 11.979 | 9.604 | 9.729 | 57.125 | 0 |
| wake | 1 | 8.833 | 13.750 | 10.500 | 10.500 | 115.542 | 0 |
| wake | 64 | 8.541 | 8.938 | 8.563 | 8.563 | 55.000 | 0 |
| wake | 512 | 5.688 | 11.104 | 11.208 | 11.104 | 125.333 | 0 |
| socket | 1 | 47.500 | 46.229 | 30.167 | 46.229 | 1014.959 | 0 |
| socket | 64 | 25.791 | 24.834 | 47.188 | 25.791 | 139.667 | 0 |
| socket | 512 | 23.667 | 29.541 | 35.563 | 29.541 | 183.708 | 0 |
| kevent-single | 64 | 0.775 | 0.612 | 0.602 | 0.612 | 3.812 | 0 |
| kevent-batch | 64 | 0.406 | 0.338 | 0.330 | 0.338 | 2.024 | 0 |
| kevent-zero | 0 | 24.504 | 25.207 | 25.967 | 25.207 | 118.974 | 0 |
| kevent64-zero | 0 | 25.218 | 24.400 | 26.122 | 25.218 | 94.717 | 0 |
| kevent64-now | 0 | 0.376 | 0.318 | 0.327 | 0.327 | 1.361 | 0 |

Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.
