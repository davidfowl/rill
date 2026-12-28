# Which group was running at the 500 µs deadline?

These are instrumented trials after the [separate blind control](summary.md). The server executable and CPU masks are unchanged. Both senders must finish verifying a group before claiming another. The five categories are disjoint. Each uses the original scheduled arrival, including work that finished after cutoff.

| Run | Offered/s | Verified/s | Scheduled p99 µs | Late by previous start | During previous group | Between groups | During current sends | After own dispatch | Total late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 150000 | 148974.5 | 69055 | 422977 | 11097 | 53 | 3923 | 6102 | 444152 |
| 2 | 315000 | 133042 | 5194300 | 1259952 | 16 | 16 | 0 | 16 | 1260000 |
| 3 | 315000 | 142137 | 4659100 | 1259952 | 16 | 16 | 0 | 16 | 1260000 |
| 4 | 150000 | 149993.25 | 29495 | 234381 | 13423 | 67 | 4088 | 8265 | 260224 |
| 5 | 150000 | 149993.25 | 55869 | 434783 | 11792 | 38 | 3965 | 6870 | 457448 |
| 6 | 315000 | 165274.25 | 3340100 | 1259936 | 16 | 16 | 10 | 6 | 1259984 |

Each group spans its first dispatch through its final checked reply. Group wall time divides the sum of these intervals by the elapsed time of both lanes. It includes waiting and descheduling. Client cores measure actual process CPU.

| Run | Groups | Group wall time | Client cores | Server CPU µs/update | Dispatch to reply p99 µs | Dispatch delay p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 37537 | 96.27% | 1.71 | 9.183 | 307 | 68947 |
| 2 | 78827 | 99.76% | 1.56 | 10.310 | 394 | 5194300 |
| 3 | 78827 | 99.75% | 1.58 | 9.738 | 370 | 4659000 |
| 4 | 37537 | 89.05% | 1.73 | 8.283 | 288 | 29374 |
| 5 | 37537 | 96.31% | 1.60 | 8.817 | 360 | 55776 |
| 6 | 78827 | 99.77% | 1.62 | 8.143 | 322 | 3340000 |
