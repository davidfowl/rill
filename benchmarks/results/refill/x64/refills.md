# Which group was running at the 500 µs deadline?

These are instrumented trials after the [separate blind control](summary.md). The server executable and CPU masks are unchanged. Both senders must finish verifying a group before claiming another. The five categories are disjoint. Each uses the original scheduled arrival, including work that finished after cutoff.

| Run | Offered/s | Verified/s | Scheduled p99 µs | Late by previous start | During previous group | Between groups | During current sends | After own dispatch | Total late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 150000 | 149993.75 | 5565 | 46762 | 4211 | 2 | 1580 | 2414 | 54969 |
| 2 | 315000 | 191940.25 | 2461400 | 1259877 | 43 | 0 | 7 | 18 | 1259945 |
| 3 | 315000 | 192863.5 | 2510200 | 1259856 | 32 | 0 | 15 | 17 | 1259920 |
| 4 | 150000 | 149993.25 | 13721 | 58132 | 3189 | 2 | 1235 | 1808 | 64366 |
| 5 | 150000 | 149993.5 | 3766 | 29115 | 2372 | 1 | 945 | 1369 | 33802 |
| 6 | 315000 | 200472 | 2394800 | 1259772 | 98 | 1 | 36 | 31 | 1259938 |

Each group spans its first dispatch through its final checked reply. Group wall time divides the sum of these intervals by the elapsed time of both lanes. It includes waiting and descheduling. Client cores measure actual process CPU.

| Run | Groups | Group wall time | Client cores | Server CPU µs/update | Dispatch to reply p99 µs | Dispatch delay p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 37537 | 79.03% | 1.93 | 8.933 | 160 | 5458 |
| 2 | 78827 | 99.91% | 1.88 | 8.167 | 147 | 2461400 |
| 3 | 78827 | 99.92% | 1.87 | 8.183 | 149 | 2510200 |
| 4 | 37537 | 79.09% | 1.93 | 8.867 | 160 | 13608 |
| 5 | 37537 | 78.14% | 1.94 | 8.917 | 151 | 3659 |
| 6 | 78827 | 99.92% | 1.84 | 8.103 | 150 | 2394700 |
