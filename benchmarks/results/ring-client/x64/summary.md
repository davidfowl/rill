# WebSocket client submission methods

Client CPUs 0,2. Server CPUs 1,3. Medians of three fresh processes per row. Both CPU columns use process time including the final drain. Verified throughput counts only replies checked by the four-second cutoff. Scheduled p99 includes all updates and starts at the target arrival. A pass requires over 300K/s verified, less than 4.5 µs of server CPU per update and scheduled p99 below 500 µs in the same trial.

| Offer k/s | Stack | Driver | Verified k/s | Client cores | Server cores | Client µs | Server µs | Client system µs | Server system µs | From encode p99 µs | Scheduled p99 µs | Late ≥500 µs % | Passes |
|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 120 | rill | direct | 119.995 | 1.95 | 1.13 | 16.22 | 9.44 | 10.41 | 8.17 | 180 | 4270 | 4.51 | — |
| 120 | rill | staged | 119.995 | 1.95 | 1.14 | 16.21 | 9.54 | 10.38 | 8.25 | 205 | 4125 | 4.38 | — |
| 120 | rill | send | 119.992 | 1.95 | 1.17 | 16.26 | 9.79 | 10.61 | 8.50 | 209 | 5896 | 3.99 | — |
| 120 | rill | duplex | 119.995 | 1.93 | 1.17 | 16.06 | 9.73 | 10.78 | 8.40 | 225 | 10484 | 6.68 | — |
| 315 | rill | direct | 162.429 | 1.91 | 1.49 | 11.68 | 9.13 | 10.66 | 7.90 | 180 | 3664500 | 100.00 | 0/3 |
| 315 | rill | staged | 168.499 | 1.89 | 1.49 | 11.20 | 8.78 | 10.28 | 7.60 | 204 | 3382600 | 100.00 | 0/3 |
| 315 | rill | send | 162.290 | 1.90 | 1.51 | 11.66 | 9.25 | 10.96 | 7.98 | 211 | 3697800 | 100.00 | 0/3 |
| 315 | rill | duplex | 160.991 | 1.88 | 1.50 | 11.64 | 9.29 | 11.08 | 8.01 | 217 | 3763600 | 100.00 | 0/3 |
| 315 | cpp | direct | 162.509 | 1.92 | 1.47 | 11.77 | 8.99 | 10.79 | 8.15 | 182 | 3688900 | 100.00 | 0/3 |
| 315 | cpp | staged | 163.628 | 1.90 | 1.47 | 11.51 | 8.85 | 10.54 | 8.08 | 207 | 3551900 | 100.00 | 0/3 |
| 315 | cpp | send | 170.218 | 1.90 | 1.49 | 11.23 | 8.78 | 10.56 | 7.97 | 203 | 3386100 | 100.00 | 0/3 |
| 315 | cpp | duplex | 162.572 | 1.89 | 1.49 | 11.65 | 9.10 | 11.09 | 8.25 | 213 | 3684800 | 100.00 | 0/3 |
| 315 | tokio | direct | 161.186 | 1.75 | 1.67 | 10.82 | 10.34 | 9.90 | 7.81 | 161 | 3767000 | 100.00 | 0/3 |
| 315 | tokio | staged | 157.062 | 1.69 | 1.63 | 10.77 | 10.38 | 9.92 | 7.82 | 226 | 4072500 | 100.00 | 0/3 |
| 315 | tokio | send | 150.900 | 1.67 | 1.62 | 10.92 | 10.60 | 10.24 | 8.01 | 229 | 4198200 | 100.00 | 0/3 |
| 315 | tokio | duplex | 150.105 | 1.68 | 1.62 | 11.11 | 10.74 | 10.51 | 8.09 | 228 | 4292700 | 100.00 | 0/3 |
| 360 | rill | direct | 165.950 | 1.91 | 1.49 | 11.23 | 8.76 | 10.25 | 7.62 | 175 | 4417500 | 100.00 | 0/3 |
| 360 | rill | staged | 170.985 | 1.90 | 1.49 | 11.00 | 8.63 | 10.07 | 7.57 | 209 | 4289400 | 100.00 | 0/3 |
| 360 | rill | send | 168.867 | 1.90 | 1.50 | 11.23 | 8.92 | 10.56 | 7.74 | 210 | 4477400 | 100.00 | 0/3 |
| 360 | rill | duplex | 162.657 | 1.89 | 1.51 | 11.37 | 9.11 | 10.84 | 7.89 | 215 | 4816700 | 100.00 | 0/3 |

