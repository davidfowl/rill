# Timed worker allocations

[Measured revision](https://github.com/davidfowl/rill/commit/166c896e337cacab9edb5be7360882137c15b4a0) · [Host and binaries](manifest.txt) · [Originals](allocations.csv) · [All intervals](intervals.csv) · [Regions](regions.csv)

Each profile runs 8 fresh Server GC processes. Stock and meter use the current object lock. Explicit uses System.Threading.Lock. Only profiles ending in meter have checkpoints. Each workload on eight TCP connections has one original interval, one empty interval and eight follow-ups per process. A nonzero interval includes either worker. Control allocations are separate.

| Profile | Work | Originals > 0 | Original bytes | Empty bytes | Follow-ups > 0 | Follow-up bytes | Intervals with GC |
|---|---:|---:|---:|---:|---:|---:|---:|
| stock | http | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| stock | redis | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| stock | ws | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| meter | http | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| meter | redis | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| meter | ws | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit | http | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit | redis | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit | ws | 0/8 | 0 | 0 | 0/64 | 0 | 0 |
| explicit-meter | http | 0/8 | 0 | 0 | 1/64 | 6192 | 0 |
| explicit-meter | redis | 0/8 | 0 | 0 | 1/64 | 12384 | 0 |
| explicit-meter | ws | 0/8 | 0 | 0 | 0/64 | 0 | 0 |

## Byte attribution

Totals across all intervals on each pair of instrumented workers. Nested calls split the delta at each checkpoint. Other includes unbracketed work.

| Profile | Work | poll | buffer | receive | send | protocol | timer | schedule_gate | due_gate | other |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| meter | http | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| meter | redis | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| meter | ws | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| explicit-meter | http | 0 | 0 | 0 | 0 | 6192 | 0 | 0 | 0 | 0 |
| explicit-meter | redis | 0 | 0 | 0 | 0 | 12384 | 0 | 0 | 0 | 0 |
| explicit-meter | ws | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

## Contended timer handoff

Synthetic test with tiering disabled. A fake poller wakes a worker inside Add and holds the gate for the indicated number of spin iterations after acknowledgement. The −1 reference wakes after release. Each cell measures 2,048 takes after 32 warm-ups. Reuse keeps the same gate after warm-up. Fresh preallocates timer storage on the control thread. Construction measures the empty timer index separately. [Histogram](handoff.csv)

| Profile | Index | Spins | Construct B/index | Allocating takes | Worker B | Gate entry B | Peak B/take |
|---|---:|---:|---:|---:|---:|---:|---:|
| meter | fresh | -1 | 136 | 0 | 0 | 0 | 0 |
| meter | fresh | 0 | 136 | 0 | 0 | 0 | 0 |
| meter | fresh | 16 | 136 | 1 | 40 | 40 | 40 |
| meter | fresh | 128 | 136 | 2041 | 81640 | 81640 | 40 |
| meter | fresh | 1024 | 136 | 2048 | 327680 | 327680 | 160 |
| meter | reuse | -1 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 0 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 16 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 128 | 136 | 2 | 344 | 344 | 224 |
| meter | reuse | 1024 | 136 | 0 | 0 | 0 | 0 |
| explicit-meter | fresh | -1 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | fresh | 0 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | fresh | 16 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | fresh | 128 | 152 | 6 | 944 | 944 | 344 |
| explicit-meter | fresh | 1024 | 152 | 2048 | 245760 | 245760 | 120 |
| explicit-meter | reuse | -1 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | reuse | 0 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | reuse | 16 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | reuse | 128 | 152 | 0 | 0 | 0 | 0 |
| explicit-meter | reuse | 1024 | 152 | 0 | 0 | 0 | 0 |
