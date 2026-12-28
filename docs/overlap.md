# Can the next WebSocket send overlap earlier replies?

**Yes, with a latency cost after dispatch.** At a 315K/s offer across three hosts and three servers, keeping eight FIFO positions in flight improved verified throughput in 71 of 81 pairs and scheduled p99 in 70. It improved p99 from dispatch to verification in only six. None of the 162 optimized trials at that offer met the combined target. A sender can delay a new dispatch waiting for a reply, or delay verification of that reply while dispatching more work. The benchmark needs both clocks.

[Local EPYC 9V74](../benchmarks/results/overlap/local/summary.md) · [Hosted EPYC 7763](../benchmarks/results/overlap/x64/summary.md) · [Hosted Neoverse N2](../benchmarks/results/overlap/arm64/summary.md) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52264538613)

## One change to the sender

Each sender visits its connections in a fixed shuffled order. Each update has its own intended arrival, fresh mask and TCP write. At most one update is pending on a connection. The sender verifies the sequence and running total in order. No response is skipped, even when its deadline has passed.

```
16 positions    send 16   verify 16   send 16   verify 16   ...
24 positions    send 24   verify 16   send 16   verify 16   ...   drain
                          8 pending             8 pending
```

These are positions in the client FIFO. Four silent sessions take space but claim no arrivals and must expire at three seconds. All 4,092 active sessions must progress. The [sender](../benchmarks/Rill.Benchmarks/RefreshLab.cs) claims a group of new arrivals from one shared counter, sleeps until the last one is due with 1 ns timer slack, then starts sending. Each arrival retains its original time. The first fill, a partition wrap and the final partial group are included. A fast sender can claim more work. The summaries show the ratio of minimum to maximum session progress.

Two pinned senders on CPUs 0 and 2 drive two workers on 1 and 3 under Linux SCHED_OTHER. Direct groups sockets by admission ordinal modulo two, then shuffles within each group. Crossed reverses the worker CPU list. The 7763 reports 0 and 1 as siblings, and 2 and 3 as siblings. The 9V74 and N2 guests report four distinct cores. Even disjoint masks can share execution resources.

## At 315K/s

Medians of three fresh processes per cell, direct placement. Rates count verified replies by the four-second cutoff in thousands per second. All CPU and latency measurements include drain. Each arrow goes from 16 to 24 positions. Rill uses .NET 11 Native AOT, Server GC, the hierarchical wheel, reply reuse and ready batch completion. Rill, Tokio and C++ epoll all use the same compiled [protocol](../benchmarks/peers/matched/wire.c).

| Host | Rill k/s | Tokio k/s | C++ k/s | Rill CPU µs/update | Rill reply p99 µs | Rill scheduled p99 ms |
|---|---:|---:|---:|---:|---:|---:|
| 9V74 | 289.71 → 308.20 | 274.59 → 314.93 | 250.63 → 307.17 | 4.68 → 4.83 | 179 → 272 | 318.7 → 150.9 |
| 7763 | 146.73 → 156.74 | 145.57 → 155.26 | 165.29 → 158.88 | 11.60 → 11.38 | 201 → 356 | 4433.8 → 4106.6 |
| N2 | 229.21 → 239.62 | 223.47 → 236.62 | 226.23 → 259.98 | 7.37 → 7.18 | 135 → 219 | 1455.2 → 1233.6 |

The 81 pairs include direct, direct with extra sender work and crossed. Overlap lowered server CPU in 68 pairs and client CPU in 59. The N2 and 7763 both spent more than the available 6.35 µs per update on **each** side at these measured costs. That budget is two CPU seconds divided by 315,000 arrivals. On the 9V74 both medians fit the budget, yet dispatch p99 alone was 150.8 ms with 24 positions. Mean CPU demand cannot establish spare capacity at the tail.

## How much can the generator absorb?

For each new arrival the loaded run charges at least 1 µs of measured sender thread CPU after the group becomes due and before dispatch. Outstanding requests are never charged twice. Service of those requests can overlap the added work. With 24 positions and direct placement the Rill runs gave these medians.

| Host | Client µs/update | Busiest sender | Verified k/s | Loaded k/s | Loaded extra CPU µs/update | Scheduled p99 at 180K/s, plain → loaded |
|---|---:|---:|---:|---:|---:|---:|
| 9V74 | 5.84 | 91.7% | 308.20 | 242.49 | 1.054 | 5.281 → 21.255 ms |
| 7763 | 12.60 | 99.2% | 156.74 | 149.08 | 1.033 | 331.8 → 786.0 ms |
| N2 | 8.30 | 99.6% | 239.62 | 227.75 | 1.028 | 2.667 → 9.475 ms |

Even the Rill-only 180K/s control missed 500 µs scheduled p99 on each host by median. The generator and server still limit one another. A claim about server capacity at 315K/s needs independent sender capacity, ideally on separate hardware with the same verification and deadline accounting. See also the [single-worker controls](one-worker.md) and the [six-server run with globally shuffled sockets](wait-storage.md#six-servers).

## Diagnostics

Each host ran 12 separate probe trials and 66 optimized trials. A diagnostic sender samples voluntary context switches around verification. In direct placement, the fraction of switched reads went from 3.92% to 1.83% on the 9V74, 0.19% to 0.21% on the 7763 and 0.81% to 0.03% on the N2. The N2 poll count increased from 570 to 642 per thousand replies. Fewer blocked reads do not imply fewer server waits. The probes add work and their rates are excluded above.

The diagnostic Rill server uses a private level-triggered epoll per worker. It reconciles 22 input and 18 output bytes per update and samples process-wide managed allocation and GC counts while senders are parked. Across 36 probes these deltas were zero. All deliberate 4 KiB allocations were visible. This evidence applies to the measured interval of this build.

## Repeat

Run [WebSocket reply order and overlap](../.github/workflows/reply-waits.yml) with `study=overlap` on Linux. The measured revision is [178e12b](https://github.com/davidfowl/rill/commit/178e12b8ef8758a33ced38c0eb619f138e5354bc). Each run starts with two seconds of warm-up including a paced primer of one eighth of the offered rate. [The rotation](../scripts/compare-replies.sh) alternates window order and rotates the servers. Recompute each table with `node scripts/overlap-report.mjs benchmarks/results/overlap/<host>`, using `local`, `x64` or `arm64`. The report checks trial order, both senders, progress, work charges, cutoffs, diagnostics and controls.

The [local pilot](../benchmarks/results/overlap/local/pilot.csv) ran six window/refill combinations once per placement in fixed order before the rotation. Near denotes direct and far denotes crossed. We chose 24/16 to allow partial overlap while retaining a refill of 16. The pilot is excluded from all counts and medians.
