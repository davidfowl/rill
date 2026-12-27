# Native poller diagnostics on Linux

Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.

| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |
|---|---:|---:|---:|---:|---:|---:|---:|
| idle | 0 | 0.179 | 0.242 | 0.249 | 0.242 | 0.393 | 0 |
| idle | 1 | 0.180 | 0.237 | 0.180 | 0.180 | 0.252 | 0 |
| idle | 64 | 0.180 | 0.179 | 0.248 | 0.180 | 0.268 | 0 |
| idle | 512 | 0.244 | 0.246 | 0.180 | 0.244 | 0.771 | 0 |
| wake | 0 | 9.899 | 15.299 | 13.638 | 13.638 | 55.618 | 0 |
| wake | 1 | 18.956 | 18.209 | 16.412 | 18.209 | 28.213 | 0 |
| wake | 64 | 9.360 | 19.099 | 17.763 | 17.763 | 29.458 | 0 |
| wake | 512 | 11.593 | 9.483 | 12.598 | 11.593 | 29.441 | 0 |
| socket | 1 | 15.735 | 19.513 | 20.492 | 19.513 | 39.781 | 0 |
| socket | 64 | 21.777 | 13.169 | 20.383 | 20.383 | 32.295 | 0 |
| socket | 512 | 21.038 | 26.818 | 20.648 | 21.038 | 40.514 | 0 |
| accept | 16 | 1.647 | 1.692 | 1.675 | 1.675 | 3.042 | 0 |
| accept4 | 16 | 1.281 | 1.312 | 1.304 | 1.304 | 2.355 | 0 |

Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.
