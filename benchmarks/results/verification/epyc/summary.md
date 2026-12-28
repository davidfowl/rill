# WebSocket dispatch and verification

Three runs per row. Four seconds of scheduled arrivals after two seconds of warm-up. Each run includes a 125 ms paced primer in the warm-up and checks every reply through drain. Client and server use separate CPU pairs. Times and rates are medians.

## Two senders with inline verification

Batch uses 16 slots per sender. Elastic starts with 16 and permits up to 256 by probing the head. All use groups of eight. Forced reads count refills that needed room after a failed probe. A dash marks the batch policy, which always uses blocking reads. Passes count runs over 300K verified/s by cutoff with server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same trial.

| Offer k/s and mode | Server | Verified k/s | Client µs | Server µs | User µs | Forced reads | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Min/max progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 315 batch | Rill | 264.320 | 6.52 | 5.89 | 0.67 | — | 822000 | 256 | 822000 | 98.1% | 0/3 |
| 315 batch | C++ epoll | 283.667 | 5.98 | 5.22 | 0.50 | — | 471800 | 237 | 471900 | 96.8% | 0/3 |
| 315 batch | Tokio | 260.344 | 5.48 | 6.75 | 1.25 | — | 850100 | 222 | 850200 | 98.1% | 0/3 |
| 315 batch | libuv | 274.188 | 5.80 | 5.86 | 0.77 | — | 561400 | 245 | 561400 | 96.8% | 0/3 |
| 315 batch | Netty | 217.514 | 6.05 | 7.28 | 2.60 | — | 1514000 | 324 | 1514100 | 98.1% | 0/3 |
| 315 batch | Kestrel | 132.750 | 8.66 | 13.97 | 5.28 | — | 5675800 | 559 | 5676000 | 98.7% | 0/3 |
| 315 elastic | Rill | 297.308 | 6.36 | 5.40 | 0.67 | 7483 | 282300 | 2588 | 282400 | 95.6% | 0/3 |
| 315 elastic | C++ epoll | 286.378 | 6.59 | 5.64 | 0.48 | 9190 | 464800 | 3045 | 465200 | 91.3% | 0/3 |
| 315 elastic | Tokio | 314.984 | 5.86 | 5.99 | 1.10 | 4501 | 114600 | 2640 | 115400 | 97.4% | 0/3 |
| 315 elastic | libuv | 285.451 | 6.23 | 6.29 | 0.71 | 11377 | 407000 | 3443 | 407100 | 96.2% | 0/3 |
| 315 elastic | Netty | 225.141 | 6.77 | 8.05 | 2.72 | 38869 | 1674500 | 5561 | 1676900 | 99.0% | 0/3 |
| 315 elastic | Kestrel | 158.195 | 8.58 | 11.60 | 4.51 | 34271 | 4016500 | 7273 | 4018400 | 99.0% | 0/3 |
| 360 elastic | Rill | 300.943 | 6.33 | 5.74 | 0.67 | 7870 | 887600 | 2977 | 887900 | 98.3% | 0/3 |
| 360 elastic | C++ epoll | 336.337 | 5.59 | 4.55 | 0.44 | 7944 | 392100 | 2642 | 392100 | 96.6% | 0/3 |
| 360 elastic | Tokio | 330.692 | 5.67 | 5.69 | 1.07 | 3285 | 338800 | 2662 | 339900 | 94.7% | 0/3 |
| 360 elastic | libuv | 335.833 | 5.65 | 4.90 | 0.69 | 11829 | 400300 | 2670 | 401500 | 97.8% | 0/3 |
| 360 elastic | Netty | 210.508 | 6.34 | 7.70 | 2.33 | 59079 | 2328300 | 5610 | 2330400 | 98.9% | 0/3 |
| 360 elastic | Kestrel | 160.791 | 8.56 | 11.78 | 4.51 | 46295 | 5153200 | 7510 | 5155500 | 98.3% | 0/3 |

## One writer and one verifier

The writer sends each update at or after its target. Publication groups control when the verifier sees the slots. The writer waits for credit only when 256 slots are outstanding. Posted counts completed writes by the cutoff. Write time includes encoding, masking, the send and any descheduling in that interval. Writer and reader CPU include spinning.

| Offer k/s and group | Server | Posted k/s | Verified k/s | Writer CPU µs | Reader CPU µs | Server CPU µs | Encode and write µs | Waiting for space ms | Write return p99 µs | Scheduled p99 µs | No waits |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 120 × 1 | Rill | 120.000 | 119.999 | 8.26 | 2.88 | 8.65 | 7.04 | 28.25 | 52500 | 53061 | 0/3 |
| 300 × 1 | Rill | 166.153 | 166.153 | 5.95 | 2.16 | 7.49 | 5.74 | 185.93 | 3168600 | 3168800 | 0/3 |
| 300 × 1 | C++ epoll | 150.561 | 150.561 | 6.27 | 2.16 | 7.45 | 6.12 | 150.04 | 3530600 | 3530600 | 0/3 |
| 300 × 1 | Tokio | 216.719 | 216.707 | 4.45 | 1.32 | 6.88 | 4.22 | 70.38 | 1356500 | 1356700 | 0/3 |
| 300 × 16 | Rill | 145.816 | 145.816 | 6.97 | 6.14 | 6.22 | 6.74 | 166.29 | 4333700 | 4333800 | 0/3 |
| 360 × 1 | Rill | 153.203 | 153.169 | 6.26 | 2.05 | 7.56 | 6.12 | 166.33 | 5043800 | 5044900 | 0/3 |
| 360 × 1 | C++ epoll | 158.179 | 158.175 | 6.30 | 2.20 | 7.19 | 6.11 | 128.30 | 5045300 | 5045400 | 0/3 |
| 360 × 1 | Tokio | 224.804 | 224.802 | 4.59 | 1.49 | 7.83 | 4.43 | 87.18 | 2602600 | 2602700 | 0/3 |
