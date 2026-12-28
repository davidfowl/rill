# Timed C# WebSocket callbacks

One pinned thread cycles through 4,096 sessions. Each process warms up for 64 passes and measures 512 passes. Every call consumes a masked update, refreshes the deadline, checks the reply and completes the pending write. The probe excludes sockets, polling, timer delivery and scheduling. The two builds alternate order.

| Compiler | Before ns/turn | Candidate ns/turn | Median paired change | Faster pairs | Managed bytes |
|---|---:|---:|---:|---:|---:|
| JIT, tiering off | 65.00 | 62.28 | -4.31% | 10/10 | 0 |
| Native AOT | 53.43 | 54.65 | 0.81% | 4/10 | 0 |

Durations are medians. The change is the median of the ten within-pair percentage changes. [Raw runs](context.csv) · [Build hashes and matched TCP server calls](calls.txt)
