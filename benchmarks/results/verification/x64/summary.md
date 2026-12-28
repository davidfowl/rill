# WebSocket dispatch and verification

Three runs per row. Four seconds of scheduled arrivals after two seconds of warm-up. Each run includes a 125 ms paced primer in the warm-up and checks every reply through drain. Client and server use separate CPU pairs. Times and rates are medians.

## Two senders with inline verification

Batch uses 16 slots per sender. Elastic starts with 16 and permits up to 256 by probing the head. All use groups of eight. Forced reads count refills that needed room after a failed probe. A dash marks the batch policy, which always uses blocking reads. Passes count runs over 300K verified/s by cutoff with server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same trial.

| Offer k/s and mode | Server | Verified k/s | Client µs | Server µs | User µs | Forced reads | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Min/max progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 315 batch | Rill | 314.992 | 6.27 | 5.75 | 0.50 | — | 56101 | 114 | 56179 | 99.0% | 0/3 |
| 315 batch | C++ epoll | 311.817 | 6.30 | 5.86 | 0.33 | — | 46433 | 116 | 46511 | 98.7% | 0/3 |
| 315 batch | Tokio | 266.469 | 6.63 | 6.84 | 1.14 | — | 794400 | 144 | 794500 | 99.4% | 0/3 |
| 315 batch | libuv | 304.675 | 6.34 | 6.08 | 0.47 | — | 146600 | 125 | 146700 | 98.7% | 0/3 |
| 315 batch | Netty | 247.774 | 6.75 | 7.44 | 1.92 | — | 1020700 | 260 | 1020700 | 99.0% | 0/3 |
| 315 batch | Kestrel | 174.705 | 8.38 | 11.38 | 4.02 | — | 3153300 | 247 | 3153500 | 99.4% | 0/3 |
| 315 elastic | Rill | 314.992 | 6.35 | 5.70 | 0.52 | 4 | 12521 | 848 | 12603 | 99.0% | 0/3 |
| 315 elastic | C++ epoll | 314.495 | 6.35 | 5.68 | 0.29 | 15 | 24715 | 879 | 24810 | 99.4% | 0/3 |
| 315 elastic | Tokio | 314.991 | 6.33 | 5.83 | 0.82 | 80 | 20338 | 563 | 20898 | 99.0% | 0/3 |
| 315 elastic | libuv | 314.990 | 6.33 | 5.82 | 0.41 | 28 | 8746 | 1117 | 8857 | 98.7% | 0/3 |
| 315 elastic | Netty | 289.818 | 5.95 | 6.76 | 1.67 | 36624 | 321400 | 3558 | 323000 | 98.7% | 0/3 |
| 315 elastic | Kestrel | 202.183 | 6.65 | 9.68 | 3.11 | 57771 | 2086600 | 4544 | 2089200 | 99.4% | 0/3 |
| 360 elastic | Rill | 299.485 | 6.37 | 5.80 | 0.47 | 722 | 696200 | 2348 | 696300 | 98.3% | 0/3 |
| 360 elastic | C++ epoll | 324.774 | 6.11 | 5.64 | 0.30 | 38 | 404200 | 1043 | 404200 | 99.2% | 0/3 |
| 360 elastic | Tokio | 321.077 | 6.08 | 5.74 | 0.76 | 87 | 490500 | 621 | 490700 | 98.9% | 0/3 |
| 360 elastic | libuv | 330.026 | 6.01 | 5.72 | 0.40 | 112 | 346100 | 1375 | 346100 | 99.4% | 0/3 |
| 360 elastic | Netty | 291.061 | 5.80 | 6.65 | 1.67 | 41135 | 847200 | 3363 | 848700 | 98.9% | 0/3 |
| 360 elastic | Kestrel | 199.026 | 7.36 | 10.88 | 3.74 | 62074 | 3819900 | 4953 | 3823100 | 99.4% | 0/3 |

## One writer and one verifier

The writer sends each update at or after its target. Publication groups control when the verifier sees the slots. The writer waits for credit only when 256 slots are outstanding. Posted counts completed writes by the cutoff. Write time includes encoding, masking, the send and any descheduling in that interval. Writer and reader CPU include spinning.

| Offer k/s and group | Server | Posted k/s | Verified k/s | Writer CPU µs | Reader CPU µs | Server CPU µs | Encode and write µs | Waiting for space ms | Write return p99 µs | Scheduled p99 µs | No waits |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 120 × 1 | Rill | 116.480 | 116.470 | 8.53 | 2.30 | 9.17 | 8.40 | 3.18 | 137700 | 137800 | 1/3 |
| 300 × 1 | Rill | 113.669 | 113.665 | 8.79 | 2.37 | 9.23 | 8.69 | 9.55 | 6474600 | 6474600 | 0/3 |
| 300 × 1 | C++ epoll | 113.417 | 113.416 | 8.99 | 2.40 | 9.39 | 8.89 | 12.74 | 6718300 | 6718300 | 0/3 |
| 300 × 1 | Tokio | 134.290 | 134.290 | 7.02 | 1.84 | 9.54 | 6.93 | 1.28 | 4377600 | 4377600 | 0/3 |
| 300 × 16 | Rill | 142.493 | 142.492 | 7.01 | 6.48 | 7.58 | 6.86 | 8.26 | 4371600 | 4371600 | 0/3 |
| 360 × 1 | Rill | 109.843 | 109.842 | 9.21 | 2.46 | 9.55 | 9.11 | 3.53 | 9168200 | 9168200 | 0/3 |
| 360 × 1 | C++ epoll | 108.047 | 108.047 | 8.94 | 2.43 | 9.38 | 8.83 | 10.58 | 8787500 | 8787600 | 0/3 |
| 360 × 1 | Tokio | 152.319 | 152.318 | 7.08 | 1.83 | 9.53 | 6.99 | 8.00 | 6147300 | 6147300 | 0/3 |
