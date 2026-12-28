# Timed worker allocations

[Measured revision](https://github.com/davidfowl/rill/commit/50ec23ef0bf3e259970cb733df6c816e3e6b75f1) · [Host and binaries](manifest.txt) · [Originals](allocations.csv) · [All intervals](intervals.csv) · [Regions](regions.csv)

Each profile runs 16 fresh Server GC processes. Stock and meter use the previous ReadOnlyMemory write. Array uses the sample’s array range overload. Both keep the object lock. Only profiles ending in meter have checkpoints. Each workload on eight TCP connections has one original interval, one empty interval and eight follow-ups per process. A nonzero interval includes either worker. Control allocations are separate.

| Profile | Work | Originals > 0 | Original bytes | Empty bytes | Follow-ups > 0 | Follow-up bytes | Intervals with GC |
|---|---:|---:|---:|---:|---:|---:|---:|
| stock | http | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| stock | redis | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| stock | ws | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| meter | http | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| meter | redis | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| meter | ws | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| array | http | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| array | redis | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| array | ws | 0/16 | 0 | 0 | 1/128 | 40 | 0 |
| array-meter | http | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| array-meter | redis | 0/16 | 0 | 0 | 0/128 | 0 | 0 |
| array-meter | ws | 0/16 | 0 | 0 | 0/128 | 0 | 0 |

## Byte attribution

Totals across all intervals on each pair of instrumented workers. Nested calls split the delta at each checkpoint. Other includes unbracketed work.

| Profile | Work | poll | buffer | receive | send | protocol | timer | schedule_gate | due_gate | other | manager |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| meter | http | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| meter | redis | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| meter | ws | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| array-meter | http | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| array-meter | redis | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| array-meter | ws | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

Manager covers only TryGetMemoryManager. The control thread checks the shared CoreCLR cast table after any such allocation. Length is in 32-bit words. A later observation cannot identify an individual allocation.

No bytes registered in the manager check.

## Contended timer handoff

Synthetic test with tiering disabled. A fake poller wakes a worker inside Add and holds the gate for the indicated number of spin iterations after acknowledgement. The −1 reference wakes after release. Each cell measures 2,048 takes after 32 warm-ups. Reuse keeps the same gate after warm-up. Fresh preallocates timer storage on the control thread. Construction measures the empty timer index separately. [Histogram](handoff.csv)

| Profile | Index | Spins | Construct B/index | Allocating takes | Worker B | Gate entry B | Peak B/take |
|---|---:|---:|---:|---:|---:|---:|---:|
| meter | fresh | -1 | 136 | 0 | 0 | 0 | 0 |
| meter | fresh | 0 | 136 | 0 | 0 | 0 | 0 |
| meter | fresh | 16 | 136 | 0 | 0 | 0 | 0 |
| meter | fresh | 128 | 136 | 2043 | 81720 | 81720 | 40 |
| meter | fresh | 1024 | 136 | 2048 | 327680 | 327680 | 160 |
| meter | reuse | -1 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 0 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 16 | 136 | 0 | 0 | 0 | 0 |
| meter | reuse | 128 | 136 | 1 | 344 | 344 | 344 |
| meter | reuse | 1024 | 136 | 0 | 0 | 0 | 0 |
| array-meter | fresh | -1 | 136 | 0 | 0 | 0 | 0 |
| array-meter | fresh | 0 | 136 | 0 | 0 | 0 | 0 |
| array-meter | fresh | 16 | 136 | 0 | 0 | 0 | 0 |
| array-meter | fresh | 128 | 136 | 4 | 160 | 160 | 40 |
| array-meter | fresh | 1024 | 136 | 2048 | 327680 | 327680 | 160 |
| array-meter | reuse | -1 | 136 | 0 | 0 | 0 | 0 |
| array-meter | reuse | 0 | 136 | 0 | 0 | 0 | 0 |
| array-meter | reuse | 16 | 136 | 0 | 0 | 0 | 0 |
| array-meter | reuse | 128 | 136 | 1 | 40 | 40 | 40 |
| array-meter | reuse | 1024 | 136 | 0 | 0 | 0 | 0 |
