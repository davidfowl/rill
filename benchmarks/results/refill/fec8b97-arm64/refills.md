# Which group was running at the 500 µs deadline?

These are instrumented trials after the [separate blind control](summary.md). The server executable and CPU masks are unchanged. Both senders must finish verifying a group before claiming another. The five categories are disjoint. Each uses the original scheduled arrival, including work that finished after cutoff.

| Run | Offered/s | Verified/s | Scheduled p99 µs | Late by previous start | During previous group | Between groups | During current sends | After own dispatch | Total late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 150000 | 149993.5 | 2141 | 17010 | 3475 | 6 | 846 | 1681 | 23018 |
| 2 | 315000 | 221359.75 | 1647300 | 1259880 | 47 | 17 | 8 | 16 | 1259968 |
| 3 | 315000 | 224456.5 | 1615700 | 1259805 | 41 | 0 | 30 | 44 | 1259920 |
| 4 | 150000 | 149993.25 | 4771 | 90293 | 7128 | 13 | 1857 | 3773 | 103064 |
| 5 | 150000 | 149993.25 | 8577 | 29358 | 3207 | 26 | 947 | 1546 | 35084 |
| 6 | 315000 | 217675.25 | 1784000 | 1259760 | 92 | 1 | 37 | 46 | 1259936 |

Each group spans its first dispatch through its final checked reply. Group wall time divides the sum of these intervals by the elapsed time of both lanes. It includes waiting and descheduling. Client cores measure actual process CPU.

| Run | Groups | Group wall time | Client cores | Server CPU µs/update | Dispatch to reply p99 µs | Dispatch delay p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 37537 | 65.15% | 1.94 | 8.183 | 141 | 2005 |
| 2 | 78827 | 99.75% | 1.82 | 7.040 | 125 | 1647300 |
| 3 | 78827 | 99.75% | 1.82 | 6.960 | 124 | 1615600 |
| 4 | 37537 | 74.31% | 1.84 | 7.967 | 173 | 4662 |
| 5 | 37537 | 72.25% | 1.93 | 8.200 | 146 | 8466 |
| 6 | 78827 | 99.76% | 1.62 | 7.230 | 120 | 1783900 |
