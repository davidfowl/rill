# Can one slow WebSocket delay unrelated replies?

[Optimized and delay trials](https://github.com/davidfowl/rill/actions/runs/52288635130) · [Blind controls](https://github.com/davidfowl/rill/actions/runs/52289019843) · [Earlier FIFO overlap study](overlap.md)

**Keep full FIFO as the baseline.** Verifying sockets independently helped in one controlled delay test. It cost more CPU in the hosted optimized runs, and neither hosted client passed the blind checks at 315K/s. All changes here are to the benchmark. The server scheduler is unchanged.

## One delayed reply every 2,048 updates

At **150K/s on Neoverse N2**, 292 of 600,000 replies were held for at least 2 ms per delay trial. That is less than 0.05% of the arrivals. In all three full FIFO trials, scheduled p99 rose above 500 µs. In all three ready-all trials, it stayed below. The table shows medians and the complete p99 range for the delay trials in the [diagnostic build](../benchmarks/results/independent/arm64/probe/summary.md).

| Client | Control p99 µs | Delay p99 µs | Delay range µs | Server µs/update with holds | Client µs/update with holds |
|---|---:|---:|---:|---:|---:|
| Full FIFO | 406 | 575 | 529–911 | 6.52 | 10.74 |
| FIFO, refill eight | 407 | 643 | 501–649 | 7.85 | 10.28 |
| Ready, refill eight | 416 | 515 | 421–630 | 8.07 | 12.25 |
| Ready-all | 441 | 476 | 427–492 | 6.67 | 10.79 |

Exclude the same 292 ordinals from both trials in a pair. We know every held reply was late. If the control had `L` misses among `N` updates, between `max(0, L − 292)` and `min(L, N − 292)` misses remain. With full FIFO, **at least 2,890 additional unmarked replies** were late in each of the three rounds. With ready-all, the differences changed sign. These bounds count observations. Noise between processes still matters.

At 315K/s, the [hosted EPYC](../benchmarks/results/independent/x64/probe/summary.md) and N2 were overloaded even in control trials. Almost every update was already late. On the [local EPYC](../benchmarks/results/independent/local/probe/summary.md), full FIFO saw at least 18,352 more unmarked misses with holds in each round. The ready-all differences changed sign again.

## Can the sender sustain 315K/s?

The following [optimized builds](../.github/workflows/independent.yml) contain no hold code. The table uses full FIFO and no added CPU work. Rates count verified updates by cutoff. CPU figures are per update. Each cell is a median of three trials calculated separately. Hosted jobs for the delay, optimized and blind studies use separate guests. The hosted x64 guest exposed four threads on two physical cores.

| Host | Rill K/s | Tokio K/s | C++ K/s | Rill user µs | Rill kernel µs | Client kernel µs | Rill + client total µs |
|---|---:|---:|---:|---:|---:|---:|---:|
| [N2](../benchmarks/results/independent/arm64/plain/summary.md) | 287.391 | 276.051 | 294.049 | 0.683 | 5.421 | 6.992 | 13.874 |
| [Hosted EPYC 9V45](../benchmarks/results/independent/x64/plain/summary.md) | 231.024 | 223.298 | 236.601 | 0.603 | 6.952 | 9.065 | 17.233 |
| [Local EPYC 9V74](../benchmarks/results/independent/local/plain/summary.md) | 314.984 | 314.984 | 314.984 | 0.643 | 3.270 | 5.454 | 10.457 |

Four logical CPUs supply at most **12.698 µs of CPU per arrival** at 315K/s. On each hosted machine, median Rill kernel time alone exceeded the 4.5 µs server budget. Reducing managed dispatch cost alone cannot close that gap at the observed kernel cost. With ready-all, Rill's median client CPU on N2 went from 7.77 to 8.16 µs, and verified rate fell to 274.371K/s. With 1 µs of extra client work it fell to 257.010K/s. A client pinned beside a worker spends CPU that the worker could otherwise use.

On the local EPYC, Rill’s full FIFO runs had scheduled p99 of **70,991, 450 and 16,828 µs**. All three used less than the combined CPU budget and verified over 314,980 updates/s by cutoff. The slowest run recorded 121.893 ms of cgroup throttling. The third recorded none, yet 70,132 of its 82,158 misses were already late by dispatch. Average CPU capacity does not guarantee a timely send.

Only **two of 108 optimized trials** passed all three thresholds, one local Rill full FIFO trial and one local Tokio ready-all trial. None of the 54 trials with extra client work passed. No ranking follows from these trials. The raw records include active process RSS. This study does not measure idle RSS or application allocations.

## Would the same build beat itself?

Each policy must keep all eight identical-binary pairs inside the [repeatability limits](repeatability.md) and verify at least 99% of arrivals by cutoff in every trial. The Neoverse N2 here is a different CPU from the original Neoverse V3 in the 424,239-miss example.

| Platform and policy | Pairs within all limits | Trials meeting delivery floor |
|---|---:|---:|
| [N2 full](../benchmarks/results/independent/arm64/blind-fifo/summary.md) | 0/8 | 1/16 |
| [N2 ready-all](../benchmarks/results/independent/arm64/blind-ready-all/summary.md) | 3/8 | 0/16 |
| [EPYC 7763 full](../benchmarks/results/independent/x64/blind-fifo/summary.md) | 2/8 | 0/16 |
| [EPYC 7763 ready-all](../benchmarks/results/independent/x64/blind-ready-all/summary.md) | 3/8 | 0/16 |
| [Local EPYC 9V74 full](../benchmarks/results/independent/local/blind-fifo/summary.md) | 0/8 | 16/16 |
| [Local EPYC 9V74 ready-all](../benchmarks/results/independent/local/blind-ready-all/summary.md) | 0/8 | 16/16 |

Only one of 64 hosted control trials met the delivery floor. Comparing two overloaded processes can produce a small difference in late share simply because both missed almost every deadline. The x64 blind runner had a different CPU from the x64 optimized runner. A successful control on one guest would still require calibration on the actual comparison machine.

The [local FIFO control](../benchmarks/results/independent/local/blind-fifo/pressure.csv) clears that floor on the same guest as the two successful optimized trials. Runs 13 and 14 each verified **314,984.25 updates/s**. Both used under 4 µs of server CPU per update. Scheduled p99 went from 488 to 9,225 µs. Of the 41,767 additional misses, 41,344 were already late at dispatch. Neither trial reported cgroup throttling. A single run could change the decision without changing any code.

The [per-thread records](../benchmarks/results/independent/local/blind-fifo/lanes.csv) show that every sender fell behind. In run 14, dispatch p99 ranged from 8,438 to 10,048 µs across senders. Their dispatch-to-verification p99s ranged from 207 to 232 µs. These counters locate the backlog before dispatch. They cannot distinguish descheduling from time spent waiting on earlier groups.

The [local ready-all control](../benchmarks/results/independent/local/blind-ready-all/pressure.csv) also cleared the delivery floor in all 16 trials. Its scheduled p99 ranged from 485 to 82,553 µs. Across the two policies, all 32 local trials cleared the delivery floor and none of the 16 pairs met all variation limits. Allowing independent replies did not make this baseline repeatable.

The [backlog recovery study](backlog-recovery.md) measures sender CPU and runnable delay around long send and verification intervals. It also tests a bounded increase in group size when unclaimed arrivals are already overdue.

## What the client changes

A sender can wait for the first socket it wrote to, even if 15 other sockets are already readable. It can also leave readable replies waiting while it sleeps until the next send. The [driver](../benchmarks/Rill.Benchmarks/RefreshLab.cs) measures both effects with one outstanding update per connection. All four policies start with a window of 16.

| Client in the reports | `RILL_WS_COMPLETIONS` | Refill | When the sender can claim more work |
|---|---|---:|---|
| Full | `fifo` | 16 | After verifying the entire group in send order |
| FIFO | `fifo` | 8 | After retiring eight positions in send order |
| Ready | `ready` | 8 | After verifying eight complete replies in epoll order |
| Ready-all | `ready-all` | 8 | After verifying eight and processing the rest of the events returned by that epoll wait |

The last group may be short. FIFO counts silent positions against the window. The epoll policies count only live requests. A sender skips silent sessions without claiming arrivals. After a delayed reply survives a whole lap, the [reservation](../benchmarks/Rill.Benchmarks/ArrivalBatch.cs) stops at that busy socket before advancing the global counter. The sender must verify more replies before reusing it.

```text
socket A    send  ── 3 bytes ───────────────────── 15 bytes ── verify A
socket B      send ──────── 18 bytes ── verify B
                                         ↑
                          B frees a credit while A is incomplete
```

A level-triggered epoll event can represent part of a frame. The client reads with `MSG_DONTWAIT` and retains [18 bytes of inline storage and a count](../benchmarks/Rill.Benchmarks/Peer.cs) per socket in these modes. Only a complete frame with the expected sequence and running total frees its credit. The original arrival and dispatch timestamps stay with the socket. Completing the rest of a returned batch can change the size and release time of the next group.

## Two separate experiments

All trials use 4,096 upgraded TCP sessions, four senders and four server workers. Each sender and its worker share one logical CPU under Linux SCHED_BATCH. Senders reserve consecutive arrivals from a shared clock and sleep with 1 ns timer slack until the last arrival of their group is due. Every update retains its own deadline. Four silent sessions must expire at three seconds. The other 4,092 must all progress. Each fresh process gets two seconds of warm-up including a 125 ms paced primer, followed by a four-second measurement.

* The **delay fixture** compiles the [matched protocol](../benchmarks/Rill.Benchmarks/MatchedProtocol.cs) and client with `RILL_DELAY_REPLY`. Every 2,048th measured update carries a distinct delta in the usual masked frame. The server pauses reads for that connection, holds its 18-byte reply and arms a second timer for 2 ms. The worker can continue handling other connections. The callback checks for early release and resumes reads. The ordinary idle deadline stays armed. Control trials use the same executables without marked updates. The script rejects mismatched hold and release counts. The clock includes all held replies.
* The **optimized comparison** removes the fixture at compile time. Rill uses Native AOT optimized for speed, Server GC, reusable output, the timing wheel and ready batch completion. Tokio, C++ epoll and Rill use one shared wire implementation. Each server sees both client policies with and without [extra client CPU work](capacity.md). The thread clock must record at least 1 µs per real update in loaded trials. This requires about 0.315 CPU cores at 315K/s. It competes with server work on these shared CPUs.

Verified rate counts only replies checked by the cutoff. The client still verifies every outstanding response, including it in CPU, scheduled latency and the 500 µs miss count. Scheduled latency starts at intended arrival. Dispatch latency ends just before sending. Subtracting late dispatches from late verifications counts how many updates crossed the threshold after dispatch. Percentiles cannot be subtracted that way.

## Reproduce

On a four-CPU Linux host with the [matched build dependencies](native.md), use the [workflow](../.github/workflows/independent.yml) to build the matched peers and publish the optimized Native AOT server. Run one rotation at a time on a host. Each report checks the full trial order, each lane, the amount of added work, the timer counts and the cutoff totals.

```sh
bash scripts/compare-independent.sh probe
node scripts/independent-report.mjs artifacts/independent-probe
bash scripts/compare-independent.sh plain
node scripts/independent-report.mjs artifacts/independent-plain
```

The [blind controls](repeatability.md) run independently. Each policy gets eight identical-binary pairs. The scripts capture the source and binary hashes, commit to a balanced assignment before timing and reveal the labels after hashing the measurements.

```sh
bash scripts/blind-baseline.sh --paired
bash scripts/blind-baseline.sh --paired-ready
node scripts/blind-baseline-report.mjs artifacts/blind-fifo --require-repeatable
node scripts/blind-baseline-report.mjs artifacts/blind-ready-all --require-repeatable
```
