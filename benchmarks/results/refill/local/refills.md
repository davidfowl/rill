# Which group was running at the 500 µs deadline?

These are instrumented trials after the [separate blind control](summary.md). The server executable and CPU masks are unchanged. Both senders must finish verifying a group before claiming another. The five categories are disjoint. Each uses the original scheduled arrival, including work that finished after cutoff.

| Run | Offered/s | Verified/s | Scheduled p99 µs | Late by previous start | During previous group | Between groups | During current sends | After own dispatch | Total late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 150000 | 149995.75 | 63732 | 111923 | 4497 | 165 | 1920 | 3378 | 121883 |
| 2 | 315000 | 239837.75 | 1181200 | 1259905 | 16 | 17 | 15 | 15 | 1259968 |
| 3 | 315000 | 260225.5 | 976700 | 1259920 | 32 | 13 | 4 | 15 | 1259984 |
| 4 | 150000 | 149993 | 22448 | 60829 | 5816 | 262 | 2590 | 5440 | 74937 |
| 5 | 150000 | 149993.5 | 53478 | 121086 | 7045 | 125 | 2789 | 5482 | 136527 |
| 6 | 315000 | 224672.5 | 1442900 | 1259893 | 27 | 16 | 8 | 8 | 1259952 |

Each group spans its first dispatch through its final checked reply. Group wall time divides the sum of these intervals by the elapsed time of both lanes. It includes waiting and descheduling. Client cores measure actual process CPU.

| Run | Groups | Group wall time | Client cores | Server CPU µs/update | Dispatch to reply p99 µs | Dispatch delay p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 37537 | 69.75% | 1.79 | 6.133 | 273 | 63600 |
| 2 | 78827 | 99.79% | 1.55 | 5.500 | 219 | 1181000 |
| 3 | 78827 | 99.83% | 1.59 | 5.230 | 189 | 976600 |
| 4 | 37537 | 68.30% | 1.80 | 6.217 | 238 | 22304 |
| 5 | 37537 | 76.20% | 1.69 | 6.983 | 259 | 53355 |
| 6 | 78827 | 99.83% | 1.59 | 5.698 | 195 | 1442900 |
