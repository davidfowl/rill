# Which group was running at the 500 µs deadline?

These are instrumented trials after the [separate blind control](summary.md). The server executable and CPU masks are unchanged. Both senders must finish verifying a group before claiming another. The five categories are disjoint. Each uses the original scheduled arrival, including work that finished after cutoff.

| Run | Offered/s | Verified/s | Scheduled p99 µs | Late by previous start | During previous group | Between groups | During current sends | After own dispatch | Total late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 150000 | 149993.5 | 28611 | 98778 | 2650 | 21 | 1312 | 1794 | 104555 |
| 2 | 315000 | 164543.25 | 3664400 | 1259902 | 34 | 16 | 9 | 7 | 1259968 |
| 3 | 315000 | 168343.25 | 3413700 | 1259920 | 26 | 16 | 7 | 15 | 1259984 |
| 4 | 150000 | 149993.5 | 55030 | 227660 | 6488 | 23 | 2320 | 3203 | 239694 |
| 5 | 150000 | 149993 | 21816 | 222033 | 13025 | 30 | 4078 | 6351 | 245517 |
| 6 | 315000 | 168626.5 | 3419200 | 1259896 | 40 | 0 | 5 | 15 | 1259956 |

Each group spans its first dispatch through its final checked reply. Group wall time divides the sum of these intervals by the elapsed time of both lanes. It includes waiting and descheduling. Client cores measure actual process CPU.

| Run | Groups | Group wall time | Client cores | Server CPU µs/update | Dispatch to reply p99 µs | Dispatch delay p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 37537 | 86.98% | 1.89 | 10.183 | 168 | 28504 |
| 2 | 78827 | 99.89% | 1.79 | 9.714 | 186 | 3664300 |
| 3 | 78827 | 99.89% | 1.80 | 9.571 | 160 | 3413600 |
| 4 | 37537 | 90.70% | 1.81 | 10.050 | 222 | 54923 |
| 5 | 37537 | 90.70% | 1.81 | 10.000 | 213 | 21713 |
| 6 | 78827 | 99.89% | 1.79 | 9.579 | 158 | 3419100 |
