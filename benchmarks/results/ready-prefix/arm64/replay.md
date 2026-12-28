# Owner dispatch replay

Median ns per turn for the same shuffled stream of 4,096 slots. Each process warms once, then measures five blocks of 1,048,576 turns per batch size. Each row uses the six process medians per implementation. Savings are paired within rounds. No networking or protocol service time is included.

| Build | Batch | Linked ns | Prefix ns | Saved ns | Prefix faster |
|---|---:|---:|---:|---:|---:|
| JIT | 1 | 40.29 | 35.26 | 5.10 | 6/6 |
| JIT | 2 | 37.28 | 30.34 | 6.90 | 6/6 |
| JIT | 4 | 35.81 | 29.26 | 6.56 | 6/6 |
| JIT | 8 | 36.96 | 27.58 | 9.40 | 6/6 |
| JIT | 16 | 35.70 | 26.87 | 8.82 | 6/6 |
| JIT | 64 | 34.86 | 26.22 | 8.62 | 6/6 |
| Native AOT | 1 | 37.38 | 34.05 | 3.30 | 6/6 |
| Native AOT | 2 | 34.33 | 29.63 | 4.75 | 6/6 |
| Native AOT | 4 | 33.12 | 28.69 | 4.41 | 6/6 |
| Native AOT | 8 | 34.18 | 27.02 | 7.23 | 6/6 |
| Native AOT | 16 | 33.07 | 26.16 | 6.93 | 6/6 |
| Native AOT | 64 | 32.32 | 25.49 | 6.83 | 6/6 |
