# Timed worker allocations

[Measured revision](https://github.com/davidfowl/rill/commit/f3748f2962c8aa92eb1dde1e6ca192e3cce7723e) · [Host and binaries](manifest.txt) · [Originals](allocations.csv) · [All intervals](intervals.csv) · [Regions](regions.csv)

Each profile runs 8 fresh Server GC processes. Both controls use array writes. Stock and meter use an object lock. Explicit uses System.Threading.Lock. Only profiles ending in meter have checkpoints. Each workload on eight TCP connections has one original interval, one empty interval and eight follow-ups per process. A nonzero interval includes either worker. Control allocations are separate.

| Profile | Work | Originals > 0 | Original bytes | Empty bytes | Follow-ups > 0 | Follow-up bytes | Intervals with GC |
|---|---:|---:|---:|---:|---:|---:|---:|
| stock | http | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| stock | redis | 0/8 | 0 | 0 | 1/64 | 40 | 0 |
| stock | ws | 0/8 | 0 | 0 | 2/64 | 80 | 0 |
| meter | http | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| meter | redis | 1/8 | 40 | 0 | 3/64 | 120 | 0 |
| meter | ws | 0/8 | 0 | 0 | 2/64 | 80 | 0 |
| explicit | http | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit | redis | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit | ws | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit-meter | http | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit-meter | redis | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit-meter | ws | 0/8 | 0 | 0 | 0/64 | 0 | 0 |

## Byte attribution

Totals across all intervals on each pair of instrumented workers. Nested calls split the delta at each checkpoint. Other includes unbracketed work.

| Profile | Work | poll | buffer | receive | send | protocol | timer | schedule_gate | due_gate | other | manager |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| meter | http | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| meter | redis | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 160 | 0 | 0 |
| meter | ws | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 80 | 0 | 0 |
| explicit-meter | http | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| explicit-meter | redis | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| explicit-meter | ws | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

Manager covers only TryGetMemoryManager. The control thread checks the shared CoreCLR cast table after any such allocation. Length is in 32-bit words. A later observation cannot identify an individual allocation.

No bytes registered in the manager check.

## Contended timer handoff

Synthetic test with tiering disabled. A fake poller wakes a worker inside Add and holds the gate for the indicated number of spin iterations after acknowledgement. The −1 reference wakes after release. Each cell measures 2,048 takes after 32 warm-ups. Reuse keeps the same gate after warm-up. Fresh preallocates timer storage on the control thread. Construction measures the empty timer index separately. [Histogram](handoff.csv)

| Profile | Index | Spins | Construct B/index | Allocating takes | Worker B | Gate entry B | Peak B/take |
|---|---:|---:|---:|---:|---:|---:|---:|
| meter | fresh | -1 | 136 | 0 | 0 | 0 | 0 |
| meter | fresh | 0 | 136 | 2 | 80 | 80 | 40 |
| meter | fresh | 16 | 136 | 3 | 704 | 704 | 384 |
| meter | fresh | 128 | 136 | 2035 | 81744 | 81744 | 384 |
| meter | fresh | 1024 | 136 | 2047 | 325360 | 325360 | 160 |
| meter | reuse | -1 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 0 | 136 | 1 | 384 | 384 | 384 |
| meter | reuse | 16 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 128 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 1024 | 136 | 0 | 0 | 0 | 0 |
| explicit-meter | fresh | -1 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | fresh | 0 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | fresh | 16 | 152 | 4 | 704 | 704 | 344 |
| explicit-meter | fresh | 128 | 152 | 6 | 944 | 944 | 344 |
| explicit-meter | fresh | 1024 | 152 | 2045 | 245400 | 245400 | 120 |
| explicit-meter | reuse | -1 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | reuse | 0 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | reuse | 16 | 152 | 1 | 344 | 344 | 344 |
| explicit-meter | reuse | 128 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | reuse | 1024 | 152 | 0 | 0 | 0 | 0 |
