# Can the WebSocket client recover from a scheduling pause?

**Keep the fixed FIFO as the baseline.** The new catch-up policy sometimes reduced p99 while increasing CPU cost and the fraction of late replies. It remains an opt-in load generator policy. This experiment changes no Rill server scheduling defaults.

[Measured source](https://github.com/davidfowl/rill/commit/41d6f611a88c620da1329864c803f02cfb811075) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52295236427) · [Window pilots](../benchmarks/results/recovery/pilots/README.md) · [Prior reply-order study](independent-replies.md)

## What held up the senders?

On the [local EPYC 9V74](../benchmarks/results/recovery/local/summary.md) at 315K/s, the client spent more time waiting to run during long verification intervals than it spent executing in those intervals. Sending showed a different pattern. These are [counter totals](../benchmarks/results/recovery/local/gaps.csv) across three diagnostic runs with full groups of 16 and no added pauses.

| Phase | Intervals ≥500 µs | Elapsed in counter brackets | Thread CPU | Runnable delay | Brackets with a voluntary switch |
|---|---:|---:|---:|---:|---:|
| Mask and send | 150 | 284.19 ms | 185.47 ms | 90.64 ms | 26 |
| Read and verify | 206 | 498.58 ms | 29.25 ms | 375.04 ms | 202 |

A long read need not mean the server spent that time executing. The sender may have blocked on the socket and then waited for CPU after becoming runnable. These samples cannot assign every wait to an individual system call. They also miss an important way queues grow. Of the 285,190 late dispatches, 134,913 were in [streaks](../benchmarks/results/recovery/local/phases.csv) that began without a single preceding interval of 500 µs or more.

## What changed when the queue grew?

The local optimized runs offered 315K/s with no extra client work. Each row gives medians of three fresh processes. CPU includes the drain. The local blind control met the delivery floor in all 16 runs, but none of its eight pairs passed all variation limits. These results describe tradeoffs observed on this host.

| Rill client | Verified/s | Server µs/update | Client µs/update | Scheduled p99 µs | At least 500 µs late |
|---|---:|---:|---:|---:|---:|
| Fixed 16 | 314,984 | 3.74 | 6.48 | 8,481 | 5.65% |
| Catch-up 16 to 32 | 314,984 | 4.11 | 7.00 | 5,293 | 7.95% |
| Fixed 32 | 314,972 | 3.68 | 5.85 | 14,205 | 5.04% |

The local 315K/s pause experiment counted misses on 100,800 updates **after** the pauses. Fixed groups of 16 had 33,964, 23,841 and 35,462 misses. Catch-up had 40,914, 18,794 and 30,970. The direction changed across rounds. The groups also entered the pauses with different existing backlogs. These counts do not establish faster recovery.

## Why the client still limits the comparison

Across three hosts we verified 331,560,000 updates in 282 trials. Every host used the same binaries for its 16 blind Rill trials and its optimized comparison. The [calibration rules](repeatability.md) require all eight pairs to meet the variation limits and all 16 trials to verify at least 99% of the offer by cutoff. Every host failed at least one condition.

| Host | Pairs within limits | Trials above delivery floor | Rill K/s | Tokio K/s | C++ epoll K/s |
|---|---:|---:|---:|---:|---:|
| [Local EPYC 9V74](../benchmarks/results/recovery/local/summary.md) | 0/8 | 16/16 | 314.984 | 314.988 | 314.984 |
| [Hosted Neoverse N2](../benchmarks/results/recovery/arm64/summary.md) | 1/8 | 3/16 | 303.659 | 306.053 | 314.984 |
| [Hosted EPYC 9V74](../benchmarks/results/recovery/x64/summary.md) | 4/8 | 0/16 | 228.964 | 223.509 | 233.172 |

The rates above are medians for fixed groups of 16 without added client CPU work. Both EPYC guests reported the same model. The [local guest](../benchmarks/results/recovery/local/manifest.txt) exposed a distinct core for each selected CPU. The [hosted guest](../benchmarks/results/recovery/x64/manifest.txt) exposed four logical CPUs on two cores. Its catch-up client sent 99.76% of Rill updates in larger groups. With a sustained backlog, the adaptive policy behaved much like the fixed 32-position client.

On N2 with extra client CPU work, Rill’s median verified rate rose from 264.260K/s with 16 positions to 314.945K/s with catch-up. The latter still used **5.33 µs of server CPU per update** and missed 500 µs on **98.23%** of replies. The hosted machines also showed a different pattern for long sends. On N2, the 20.58 ms of brackets at 315K/s included 17.09 ms of runnable delay and only 3.35 ms of sender CPU.

Only **one of 162 optimized trials** met the rate, CPU and latency targets together. It was a local C++ epoll trial with 16 positions and no extra load. None of the 81 trials with added client work met them. The tables include active RSS after draining. They do not test idle RSS or steady-state allocations.

## How the reservation works

Four senders share one monotonically increasing arrival number. They keep independent TCP connections, original deadlines and one outstanding request per session. At 315K/s, a normal group of 16 takes about 51 µs to become due. On time, grouping more work delays the first update. Behind schedule, larger groups can amortize wakeups without waiting for future arrivals.

The [reservation](../benchmarks/Rill.Benchmarks/ArrivalBatch.cs) reads the highest claimed ordinal. If at least 128 unclaimed arrivals are due, it tries one compare-and-swap to claim up to 32 updates. The threshold is four senders times 32 positions. It follows the credit limit and is independent of the 500 µs metric. If another sender wins, this sender claims 16 positions by atomic addition. A silent position uses a FIFO slot but claims no arrival. The last group stops at the original offer.

```mermaid
flowchart TD
    A[Previous group fully verified] --> B{At least four windows due?}
    B -->|No| C[Reserve a normal group]
    B -->|Yes| D{Claim the wider group once}
    D -->|Lost race| C
    D -->|Success| E[Send each update on its own socket]
    C --> F[Wait until the last arrival in this group is due]
    F --> E
    E --> G[Verify every sequence and running total in FIFO order]
    G --> A
```

The [driver](../benchmarks/Rill.Benchmarks/RefreshLab.cs) selects this policy with `pooled-catchup`, window 32 and refill 16. Here refill means the normal group size. All three policies drain the entire group. The [earlier overlap experiment](overlap.md) retained outstanding replies between groups.

## Reading the clocks

Each Linux sender shares a logical CPU with one pinned worker under SCHED_BATCH. The client uses a shared arrival schedule, buffered random masks and 1 ns timer slack. Each trial starts a fresh process, upgrades 4,096 WebSockets, warms up for two seconds including a paced primer, and measures four seconds. Four idle sessions must expire at three seconds. All 4,092 active sessions must progress. The client checks every reply through the final drain. Only replies verified by the cutoff contribute to verified throughput. CPU, latency and misses include the drain.

The diagnostic and optimized clients share the same Rill Native AOT server, with Server GC, speed optimization, output reuse, the hierarchical timing wheel and ready batch completion. The optimized comparison uses the same compiled wire protocol for Rill, Tokio and C++ epoll. The loaded client spends an extra microsecond of measured thread CPU on every arrival, including each arrival in a larger group. The client and server contend for the same CPU budget.

The [pause fixture](../benchmarks/Rill.Benchmarks/RecoveryProbe.cs) runs only in the diagnostic build. Every 250 ms, starting at 125 ms, a group whose last deadline falls in a 2 ms pause waits until its end. The arrival clock keeps running. Groups already in progress can finish. If a sender is already behind, the scheduled pause can pass without another sleep. Every update intended for the paused interval is checked for early dispatch. Each measured run covers 16 such intervals.

```text
intended arrival time ──────────────────────────────────────────────────►
                  105 ms           125 ms 127 ms            147 ms
                     ├── before ──────┤ hold ├── after ────────┤
                     ◄──── 20 ms ────►◄ 2 ms►◄──── 20 ms ────►
```

Miss counts before and after a pause use disjoint cohorts of updates with the same size. Both exclude the updates due during the pause. At 315K/s there are 100,800 updates on each side across the sixteen intervals and 10,080 inside. At 150K/s those counts are 48,000 and 4,800 respectively. The unpaused control uses exactly the same time boundaries. When a trial is already overloaded and almost every arrival misses, the count has little room to rise.

The [phase probe](../benchmarks/Rill.Benchmarks/SenderGaps.cs) samples the Linux thread CPU clock, context switches and runnable delay from `/proc/thread-self/schedstat` at phase boundaries spaced at least 100 µs apart. Every phase of 500 µs or longer after startup has a counter bracket. A bracket can include earlier work and sampling overhead. A voluntary switch during verification is consistent with a blocking receive. Runnable delay counts time a thread was ready to run. Subtracting both from elapsed time cannot reliably reconstruct time asleep. The CPU and scheduler counters cover different boundaries. The probe changes the measured workload, so its records stay separate.

## Reproduce

Use the [workflow](../.github/workflows/independent.yml) with the recovery study. For a local Linux run, use the same matched Nettle build, publish the speed-optimized Rill AOT peer and run the matched protocol checks from that workflow. Then run one study at a time.

```sh
bash scripts/compare-independent.sh recovery
node scripts/recovery-report.mjs artifacts/independent-recovery
node scripts/blind-baseline-report.mjs artifacts/independent-recovery/blind --require-repeatable
```

The runner first checks the [actual comparison binaries](../scripts/blind-baseline.sh) in eight blinded pairs. It rechecks their hashes after the rotation. The [report](../scripts/recovery-report.mjs) verifies the complete order, each sender’s group counts, expansion limits, delivered totals, phase counts and release windows. CI regenerates reports even when the baseline fails. The last command returns failure if any pair exceeds its variation budget or any trial delivers less than 99% by cutoff.
