# Does the WebSocket sender have CPU to spare?

[Corrected driver](https://github.com/davidfowl/rill/commit/f9276e3e04aa0878237bac9ba169406346b7c210) · [Hosted trials](https://github.com/davidfowl/rill/actions/runs/52230405153) · [Local EPYC](../benchmarks/results/capacity/local/summary.md) · [Hosted x64](../benchmarks/results/capacity/x64/summary.md) · [Arm64](../benchmarks/results/capacity/arm64/summary.md)

**The sender cannot reliably absorb the extra CPU work at 315K/s.** Across 216 trials on three hosts, only one of the 108 trials with added work passed all three WebSocket targets. That was C++ on the local EPYC. Rill passed one of its 36 unloaded trials and none of its 36 loaded trials. No trial with disjoint CPUs passed. The alternative sender remains an opt-in diagnostic.

## How the test works

The [six-server comparison](net11.md) can tell us how busy each process was. To check whether a sender has room for more work, this study deliberately spends an extra **1 µs of thread CPU per update** on the client. Each group must already be due, and the previous group must have drained before the client spends this time. No deadline moves. At a 315K/s offer that requires at least 0.315 additional CPU seconds per second in the measured work loop to stay on time. It can replace time otherwise spent waiting.

The [thread clock](../benchmarks/Rill.Benchmarks/SenderCpu.cs) excludes time when the sender is descheduled. It includes clock reads and overshoot. The client charges only the real updates in each group, skipping silent connections and capping the final group. Each report reconciles the work with per-thread CPU and verifies that progress, deadlines and counts agree with process totals. A pass with the extra work demonstrates tolerance to that perturbation on that machine. It cannot establish that an independent remote client has spare capacity.

Each trial uses 4,096 WebSockets, 4 idle expirations, 16 FIFO slots per sender, two seconds of warm-up including 39,375 paced updates, and four measured seconds. Each session has one credit. Every reply is checked including the final drain. The server is unchanged between sender policies. Rill uses speed-optimized Native AOT with Server GC, the timing wheel, ready batch completion and reply reuse. C++ epoll and Tokio use the same shared wire code.

* **Park** reserves consecutive arrivals before sleeping until the last one is due. A delayed sender can hold work that another sender could have processed.
* **Due** waits for the last arrival, then tries to claim that group. If another sender won, the loser reserves a fresh group and waits for its deadline. Repeating the race indefinitely can starve connections.
* **Paired** pins four workers with four senders, one pair per logical CPU. Each sender visits only its worker's connections. **Separate** pins two senders and gives the server the other two CPUs, with a global shuffle. Both use SCHED_BATCH. A change of layout also changes worker count, session order and CPU sharing.

Each cell in the linked reports is a median of three fresh processes. Each trial has to exceed 300K replies/s verified by cutoff with server CPU under 4.5 µs/update and scheduled p99 under 500 µs to count as a pass. Compare policies on the same host and within a layout.

## Results for Rill

| Host | Layout | Park k/s | With extra work | Due k/s | With extra work |
|---|---|---:|---:|---:|---:|
| Local EPYC 9V74 | Paired | 314.984 | 314.980 | 314.984 | 314.984 |
| Hosted EPYC 9V74 | Paired | 226.399 | 211.297 | 226.966 | 211.589 |
| Neoverse N2 | Paired | 290.356 | 241.032 | 278.516 | 238.348 |
| Local EPYC 9V74 | Separate | 221.251 | 201.399 | 210.350 | 198.843 |
| Hosted EPYC 9V74 | Separate | 169.871 | 155.048 | 170.629 | 156.351 |
| Neoverse N2 | Separate | 186.821 | 167.232 | 188.420 | 174.362 |

On the local EPYC the paired rates hide a change in latency. With Park, scheduled p99 rose from 1.064 to 13.155 ms after adding 1.050 µs of measured client CPU per update. With Due it rose from 1.246 to 2.027 ms with 1.048 µs of extra work. Due took a median of 35,238 fallback reservations in the unloaded runs. Both policies missed the 500 µs median p99 goal.

In the disjoint runs, adding work lowered the median verified rate in all six Rill pairs. Moving the claim later showed mixed results within each placement. This comparison does not isolate a server scheduling win. At rates below the offer, many groups are already overdue when a sender becomes available, leaving little time to recover by changing the wake order.

## Why the loser gets a reservation

The [first version](https://github.com/davidfowl/rill/commit/9359572894b014fba490e761be09cf30a1a6f139) competed on every wakeup. It completed 144 high-rate trials on [EPYC 7763](../benchmarks/results/capacity/pilot-x64/summary.md) and [Neoverse N2](../benchmarks/results/capacity/pilot-arm64/summary.md). A lower arrival rate exposed a failure. Three senders shared 20,003 arrivals/s across 1,024 connections with 17 slots and seven-slot refills. A sender repeatedly lost the race while other senders processed almost all of the arrivals. The [first test](https://github.com/davidfowl/rill/actions/runs/52229691170/job/161514441698) ended with an unexpected EOF. In the [second test](https://github.com/davidfowl/rill/actions/runs/52229813398/job/161514831674), one sender processed 79,978 of 80,012 arrivals and the connection reset.

The [bounded version](../benchmarks/Rill.Benchmarks/ArrivalBatch.cs) tries a single compare-and-exchange. It takes a normal reservation on failure, so a sender cannot keep losing the same race. The [regression](../tests/pacing.mjs) requires progress across partitions with whole and partial refills. It also checks the work accounting against sender clocks. The [TLA+ model](../model/README.md#when-can-a-sleeping-sender-claim-a-group) checks unique claims, no early release and eventual completion of the finite schedule. It does not guarantee fair OS scheduling.

## Reproduce

Run the **WebSocket arrival schedules** workflow with `capacity`. The [driver](../scripts/compare-verification.sh) uses the Nettle build and speed-optimized Native AOT peer from the [workflow](../.github/workflows/arrivals.yml). On an existing build, use `bash scripts/compare-verification.sh capacity`. Recheck the records with `node scripts/verification-report.mjs benchmarks/results/capacity/local`. Each directory retains the manifest, process totals, per-sender counters and work intervals. The pilot host directories use the earlier sender, so their results cannot measure the effect of the fix on a different machine.
