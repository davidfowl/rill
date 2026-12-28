# How much extra work can the client absorb?

Each row is the median of three trials at 315K arrivals/s. Park claims a group before sleeping. Due races for a group once its last arrival is due. After losing, it reserves the next group and waits for its deadline. Reservations count these fallbacks per trial. Loaded trials add at least 1 µs of measured client thread CPU per active update before dispatch. The work column includes clock overhead and overshoot.

Rates count replies verified by four seconds. Times are µs per update through drain. A pass requires over 300K/s, server CPU below 4.5 µs and scheduled p99 below 500 µs together. Progress compares the least and most updated active sessions.

## Four pinned sender and worker pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| park315 | Rill | 290.356 | 0.000 | 7.63 | 6.09 | 345500 | 228 | 345700 | 345700 | 0 | 97.1% | 0/3 |
| park315 | C++ epoll | 254.004 | 0.000 | 9.61 | 5.94 | 927700 | 248 | 927900 | 927900 | 0 | 98.1% | 0/3 |
| park315 | Tokio | 250.687 | 0.000 | 9.42 | 6.42 | 1009000 | 254 | 1009200 | 1009300 | 0 | 97.8% | 0/3 |
| parkLoaded315 | Rill | 241.032 | 1.026 | 10.37 | 6.12 | 1206600 | 245 | 1206700 | 1206900 | 0 | 98.1% | 0/3 |
| parkLoaded315 | C++ epoll | 247.266 | 1.025 | 10.15 | 5.89 | 1069100 | 240 | 1069300 | 1069400 | 0 | 98.1% | 0/3 |
| parkLoaded315 | Tokio | 229.667 | 1.025 | 10.78 | 6.49 | 1469700 | 259 | 1469900 | 1470000 | 0 | 97.1% | 0/3 |
| due315 | Rill | 278.516 | 0.000 | 8.39 | 5.90 | 516500 | 228 | 516700 | 516700 | 148 | 97.4% | 0/3 |
| due315 | C++ epoll | 274.760 | 0.000 | 8.66 | 5.75 | 570000 | 235 | 570200 | 570200 | 121 | 97.8% | 0/3 |
| due315 | Tokio | 266.435 | 0.000 | 8.73 | 6.15 | 711100 | 241 | 711300 | 711300 | 116 | 97.7% | 0/3 |
| dueLoaded315 | Rill | 238.348 | 1.025 | 10.41 | 6.21 | 1261900 | 250 | 1262100 | 1262200 | 122 | 98.4% | 0/3 |
| dueLoaded315 | C++ epoll | 236.864 | 1.026 | 10.88 | 6.00 | 1299300 | 247 | 1299400 | 1299500 | 133 | 98.1% | 0/3 |
| dueLoaded315 | Tokio | 228.053 | 1.026 | 10.89 | 6.46 | 1484700 | 260 | 1484900 | 1485000 | 146 | 96.8% | 0/3 |

## Two senders and two workers on disjoint CPU pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| separatePark315 | Rill | 186.821 | 0.000 | 9.44 | 8.07 | 2658700 | 154 | 2658800 | 2658900 | 0 | 98.7% | 0/3 |
| separatePark315 | C++ epoll | 196.000 | 0.000 | 9.66 | 7.55 | 2370900 | 150 | 2371000 | 2371100 | 0 | 98.7% | 0/3 |
| separatePark315 | Tokio | 158.845 | 0.000 | 9.53 | 9.75 | 3865700 | 142 | 3865800 | 3866000 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | Rill | 167.232 | 1.022 | 11.12 | 8.03 | 3318000 | 155 | 3318000 | 3318100 | 0 | 99.0% | 0/3 |
| separateParkLoaded315 | C++ epoll | 171.297 | 1.023 | 11.05 | 7.78 | 3279600 | 155 | 3279700 | 3279800 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | Tokio | 145.749 | 1.023 | 11.21 | 9.85 | 4591300 | 148 | 4591400 | 4591500 | 0 | 99.4% | 0/3 |
| separateDue315 | Rill | 188.420 | 0.000 | 9.40 | 8.09 | 2605000 | 149 | 2605100 | 2605100 | 56 | 98.1% | 0/3 |
| separateDue315 | C++ epoll | 191.601 | 0.000 | 9.79 | 7.70 | 2492100 | 153 | 2492200 | 2492700 | 58 | 98.7% | 0/3 |
| separateDue315 | Tokio | 155.716 | 0.000 | 10.08 | 9.90 | 3966100 | 149 | 3966200 | 3969800 | 254 | 99.4% | 0/3 |
| separateDueLoaded315 | Rill | 174.362 | 1.022 | 10.73 | 7.80 | 3133800 | 150 | 3133900 | 3134100 | 57 | 99.0% | 0/3 |
| separateDueLoaded315 | C++ epoll | 169.262 | 1.022 | 11.22 | 7.63 | 3361400 | 158 | 3361500 | 3361600 | 74 | 99.4% | 0/3 |
| separateDueLoaded315 | Tokio | 146.353 | 1.022 | 10.58 | 9.53 | 4389000 | 142 | 4389100 | 4389100 | 275 | 99.4% | 0/3 |
