# Native poller diagnostics on Linux

Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.

| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |
|---|---:|---:|---:|---:|---:|---:|---:|
| idle | 0 | 0.277 | 0.272 | 0.276 | 0.276 | 0.390 | 0 |
| idle | 1 | 0.272 | 0.273 | 0.275 | 0.273 | 0.509 | 0 |
| idle | 64 | 0.271 | 0.266 | 0.273 | 0.271 | 0.420 | 0 |
| idle | 512 | 0.265 | 0.272 | 0.266 | 0.266 | 0.527 | 0 |
| wake | 0 | 10.400 | 10.303 | 10.175 | 10.303 | 13.648 | 0 |
| wake | 1 | 10.535 | 10.120 | 10.296 | 10.296 | 16.295 | 0 |
| wake | 64 | 9.968 | 10.164 | 10.796 | 10.164 | 13.480 | 0 |
| wake | 512 | 10.451 | 10.916 | 9.752 | 10.451 | 14.664 | 0 |
| socket | 1 | 16.332 | 16.579 | 15.936 | 16.332 | 19.392 | 0 |
| socket | 64 | 16.947 | 15.867 | 16.615 | 16.615 | 23.232 | 0 |
| socket | 512 | 16.727 | 16.404 | 16.052 | 16.404 | 20.807 | 0 |
| accept | 16 | 2.107 | 2.217 | 2.239 | 2.217 | 3.581 | 0 |
| accept4 | 16 | 1.550 | 1.675 | 1.635 | 1.635 | 3.350 | 0 |

Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.
