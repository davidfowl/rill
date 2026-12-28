# Which group was running at the 500 µs deadline?

These are instrumented trials after the [separate blind control](summary.md). The server executable and CPU masks are unchanged. Both senders must finish verifying a group before claiming another. The five categories are disjoint. Each uses the original scheduled arrival, including work that finished after cutoff.

| Run | Offered/s | Verified/s | Scheduled p99 µs | Late by previous start | During previous group | Between groups | During current sends | After own dispatch | Total late |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 150000 | 149996 | 187 | 1024 | 464 | 65 | 121 | 541 | 2215 |
| 2 | 315000 | 314964.25 | 2538 | 49500 | 5831 | 19 | 2135 | 2632 | 60117 |
| 3 | 315000 | 314992 | 3363 | 48563 | 4102 | 11 | 1602 | 2630 | 56908 |
| 4 | 150000 | 149993.25 | 192 | 194 | 243 | 38 | 86 | 326 | 887 |
| 5 | 150000 | 149993.25 | 192 | 93 | 131 | 80 | 86 | 251 | 641 |
| 6 | 315000 | 314992.25 | 7934 | 85350 | 6200 | 17 | 2681 | 3839 | 98087 |

Each group spans its first dispatch through its final checked reply. Group wall time divides the sum of these intervals by the elapsed time of both lanes. It includes waiting and descheduling. Client cores measure actual process CPU.

| Run | Groups | Group wall time | Client cores | Server CPU µs/update | Dispatch to reply p99 µs | Dispatch delay p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 37537 | 39.82% | 1.99 | 5.050 | 83 | 100 |
| 2 | 78827 | 80.56% | 1.85 | 4.722 | 69 | 2493 |
| 3 | 78827 | 80.18% | 1.85 | 4.722 | 68 | 3320 |
| 4 | 37537 | 45.03% | 1.99 | 5.417 | 90 | 102 |
| 5 | 37537 | 45.19% | 2.00 | 5.417 | 91 | 101 |
| 6 | 78827 | 83.83% | 1.84 | 4.770 | 72 | 7888 |
