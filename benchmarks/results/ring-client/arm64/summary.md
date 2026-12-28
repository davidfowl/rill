# WebSocket client submission methods

Client CPUs 0,1. Server CPUs 2,3. Medians of three fresh processes per row. Both CPU columns use process time including the final drain. Verified throughput counts only replies checked by the four-second cutoff. Scheduled p99 includes all updates and starts at the target arrival. A pass requires over 300K/s verified, less than 4.5 µs of server CPU per update and scheduled p99 below 500 µs in the same trial.

| Offer k/s | Stack | Driver | Verified k/s | Client cores | Server cores | Client µs | Server µs | Client system µs | Server system µs | From encode p99 µs | Scheduled p99 µs | Late ≥500 µs % | Passes |
|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 120 | rill | direct | 119.995 | 1.98 | 1.02 | 16.54 | 8.48 | 8.01 | 7.69 | 140 | 513 | 1.03 | — |
| 120 | rill | staged | 119.995 | 1.98 | 1.00 | 16.50 | 8.31 | 7.84 | 7.58 | 164 | 363 | 0.66 | — |
| 120 | rill | send | 119.995 | 1.97 | 0.95 | 16.44 | 7.94 | 6.39 | 7.29 | 142 | 335 | 0.72 | — |
| 120 | rill | duplex | 119.995 | 1.96 | 0.97 | 16.37 | 8.08 | 6.90 | 7.35 | 147 | 465 | 0.95 | — |
| 315 | rill | direct | 238.399 | 1.84 | 1.58 | 7.75 | 6.63 | 7.12 | 6.03 | 117 | 1287200 | 99.99 | 0/3 |
| 315 | rill | staged | 230.423 | 1.70 | 1.55 | 7.39 | 6.70 | 6.81 | 6.06 | 158 | 1445700 | 100.00 | 0/3 |
| 315 | rill | send | 235.059 | 1.61 | 1.55 | 6.87 | 6.60 | 6.35 | 6.01 | 159 | 1356500 | 99.99 | 0/3 |
| 315 | rill | duplex | 234.269 | 1.58 | 1.55 | 6.73 | 6.56 | 6.26 | 5.99 | 160 | 1341200 | 99.99 | 0/3 |
| 315 | cpp | direct | 241.663 | 1.88 | 1.54 | 7.86 | 6.40 | 7.23 | 6.04 | 122 | 1232800 | 100.00 | 0/3 |
| 315 | cpp | staged | 244.250 | 1.72 | 1.53 | 7.08 | 6.22 | 6.53 | 5.87 | 148 | 1126900 | 99.99 | 0/3 |
| 315 | cpp | send | 242.467 | 1.65 | 1.52 | 6.78 | 6.27 | 6.27 | 5.91 | 153 | 1164600 | 99.99 | 0/3 |
| 315 | cpp | duplex | 239.357 | 1.62 | 1.51 | 6.70 | 6.27 | 6.24 | 5.94 | 153 | 1246200 | 99.99 | 0/3 |
| 315 | tokio | direct | 193.679 | 1.42 | 1.58 | 7.23 | 8.10 | 6.64 | 6.86 | 106 | 2437900 | 100.00 | 0/3 |
| 315 | tokio | staged | 186.470 | 1.37 | 1.55 | 7.48 | 8.32 | 6.83 | 7.07 | 189 | 2713500 | 99.99 | 0/3 |
| 315 | tokio | send | 186.506 | 1.31 | 1.54 | 7.02 | 8.23 | 6.49 | 7.01 | 188 | 2735400 | 99.99 | 0/3 |
| 315 | tokio | duplex | 193.615 | 1.34 | 1.53 | 6.92 | 7.89 | 6.45 | 6.73 | 181 | 2488100 | 99.99 | 0/3 |
| 360 | rill | direct | 234.203 | 1.70 | 1.58 | 7.19 | 6.67 | 6.59 | 6.06 | 108 | 2087200 | 100.00 | 0/3 |
| 360 | rill | staged | 229.639 | 1.68 | 1.54 | 7.29 | 6.66 | 6.74 | 6.06 | 158 | 2210400 | 100.00 | 0/3 |
| 360 | rill | send | 231.726 | 1.61 | 1.55 | 6.86 | 6.67 | 6.33 | 6.10 | 161 | 2168800 | 100.00 | 0/3 |
| 360 | rill | duplex | 232.792 | 1.59 | 1.53 | 6.85 | 6.53 | 6.42 | 5.97 | 161 | 2194200 | 99.99 | 0/3 |

