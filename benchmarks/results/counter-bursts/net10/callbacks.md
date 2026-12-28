# Single-update callback cost with .NET SDK 10.0.405

Native AOT. Twelve rounds on one CPU, with all six launch orders repeated twice. Each interval processes 512 passes through 4,096 connections. Includes reply verification, timer renewal and write completion. Excludes sockets. Candidate is the initial batching change and tuned is the revised decoder.

| Build | Median ns | Range | Thread allocations B |
|---|---:|---:|---:|
| baseline | 47.55 | 46.11–73.78 | 0 |
| candidate | 49.30 | 47.52–76.63 | 0 |
| tuned | 47.51 | 45.99–49.54 | 0 |

[Inputs and binary hashes](callbacks.txt) · [All rounds](callback.csv)
