# How much extra work can the client absorb?

Each row is the median of three trials at 315K arrivals/s. Park claims a group before sleeping. Due races for a group once its last arrival is due. After losing, it reserves the next group and waits for its deadline. Reservations count these fallbacks per trial. Loaded trials add at least 1 µs of measured client thread CPU per active update before dispatch. The work column includes clock overhead and overshoot.

Rates count replies verified by four seconds. Times are µs per update through drain. A pass requires over 300K/s, server CPU below 4.5 µs and scheduled p99 below 500 µs together. Progress compares the least and most updated active sessions.

## Four pinned sender and worker pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| park315 | Rill | 314.984 | 0.000 | 5.57 | 3.71 | 907 | 200 | 1064 | 1236 | 0 | 93.7% | 1/3 |
| park315 | C++ epoll | 314.984 | 0.000 | 5.54 | 3.32 | 243 | 185 | 427 | 692 | 0 | 92.8% | 2/3 |
| park315 | Tokio | 314.984 | 0.000 | 5.55 | 3.90 | 491 | 208 | 667 | 728 | 0 | 95.2% | 1/3 |
| parkLoaded315 | Rill | 314.980 | 1.050 | 6.45 | 3.62 | 13016 | 231 | 13155 | 13220 | 0 | 95.5% | 0/3 |
| parkLoaded315 | C++ epoll | 314.981 | 1.048 | 6.58 | 3.44 | 666 | 197 | 825 | 858 | 0 | 97.1% | 1/3 |
| parkLoaded315 | Tokio | 314.984 | 1.053 | 6.62 | 4.19 | 8478 | 217 | 8631 | 8844 | 0 | 97.8% | 0/3 |
| due315 | Rill | 314.984 | 0.000 | 5.87 | 3.73 | 1092 | 215 | 1246 | 1616 | 35238 | 94.9% | 0/3 |
| due315 | C++ epoll | 314.988 | 0.000 | 5.79 | 3.48 | 325 | 193 | 488 | 532 | 36021 | 94.3% | 2/3 |
| due315 | Tokio | 314.988 | 0.000 | 5.65 | 4.11 | 686 | 205 | 880 | 1020 | 36314 | 94.3% | 1/3 |
| dueLoaded315 | Rill | 314.984 | 1.048 | 6.41 | 3.48 | 1853 | 199 | 2027 | 2107 | 34113 | 94.0% | 0/3 |
| dueLoaded315 | C++ epoll | 314.988 | 1.055 | 6.90 | 3.63 | 3017 | 207 | 3174 | 3447 | 27664 | 94.6% | 0/3 |
| dueLoaded315 | Tokio | 314.984 | 1.050 | 6.65 | 4.08 | 4964 | 218 | 5098 | 5461 | 24951 | 95.3% | 0/3 |

## Two senders and two workers on disjoint CPU pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| separatePark315 | Rill | 221.251 | 0.000 | 6.89 | 6.15 | 1598100 | 223 | 1598200 | 1598700 | 0 | 99.4% | 0/3 |
| separatePark315 | C++ epoll | 252.587 | 0.000 | 6.28 | 4.99 | 885500 | 193 | 885500 | 885600 | 0 | 98.7% | 0/3 |
| separatePark315 | Tokio | 211.433 | 0.000 | 5.68 | 7.27 | 1752000 | 182 | 1752100 | 1752400 | 0 | 97.4% | 0/3 |
| separateParkLoaded315 | Rill | 201.399 | 1.059 | 8.35 | 5.62 | 2315700 | 206 | 2315900 | 2342200 | 0 | 98.4% | 0/3 |
| separateParkLoaded315 | C++ epoll | 210.922 | 1.057 | 8.11 | 5.51 | 2032300 | 202 | 2032400 | 2033300 | 0 | 97.4% | 0/3 |
| separateParkLoaded315 | Tokio | 185.018 | 1.058 | 7.20 | 7.52 | 2556400 | 187 | 2556500 | 2556500 | 0 | 98.7% | 0/3 |
| separateDue315 | Rill | 210.350 | 0.000 | 6.69 | 6.35 | 1766500 | 198 | 1766600 | 1767500 | 20 | 97.4% | 0/3 |
| separateDue315 | C++ epoll | 231.679 | 0.000 | 6.36 | 6.05 | 1372600 | 196 | 1372800 | 1373400 | 26 | 98.1% | 0/3 |
| separateDue315 | Tokio | 229.268 | 0.000 | 5.92 | 7.41 | 1830500 | 193 | 1830600 | 1830700 | 144 | 98.1% | 0/3 |
| separateDueLoaded315 | Rill | 198.843 | 1.057 | 8.04 | 6.24 | 2300400 | 200 | 2300500 | 2300600 | 26 | 96.2% | 0/3 |
| separateDueLoaded315 | C++ epoll | 214.550 | 1.060 | 7.65 | 5.78 | 1976600 | 190 | 1976600 | 1977200 | 28 | 98.1% | 0/3 |
| separateDueLoaded315 | Tokio | 187.876 | 1.053 | 7.06 | 7.63 | 2572800 | 186 | 2572800 | 2573300 | 129 | 99.4% | 0/3 |
