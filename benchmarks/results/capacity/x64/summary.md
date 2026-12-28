# How much extra work can the client absorb?

Each row is the median of three trials at 315K arrivals/s. Park claims a group before sleeping. Due races for a group once its last arrival is due. After losing, it reserves the next group and waits for its deadline. Reservations count these fallbacks per trial. Loaded trials add at least 1 µs of measured client thread CPU per active update before dispatch. The work column includes clock overhead and overshoot.

Rates count replies verified by four seconds. Times are µs per update through drain. A pass requires over 300K/s, server CPU below 4.5 µs and scheduled p99 below 500 µs together. Progress compares the least and most updated active sessions.

## Four pinned sender and worker pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| park315 | Rill | 226.399 | 0.000 | 9.49 | 8.14 | 1547900 | 279 | 1548100 | 1548300 | 0 | 98.4% | 0/3 |
| park315 | C++ epoll | 230.595 | 0.000 | 9.47 | 7.79 | 1442000 | 269 | 1442200 | 1442300 | 0 | 98.4% | 0/3 |
| park315 | Tokio | 217.383 | 0.000 | 9.67 | 8.73 | 1799500 | 289 | 1799700 | 1800300 | 0 | 98.4% | 0/3 |
| parkLoaded315 | Rill | 211.297 | 1.038 | 10.69 | 8.15 | 1929300 | 281 | 1929600 | 1929900 | 0 | 98.7% | 0/3 |
| parkLoaded315 | C++ epoll | 213.279 | 1.032 | 10.75 | 7.83 | 1871300 | 274 | 1871500 | 1871600 | 0 | 98.7% | 0/3 |
| parkLoaded315 | Tokio | 203.910 | 1.034 | 10.86 | 8.76 | 2176200 | 289 | 2176400 | 2176500 | 0 | 98.7% | 0/3 |
| due315 | Rill | 226.966 | 0.000 | 9.39 | 8.12 | 1523200 | 278 | 1523400 | 1523500 | 10192 | 98.1% | 0/3 |
| due315 | C++ epoll | 231.338 | 0.000 | 9.40 | 7.80 | 1433400 | 270 | 1433600 | 1433700 | 15000 | 98.1% | 0/3 |
| due315 | Tokio | 218.906 | 0.000 | 9.44 | 8.63 | 1696000 | 286 | 1696200 | 1696400 | 7062 | 98.4% | 0/3 |
| dueLoaded315 | Rill | 211.589 | 1.035 | 10.71 | 8.13 | 1945000 | 280 | 1945200 | 1945300 | 8257 | 98.4% | 0/3 |
| dueLoaded315 | C++ epoll | 214.626 | 1.031 | 10.72 | 7.83 | 1839900 | 271 | 1840000 | 1840200 | 12728 | 99.0% | 0/3 |
| dueLoaded315 | Tokio | 204.538 | 1.033 | 10.78 | 8.68 | 2131300 | 289 | 2131500 | 2131600 | 5399 | 98.7% | 0/3 |

## Two senders and two workers on disjoint CPU pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| separatePark315 | Rill | 169.871 | 0.000 | 10.65 | 9.52 | 3342800 | 155 | 3342800 | 3342900 | 0 | 99.4% | 0/3 |
| separatePark315 | C++ epoll | 172.731 | 0.000 | 10.61 | 9.15 | 3164200 | 157 | 3164300 | 3164300 | 0 | 99.4% | 0/3 |
| separatePark315 | Tokio | 157.266 | 0.000 | 10.47 | 10.86 | 3960200 | 150 | 3960300 | 3960400 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | Rill | 155.048 | 1.037 | 11.70 | 9.52 | 4021300 | 158 | 4021300 | 4021400 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | C++ epoll | 160.119 | 1.035 | 11.75 | 9.18 | 3876900 | 157 | 3877000 | 3877000 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | Tokio | 144.177 | 1.036 | 11.49 | 10.82 | 4633200 | 151 | 4633300 | 4633300 | 0 | 99.4% | 0/3 |
| separateDue315 | Rill | 170.629 | 0.000 | 10.58 | 9.50 | 3328800 | 157 | 3328900 | 3328900 | 515 | 99.4% | 0/3 |
| separateDue315 | C++ epoll | 174.152 | 0.000 | 10.56 | 9.12 | 3159800 | 156 | 3159900 | 3160000 | 572 | 99.4% | 0/3 |
| separateDue315 | Tokio | 157.484 | 0.000 | 10.37 | 10.85 | 3946300 | 149 | 3946300 | 3946400 | 680 | 99.4% | 0/3 |
| separateDueLoaded315 | Rill | 156.351 | 1.035 | 11.65 | 9.51 | 3977600 | 156 | 3977700 | 3977700 | 542 | 99.4% | 0/3 |
| separateDueLoaded315 | C++ epoll | 159.820 | 1.034 | 11.65 | 9.14 | 3840700 | 158 | 3840800 | 3840800 | 573 | 99.4% | 0/3 |
| separateDueLoaded315 | Tokio | 144.519 | 1.031 | 11.51 | 10.87 | 4665400 | 150 | 4665400 | 4665500 | 766 | 99.4% | 0/3 |
