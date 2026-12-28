# Owner dispatch replay

Median ns per turn for the same shuffled stream of 4,096 slots. Each process warms once, then measures five blocks of 1,048,576 turns per batch size. Each row uses the six process medians per implementation. Savings are paired within rounds. No networking or protocol service time is included.

| Build | Batch | Linked ns | Prefix ns | Saved ns | Prefix faster |
|---|---:|---:|---:|---:|---:|
| JIT | 1 | 34.92 | 30.30 | 4.32 | 6/6 |
| JIT | 2 | 32.49 | 26.51 | 6.24 | 6/6 |
| JIT | 4 | 30.60 | 24.39 | 6.15 | 6/6 |
| JIT | 8 | 30.06 | 23.02 | 7.36 | 6/6 |
| JIT | 16 | 30.36 | 22.44 | 8.09 | 6/6 |
| JIT | 64 | 28.85 | 22.19 | 6.24 | 6/6 |
| Native AOT | 1 | 31.03 | 27.28 | 4.11 | 6/6 |
| Native AOT | 2 | 29.29 | 24.06 | 4.96 | 6/6 |
| Native AOT | 4 | 27.44 | 22.26 | 5.25 | 6/6 |
| Native AOT | 8 | 28.10 | 20.88 | 7.03 | 6/6 |
| Native AOT | 16 | 27.32 | 20.31 | 7.14 | 6/6 |
| Native AOT | 64 | 27.71 | 20.13 | 6.89 | 6/6 |