## Sender counters

Per-update CPU from the two sender thread clocks. Enter counts exclude traced runs. A hit is one complete 18-byte response returned directly by the speculative receive. Misses and partial reads require synchronous follow-up.

| Offer k/s | Stack | Driver | Sender µs | Verified range k/s | Least / most % | Groups | Enters / 1K | Write fallbacks | Hits % | Partial | Misses % |
|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 120 | rill | direct | 16.13 | 119.99–119.99 | 98.3 | — | 0.00 | 0 | — | — | — |
| 120 | rill | staged | 16.12 | 119.99–119.99 | 97.5 | 30030 | 0.00 | 0 | — | — | — |
| 120 | rill | send | 16.16 | 119.99–119.99 | 97.5 | 30030 | 62.56 | 0 | — | — | — |
| 120 | rill | duplex | 15.96 | 119.99–120.00 | 98.3 | 30030 | 62.56 | 0 | 93.89 | 0 | 6.11 |
| 315 | rill | direct | 11.65 | 161.42–177.76 | 99.4 | — | 0.00 | 0 | — | — | — |
| 315 | rill | staged | 11.16 | 162.64–176.62 | 99.4 | 78827 | 0.00 | 0 | — | — | — |
| 315 | rill | send | 11.62 | 160.41–175.58 | 99.4 | 78827 | 62.56 | 0 | — | — | — |
| 315 | rill | duplex | 11.60 | 159.63–177.06 | 98.7 | 78827 | 62.56 | 0 | 92.09 | 0 | 7.91 |
| 315 | cpp | direct | 11.74 | 162.31–175.18 | 99.4 | — | 0.00 | 0 | — | — | — |
| 315 | cpp | staged | 11.47 | 163.44–176.50 | 98.7 | 78827 | 0.00 | 0 | — | — | — |
| 315 | cpp | send | 11.20 | 162.25–174.86 | 99.4 | 78827 | 62.56 | 0 | — | — | — |
| 315 | cpp | duplex | 11.62 | 161.85–176.33 | 99.4 | 78827 | 62.56 | 0 | 92.71 | 0 | 7.29 |
| 315 | tokio | direct | 10.79 | 157.09–162.35 | 99.4 | — | 0.00 | 0 | — | — | — |
| 315 | tokio | staged | 10.74 | 151.98–157.07 | 99.4 | 78827 | 0.00 | 0 | — | — | — |
| 315 | tokio | send | 10.89 | 149.45–155.59 | 99.4 | 78827 | 62.56 | 0 | — | — | — |
| 315 | tokio | duplex | 11.08 | 149.85–155.45 | 99.4 | 78827 | 62.56 | 0 | 74.04 | 0 | 25.96 |
| 360 | rill | direct | 11.19 | 161.16–175.09 | 98.9 | — | 0.00 | 0 | — | — | — |
| 360 | rill | staged | 10.97 | 162.52–171.28 | 99.2 | 90088 | 0.00 | 0 | — | — | — |
| 360 | rill | send | 11.20 | 161.25–171.50 | 99.4 | 90088 | 62.56 | 0 | — | — | — |
| 360 | rill | duplex | 11.34 | 161.39–164.69 | 98.3 | 90088 | 62.56 | 0 | 92.08 | 0 | 7.92 |

## Traced controls

Whole-client strace counts including setup, warm-up, primer and teardown. Each run separately checked 80,012 scheduled updates over 1,023 active sockets and one expiration. Do not use the tracer timings to compare throughput.

| Driver | sendto | recvfrom | io_uring_setup | io_uring_enter |
|---|---:|---:|---:|---:|
| direct | 113956 | 113957 | 0 | 0 |
| staged | 114201 | 114202 | 0 | 0 |
| send | 4095 | 130428 | 2 | 18059 |
| duplex | 4095 | 37996 | 2 | 22571 |
