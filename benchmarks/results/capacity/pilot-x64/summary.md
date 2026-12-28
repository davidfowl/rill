# How much extra work can the client absorb?

Each row is the median of three trials at 315K arrivals/s. Park claims a group before sleeping. Due races for a group once its last arrival is due. After losing, it competes again. This experimental version can starve a sender. Loaded trials add at least 1 µs of measured client thread CPU per active update before dispatch. The work column includes clock overhead and overshoot.

Rates count replies verified by four seconds. Times are µs per update through drain. A pass requires over 300K/s, server CPU below 4.5 µs and scheduled p99 below 500 µs together. Progress compares the least and most updated active sessions.

## Four pinned sender and worker pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| park315 | Rill | 173.023 | 0.000 | 11.78 | 10.94 | 3178900 | 359 | 3179100 | 3179500 | 0 | 97.4% | 0/3 |
| park315 | C++ epoll | 178.250 | 0.000 | 11.97 | 10.52 | 3400900 | 383 | 3401200 | 3402100 | 0 | 98.1% | 0/3 |
| park315 | Tokio | 170.173 | 0.000 | 11.96 | 11.29 | 3357500 | 367 | 3357700 | 3359900 | 0 | 97.1% | 0/3 |
| parkLoaded315 | Rill | 163.700 | 1.037 | 13.04 | 11.01 | 3627300 | 364 | 3627700 | 3628800 | 0 | 97.4% | 0/3 |
| parkLoaded315 | C++ epoll | 169.474 | 1.038 | 12.85 | 10.44 | 3353700 | 348 | 3353900 | 3354300 | 0 | 97.1% | 0/3 |
| parkLoaded315 | Tokio | 162.238 | 1.038 | 13.12 | 11.40 | 3739000 | 368 | 3739300 | 3740500 | 0 | 96.2% | 0/3 |
| due315 | Rill | 172.548 | 0.000 | 11.91 | 10.94 | 3228100 | 362 | 3228400 | 3228900 | 0 | 96.8% | 0/3 |
| due315 | C++ epoll | 178.185 | 0.000 | 11.83 | 10.41 | 3027600 | 347 | 3027800 | 3028300 | 0 | 97.4% | 0/3 |
| due315 | Tokio | 169.786 | 0.000 | 11.97 | 11.32 | 3370800 | 367 | 3371100 | 3372100 | 0 | 95.5% | 0/3 |
| dueLoaded315 | Rill | 162.393 | 1.039 | 13.22 | 11.13 | 3687600 | 366 | 3687900 | 3688900 | 0 | 93.9% | 0/3 |
| dueLoaded315 | C++ epoll | 168.855 | 1.040 | 12.91 | 10.48 | 3390900 | 351 | 3391200 | 3391600 | 0 | 97.7% | 0/3 |
| dueLoaded315 | Tokio | 162.437 | 1.036 | 13.02 | 11.31 | 3699400 | 366 | 3699700 | 3700700 | 0 | 95.5% | 0/3 |

## Two senders and two workers on disjoint CPU pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| separatePark315 | Rill | 104.703 | 0.000 | 13.66 | 12.43 | 6433300 | 329 | 6433400 | 6435000 | 0 | 99.4% | 0/3 |
| separatePark315 | C++ epoll | 133.957 | 0.000 | 12.99 | 11.73 | 5287800 | 196 | 5287900 | 5288100 | 0 | 99.0% | 0/3 |
| separatePark315 | Tokio | 115.543 | 0.000 | 12.97 | 14.40 | 6811500 | 215 | 6811700 | 6812200 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | Rill | 117.509 | 1.039 | 14.36 | 12.40 | 6532100 | 237 | 6532200 | 6532400 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | C++ epoll | 125.201 | 1.038 | 14.12 | 11.71 | 6057800 | 224 | 6057900 | 6058100 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | Tokio | 107.431 | 1.040 | 14.32 | 14.52 | 7616700 | 274 | 7616800 | 7616900 | 0 | 99.4% | 0/3 |
| separateDue315 | Rill | 128.962 | 0.000 | 13.16 | 12.38 | 5710900 | 201 | 5711000 | 5711200 | 0 | 99.4% | 0/3 |
| separateDue315 | C++ epoll | 133.193 | 0.000 | 13.11 | 11.80 | 5379600 | 199 | 5379700 | 5379800 | 0 | 99.4% | 0/3 |
| separateDue315 | Tokio | 113.161 | 0.000 | 13.22 | 14.48 | 7131000 | 319 | 7131100 | 7133300 | 0 | 98.7% | 0/3 |
| separateDueLoaded315 | Rill | 119.671 | 1.039 | 14.23 | 12.41 | 6426000 | 235 | 6426200 | 6426500 | 0 | 99.0% | 0/3 |
| separateDueLoaded315 | C++ epoll | 125.138 | 1.039 | 14.15 | 11.75 | 6028800 | 207 | 6028900 | 6029100 | 0 | 99.4% | 0/3 |
| separateDueLoaded315 | Tokio | 108.200 | 1.038 | 14.15 | 14.37 | 7541100 | 261 | 7541300 | 7544400 | 0 | 99.0% | 0/3 |
