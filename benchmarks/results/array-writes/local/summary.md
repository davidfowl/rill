# Timed worker allocations

[Measured revision](https://github.com/davidfowl/rill/commit/50ec23ef0bf3e259970cb733df6c816e3e6b75f1) · [Host and binaries](manifest.txt) · [Originals](allocations.csv) · [All intervals](intervals.csv) · [Regions](regions.csv)

Each profile runs 16 fresh Server GC processes. Stock and meter use the previous ReadOnlyMemory write. Array uses the sample’s array range overload. Both keep the object lock. Only profiles ending in meter have checkpoints. Each workload on eight TCP connections has one original interval, one empty interval and eight follow-ups per process. A nonzero interval includes either worker. Control allocations are separate.

| Profile | Work | Originals > 0 | Original bytes | Empty bytes | Follow-ups > 0 | Follow-up bytes | Intervals with GC |
|---|---:|---:|---:|---:|---:|---:|---:|
| stock | http | 1/16 | 40 | 0 | 1/128 | 40 | 0 |
| stock | redis | 1/16 | 40 | 0 | 3/128 | 120 | 0 |
| stock | ws | 0/16 | 0 | 0 | 1/128 | 40 | 0 |
| meter | http | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| meter | redis | 1/16 | 12384 | 40 | 2/128 | 120 | 0 |
| meter | ws | 0/16 | 0 | 0 | 3/128 | 120 | 0 |
| array | http | 0/16 | 0 | 0 | 2/128 | 80 | 0 |
| array | redis | 0/16 | 0 | 0 | 2/128 | 80 | 0 |
| array | ws | 0/16 | 0 | 0 | 3/128 | 120 | 0 |
| array-meter | http | 0/16 | 0 | 40 | 0/128 | 0 | 0 |
| array-meter | redis | 2/16 | 80 | 0 | 0/128 | 0 | 0 |
| array-meter | ws | 0/16 | 0 | 0 | 2/128 | 80 | 0 |

## Byte attribution

Totals across all intervals on each pair of instrumented workers. Nested calls split the delta at each checkpoint. Other includes unbracketed work.

| Profile | Work | poll | buffer | receive | send | protocol | timer | schedule_gate | due_gate | other | manager |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| meter | http | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| meter | redis | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 160 | 0 | 12384 |
| meter | ws | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 120 | 0 | 0 |
| array-meter | http | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 40 | 0 | 0 |
| array-meter | redis | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 80 | 0 | 0 |
| array-meter | ws | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 80 | 0 | 0 |

Manager covers only TryGetMemoryManager. The control thread checks the shared CoreCLR cast table after any such allocation. Length is in 32-bit words. A later observation cannot identify an individual allocation.

| Profile | Work | Run | Index | Worker | Manager bytes | Table length |
|---|---:|---:|---:|---:|---:|---:|
| meter | redis | 9 | 0 | 0 | 6192 | 1542 |
| meter | redis | 9 | 0 | 1 | 6192 | 1542 |

## Contended timer handoff

Synthetic test with tiering disabled. A fake poller wakes a worker inside Add and holds the gate for the indicated number of spin iterations after acknowledgement. The −1 reference wakes after release. Each cell measures 2,048 takes after 32 warm-ups. Reuse keeps the same gate after warm-up. Fresh preallocates timer storage on the control thread. Construction measures the empty timer index separately. [Histogram](handoff.csv)

| Profile | Index | Spins | Construct B/index | Allocating takes | Worker B | Gate entry B | Peak B/take |
|---|---:|---:|---:|---:|---:|---:|---:|
| meter | fresh | -1 | 136 | 0 | 0 | 0 | 0 |
| meter | fresh | 0 | 136 | 0 | 0 | 0 | 0 |
| meter | fresh | 16 | 136 | 3 | 120 | 120 | 40 |
| meter | fresh | 128 | 136 | 2027 | 81544 | 81544 | 384 |
| meter | fresh | 1024 | 136 | 2044 | 324400 | 324400 | 160 |
| meter | reuse | -1 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 0 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 16 | 136 | 1 | 384 | 384 | 384 |
| meter | reuse | 128 | 136 | 1 | 344 | 344 | 344 |
| meter | reuse | 1024 | 136 | 0 | 0 | 0 | 0 |
| array-meter | fresh | -1 | 136 | 0 | 0 | 0 | 0 |
| array-meter | fresh | 0 | 136 | 1 | 40 | 40 | 40 |
| array-meter | fresh | 16 | 136 | 0 | 0 | 0 | 0 |
| array-meter | fresh | 128 | 136 | 2033 | 81320 | 81320 | 40 |
| array-meter | fresh | 1024 | 136 | 2044 | 325000 | 325000 | 160 |
| array-meter | reuse | -1 | 136 | 0 | 0 | 0 | 0 |
| array-meter | reuse | 0 | 136 | 1 | 40 | 40 | 40 |
| array-meter | reuse | 16 | 136 | 0 | 0 | 0 | 0 |
| array-meter | reuse | 128 | 136 | 2 | 344 | 344 | 224 |
| array-meter | reuse | 1024 | 136 | 0 | 0 | 0 | 0 |
