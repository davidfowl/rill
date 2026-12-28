# Owner dispatch replay

Median ns per turn for the same shuffled stream of 4,096 slots. Each process warms once, then measures five blocks of 1,048,576 turns per batch size. Each row uses the six process medians per implementation. Savings are paired within rounds. No networking or protocol service time is included.

| Build | Batch | Linked ns | Prefix ns | Saved ns | Prefix faster |
|---|---:|---:|---:|---:|---:|
| JIT | 1 | 43.42 | 37.40 | 6.01 | 6/6 |
| JIT | 2 | 40.32 | 32.35 | 8.03 | 6/6 |
| JIT | 4 | 38.19 | 30.58 | 7.65 | 6/6 |
| JIT | 8 | 39.12 | 29.39 | 9.79 | 6/6 |
| JIT | 16 | 37.42 | 27.50 | 10.07 | 6/6 |
| JIT | 64 | 36.52 | 26.11 | 10.42 | 6/6 |
| Native AOT | 1 | 39.52 | 35.94 | 3.63 | 6/6 |
| Native AOT | 2 | 36.38 | 30.84 | 5.54 | 6/6 |
| Native AOT | 4 | 35.16 | 28.23 | 6.68 | 6/6 |
| Native AOT | 8 | 33.21 | 26.65 | 6.40 | 6/6 |
| Native AOT | 16 | 33.04 | 25.27 | 7.81 | 6/6 |
| Native AOT | 64 | 31.33 | 24.10 | 7.22 | 6/6 |
