# Single-update callback cost with .NET SDK 11.0.101

Native AOT. Twelve rounds on one CPU, with all six launch orders repeated twice. Each interval processes 512 passes through 4,096 connections. Includes reply verification, timer renewal and write completion. Excludes sockets. Candidate is the initial batching change and tuned is the revised decoder.

| Build | Median ns | Range | Thread allocations B |
|---|---:|---:|---:|
| baseline | 45.48 | 44.89–53.86 | 0 |
| candidate | 47.49 | 46.14–51.87 | 0 |
| tuned | 45.99 | 45.23–64.15 | 0 |

[Inputs and binary hashes](callbacks.txt) · [All rounds](callback.csv)
