# Linux time slices under scheduled WebSocket traffic

Rill epoll source `f8171fdee3ef4d2bdb819c19795d0e0a3bd6f8df`. The [blind control](blind/summary.md) uses SCHED_BATCH with the default slice. 0/8 pairs met all variation limits. 16/16 trials delivered at least 99% by cutoff.
**Calibration failed. Use these results for diagnosis only.**

Each cell is a median of three runs. Four pinned sender and worker pairs shared four logical CPUs. The requested slice affects competition for CPU. It does not bound scheduling delay. Linux reported 2100 µs by default. The short setting requests 100 µs. The [thread samples](threads.csv) check each policy, slice and affinity during warm-up.

All 315K intended arrivals/s count toward latency. Rates count verified replies by second four. CPU time includes the drain. Loaded adds at least 1 µs of sender CPU per update. Met requires over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs.

| Policy and slice | Client | K/s | Server µs | Kernel µs | Client µs | Dispatch p99 µs | After dispatch p99 µs | Scheduled p99 µs | Range µs | Late % | Met /3 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| batch-default | Ordinary | 314.984 | 3.80 | 3.17 | 6.64 | 2880 | 211 | 3215 | 423–25050 | 5.28 | 1 |
| batch-short | Ordinary | 314.984 | 4.48 | 3.68 | 7.58 | 31372 | 232 | 31531 | 3022–44423 | 29.03 | 0 |
| other-default | Ordinary | 314.983 | 5.33 | 4.37 | 6.90 | 8463 | 222 | 8565 | 5515–23766 | 32.69 | 0 |
| other-short | Ordinary | 314.925 | 4.98 | 4.13 | 6.65 | 8282 | 221 | 8395 | 7359–67308 | 15.45 | 0 |
| batch-default | Loaded | 314.984 | 4.15 | 3.46 | 7.94 | 18046 | 242 | 18201 | 8428–48947 | 31.20 | 0 |
| batch-short | Loaded | 314.984 | 3.86 | 3.26 | 7.70 | 19841 | 226 | 19989 | 5974–39209 | 14.09 | 0 |
| other-default | Loaded | 314.594 | 5.05 | 4.09 | 7.36 | 37785 | 208 | 37876 | 13697–39127 | 60.43 | 0 |
| other-short | Loaded | 308.007 | 5.35 | 4.37 | 7.60 | 95657 | 223 | 95756 | 37122–168800 | 97.52 | 0 |
