# How much extra work can the client absorb?

Each row is the median of three trials at 315K arrivals/s. Park claims a group before sleeping. Due races for a group once its last arrival is due. After losing, it competes again. This experimental version can starve a sender. Loaded trials add at least 1 µs of measured client thread CPU per active update before dispatch. The work column includes clock overhead and overshoot.

Rates count replies verified by four seconds. Times are µs per update through drain. A pass requires over 300K/s, server CPU below 4.5 µs and scheduled p99 below 500 µs together. Progress compares the least and most updated active sessions.

## Four pinned sender and worker pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| park315 | Rill | 265.593 | 0.000 | 8.96 | 6.04 | 740200 | 238 | 740300 | 740500 | 0 | 98.4% | 0/3 |
| park315 | C++ epoll | 293.260 | 0.000 | 8.04 | 5.57 | 302800 | 217 | 302900 | 303500 | 0 | 97.1% | 0/3 |
| park315 | Tokio | 263.887 | 0.000 | 8.84 | 6.21 | 754900 | 240 | 755000 | 755500 | 0 | 98.4% | 0/3 |
| parkLoaded315 | Rill | 248.125 | 1.024 | 9.93 | 5.99 | 1062600 | 238 | 1062700 | 1062800 | 0 | 99.0% | 0/3 |
| parkLoaded315 | C++ epoll | 247.554 | 1.025 | 10.17 | 5.87 | 1067500 | 238 | 1067700 | 1067900 | 0 | 97.7% | 0/3 |
| parkLoaded315 | Tokio | 241.624 | 1.025 | 10.20 | 6.34 | 1199800 | 244 | 1200000 | 1200100 | 0 | 97.8% | 0/3 |
| due315 | Rill | 264.565 | 0.000 | 8.96 | 6.02 | 752400 | 239 | 752500 | 752600 | 0 | 98.4% | 0/3 |
| due315 | C++ epoll | 271.675 | 0.000 | 8.81 | 5.83 | 639800 | 234 | 640000 | 640100 | 0 | 98.4% | 0/3 |
| due315 | Tokio | 260.718 | 0.000 | 9.04 | 6.33 | 867700 | 249 | 867900 | 868200 | 0 | 96.2% | 0/3 |
| dueLoaded315 | Rill | 254.587 | 1.025 | 9.65 | 5.87 | 945000 | 231 | 945200 | 945300 | 0 | 98.4% | 0/3 |
| dueLoaded315 | C++ epoll | 251.670 | 1.024 | 9.77 | 5.77 | 987700 | 242 | 987900 | 988300 | 0 | 98.4% | 0/3 |
| dueLoaded315 | Tokio | 263.518 | 1.024 | 8.69 | 6.18 | 758600 | 225 | 758800 | 758800 | 0 | 97.7% | 0/3 |

## Two senders and two workers on disjoint CPU pairs

| Mode | Server | Verified k/s | Work | Client CPU | Server CPU | Dispatch p99 | Send p99 | Scheduled p99 | Worst lane p99 | Reservations | Progress | Passes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| separatePark315 | Rill | 204.188 | 0.000 | 9.33 | 7.29 | 2162200 | 142 | 2162200 | 2162400 | 0 | 99.4% | 0/3 |
| separatePark315 | C++ epoll | 224.589 | 0.000 | 8.40 | 6.60 | 1532500 | 135 | 1532500 | 1532600 | 0 | 99.4% | 0/3 |
| separatePark315 | Tokio | 177.794 | 0.000 | 9.19 | 8.76 | 3069100 | 136 | 3069200 | 3069200 | 0 | 99.0% | 0/3 |
| separateParkLoaded315 | Rill | 180.326 | 1.023 | 10.48 | 7.56 | 2929800 | 144 | 2929900 | 2929900 | 0 | 99.0% | 0/3 |
| separateParkLoaded315 | C++ epoll | 182.322 | 1.023 | 10.51 | 7.17 | 2838200 | 146 | 2838300 | 2838400 | 0 | 99.4% | 0/3 |
| separateParkLoaded315 | Tokio | 159.001 | 1.023 | 10.27 | 8.96 | 3875600 | 134 | 3875700 | 3875800 | 0 | 99.4% | 0/3 |
| separateDue315 | Rill | 205.167 | 0.000 | 9.16 | 7.23 | 2079500 | 140 | 2079600 | 2079700 | 0 | 98.7% | 0/3 |
| separateDue315 | C++ epoll | 206.642 | 0.000 | 9.11 | 7.06 | 2016300 | 144 | 2016400 | 2016600 | 0 | 98.1% | 0/3 |
| separateDue315 | Tokio | 169.734 | 0.000 | 9.07 | 9.14 | 3344400 | 132 | 3344500 | 3344700 | 0 | 98.7% | 0/3 |
| separateDueLoaded315 | Rill | 186.973 | 1.022 | 9.62 | 7.27 | 2627900 | 133 | 2627900 | 2628000 | 0 | 99.4% | 0/3 |
| separateDueLoaded315 | C++ epoll | 190.231 | 1.022 | 10.49 | 7.03 | 2791100 | 146 | 2791200 | 2791200 | 0 | 99.0% | 0/3 |
| separateDueLoaded315 | Tokio | 157.390 | 1.023 | 10.54 | 9.05 | 3955600 | 139 | 3955700 | 3955800 | 0 | 99.4% | 0/3 |
