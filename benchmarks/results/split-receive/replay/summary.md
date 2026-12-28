# Input storage replay

Median nanoseconds per visit across 12 fresh processes per build and runtime. All 144 measured intervals passed the checksum and reported zero bytes allocated on the executing thread. Each visit touches one of 4,096 shuffled slots. This isolates buffer handling without sockets, parsing, replies or timers.

| Runtime | Input | Control ns | Borrow ns | Borrow lower /12 |
|---|---|---:|---:|---:|
| jit | Whole | 10.99 | 6.42 | 12 |
| jit | Split | 14.55 | 14.41 | 7 |
| jit | Compact | 16.81 | 17.08 | 3 |
| aot | Whole | 11.57 | 7.98 | 12 |
| aot | Split | 14.87 | 14.94 | 6 |
| aot | Compact | 17.27 | 18.14 | 7 |

[Samples](input.csv) · [Builds](manifest.txt) · [Static calls in the TCP servers](code.txt)