## Sender counters

Per-update CPU from the two sender thread clocks. Enter counts exclude traced runs. A hit is one complete 18-byte response returned directly by the speculative receive. Misses and partial reads require synchronous follow-up.

| Offer k/s | Stack | Driver | Sender µs | Verified range k/s | Least / most % | Groups | Enters / 1K | Write fallbacks | Hits % | Partial | Misses % |
|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 120 | rill | direct | 16.48 | 119.99–120.00 | 98.3 | — | 0.00 | 0 | — | — | — |
| 120 | rill | staged | 16.45 | 119.99–120.00 | 98.3 | 30030 | 0.00 | 0 | — | — | — |
| 120 | rill | send | 16.39 | 119.99–119.99 | 98.3 | 30030 | 62.56 | 0 | — | — | — |
| 120 | rill | duplex | 16.32 | 119.93–119.99 | 98.3 | 30030 | 62.56 | 0 | 94.10 | 0 | 5.90 |
| 315 | rill | direct | 7.73 | 237.76–247.21 | 98.7 | — | 0.00 | 0 | — | — | — |
| 315 | rill | staged | 7.37 | 229.08–235.09 | 99.4 | 78827 | 0.00 | 0 | — | — | — |
| 315 | rill | send | 6.85 | 230.23–237.61 | 98.7 | 78827 | 62.56 | 0 | — | — | — |
| 315 | rill | duplex | 6.71 | 233.35–237.84 | 99.0 | 78827 | 62.56 | 0 | 69.92 | 0 | 30.08 |
| 315 | cpp | direct | 7.84 | 239.59–246.20 | 98.7 | — | 0.00 | 0 | — | — | — |
| 315 | cpp | staged | 7.06 | 239.79–246.31 | 99.4 | 78827 | 0.00 | 0 | — | — | — |
| 315 | cpp | send | 6.76 | 239.47–243.38 | 99.0 | 78827 | 62.56 | 0 | — | — | — |
| 315 | cpp | duplex | 6.68 | 238.77–243.89 | 99.4 | 78827 | 62.56 | 0 | 72.78 | 0 | 27.22 |
| 315 | tokio | direct | 7.21 | 187.67–195.37 | 99.4 | — | 0.00 | 0 | — | — | — |
| 315 | tokio | staged | 7.46 | 182.73–187.84 | 99.4 | 78827 | 0.00 | 0 | — | — | — |
| 315 | tokio | send | 7.00 | 185.70–187.47 | 99.4 | 78827 | 62.56 | 0 | — | — | — |
| 315 | tokio | duplex | 6.90 | 186.17–195.51 | 98.7 | 78827 | 62.56 | 0 | 42.08 | 0 | 57.92 |
| 360 | rill | direct | 7.17 | 234.18–238.71 | 98.9 | — | 0.00 | 0 | — | — | — |
| 360 | rill | staged | 7.27 | 221.98–232.11 | 99.4 | 90088 | 0.00 | 0 | — | — | — |
| 360 | rill | send | 6.84 | 226.80–239.14 | 99.4 | 90088 | 62.56 | 0 | — | — | — |
| 360 | rill | duplex | 6.83 | 225.39–236.70 | 99.2 | 90088 | 62.56 | 0 | 70.60 | 0 | 29.40 |

## Traced controls

Whole-client strace counts including setup, warm-up, primer and teardown. Each run separately checked 80,012 scheduled updates over 1,023 active sockets and one expiration. Do not use the tracer timings to compare throughput.

| Driver | sendto | recvfrom | io_uring_setup | io_uring_enter |
|---|---:|---:|---:|---:|
| direct | 109539 | 109540 | 0 | 0 |
| staged | 109238 | 109239 | 0 | 0 |
| send | 4095 | 125003 | 2 | 17284 |
| duplex | 4095 | 39206 | 2 | 20970 |
