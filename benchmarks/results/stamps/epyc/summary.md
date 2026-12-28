# When did the server see the complete frame?

Instrumented Linux loopback runs at 4,096 WebSockets. Three trials per row. The parser records the time when a complete frame is available. The client verifies sequence, running total and timestamp order for each measured reply.

P99s are in µs. Each interval has its own distribution. The three miss columns divide all updates that missed 500 µs into disjoint groups by the first observation at or above that limit. Percentages are fractions of all updates. The final column counts all late replies. Medians of individual percentages need not sum to the median total.

| Mode | Server | Verified k/s | Dispatch delay p99 | Dispatch to parser p99 | Parser to verified p99 | Scheduled p99 | Late at dispatch | Newly late by parser | Newly late after parser | All late |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| fixed315 | rill | 314.988 | 12580 | 171 | 103 | 12732 | 7.792% | 0.552% | 0.400% | 9.031% |
| fixed315 | cpp | 314.974 | 13687 | 170 | 95 | 13845 | 10.696% | 0.684% | 0.500% | 11.911% |
| fixed315 | tokio | 314.984 | 10402 | 167 | 105 | 10551 | 11.499% | 0.709% | 0.542% | 12.629% |
| spin315 | rill | 314.985 | 13214 | 149 | 94 | 13421 | 3.130% | 0.301% | 0.194% | 3.453% |
| spin315 | cpp | 314.988 | 9591 | 150 | 94 | 9759 | 5.807% | 0.303% | 0.180% | 6.260% |
| spin315 | tokio | 314.988 | 5459 | 162 | 100 | 5628 | 6.637% | 0.426% | 0.266% | 7.329% |
| spin360 | rill | 359.988 | 15486 | 154 | 96 | 15626 | 3.989% | 0.281% | 0.178% | 4.372% |
| spin360 | cpp | 359.984 | 3332 | 154 | 101 | 3451 | 5.913% | 0.403% | 0.253% | 6.569% |
| spin360 | tokio | 359.984 | 3935 | 156 | 100 | 4074 | 7.155% | 0.526% | 0.306% | 7.974% |
