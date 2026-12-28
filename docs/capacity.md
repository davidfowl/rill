# Does the WebSocket sender have CPU to spare?

[Corrected driver](https://github.com/davidfowl/rill/commit/f9276e3e04aa0878237bac9ba169406346b7c210) · [Hosted trials](https://github.com/davidfowl/rill/actions/runs/52230405153) · [Local EPYC](../benchmarks/results/capacity/local/summary.md) · [Hosted x64](../benchmarks/results/capacity/x64/summary.md) · [Arm64](../benchmarks/results/capacity/arm64/summary.md)

**Client headroom depends on the host and placement.** In the first 216 trials, only one of the 108 trials with added work passed all three WebSocket targets. That was C++ on the local EPYC. Rill passed one of its 36 unloaded trials and none of its 36 loaded trials. No trial with disjoint CPUs passed. The [timer slack follow-up](#linux-timer-slack) found a paired Neoverse V3 guest where all three servers passed every loaded trial.

## How the test works

The [reply-order follow-up](independent-replies.md) repeats the extra CPU work with a client that can verify independent sockets out of order. It also splits server and client costs into user and kernel time against the four-CPU budget.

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

## Linux timer slack

[Sender implementation](https://github.com/davidfowl/rill/commit/bbaa8161fe3d652cc7b89a7dbc5ca9800286eb97) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52236073971) · [Local x64](../benchmarks/results/slack/local/summary.md) · [Hosted x64](../benchmarks/results/slack/x64/summary.md) · [Arm64](../benchmarks/results/slack/arm64/summary.md)

At 315K/s, groups of 16 are due about **50.8 µs** apart across the four senders. Linux can coalesce wakeups for a sleeping thread within its [timer slack](https://man7.org/linux/man-pages/man2/PR_SET_TIMERSLACK.2const.html). That tolerance applies to nanosleep. It gives no upper bound on time waiting for the CPU after the timer expires.

This follow-up uses Park with four pinned worker and sender pairs. It compares 50,000 ns with 1 ns on each dedicated sender thread. The sender reads the inherited setting, sets its own slack and checks the result before warm-up. The server, connection timers and arrival schedule stay unchanged. Every mode runs with and without the same extra client work. The raw records include the settings for every sender.

All 432 sender threads inherited 50,000 ns. The table shows Rill medians over three trials. Rates count thousands of replies verified per second by the four-second cutoff. Latency and CPU include the drain. The two p99 columns use the original arrival deadlines. Each pass count covers three unloaded and three loaded trials together.

| Host | Slack ns | Unloaded k/s | Loaded k/s | Unloaded p99 µs | Loaded p99 µs | Loaded server CPU µs | Passes |
|---|---:|---:|---:|---:|---:|---:|---:|
| Neoverse V3 | 50,000 | 314.988 | 314.984 | 198 | 215 | 2.91 | 6/6 |
| Neoverse V3 | 1 | 314.992 | 314.988 | 146 | 165 | 2.91 | 6/6 |
| Local EPYC 9V74 | 50,000 | 314.984 | 314.980 | 1,745 | 775 | 3.75 | 2/6 |
| Local EPYC 9V74 | 1 | 314.988 | 314.984 | 476 | 1,287 | 3.60 | 2/6 |
| Hosted EPYC 9V45 | 50,000 | 257.224 | 229.827 | 887,600 | 1,436,200 | 7.24 | 0/6 |
| Hosted EPYC 9V45 | 1 | 243.034 | 226.123 | 1,167,400 | 1,516,700 | 7.22 | 0/6 |

**V3 had measurable reserve in this layout.** The client absorbed 1.015 µs of additional measured work per update. With 1 ns slack its process CPU rose from 3.22 to 4.38 µs/update. Unloaded dispatch p99 fell from 104 to 54 µs when tightening slack, while dispatch-to-verification p99 moved from 95 to 93 µs. C++ and Tokio saw nearly the same change. The tighter slack also left a small tail of late replies. The median percentage at least 500 µs late went from 0.05% to 0.06% for Rill.

The local EPYC's loaded p99 ranged from 492 to 13,405 µs with 50,000 ns slack. On the hosted EPYC even the unloaded rate was below the offer. At 50,000 ns the median server and client CPU costs there add to 15.45 µs per update. Sustaining 315K/s at those costs would take about 4.87 logical CPUs, above the four available. A smaller sleep tolerance cannot recover that deficit. Keep the setting as an opt-in pacing experiment. This experiment measures the joint capacity of two processes sharing CPUs on loopback.

To run this control, choose `slack` in the workflow below or run `bash scripts/compare-verification.sh slack`. Regenerate the local report with `node scripts/verification-report.mjs benchmarks/results/slack/local`.

## Reproduce

Run the **WebSocket arrival schedules** workflow with `capacity`. The [driver](../scripts/compare-verification.sh) uses the Nettle build and speed-optimized Native AOT peer from the [workflow](../.github/workflows/arrivals.yml). On an existing build, use `bash scripts/compare-verification.sh capacity`. Recheck the records with `node scripts/verification-report.mjs benchmarks/results/capacity/local`. Each directory retains the manifest, process totals, per-sender counters and work intervals. The pilot host directories use the earlier sender, so their results cannot measure the effect of the fix on a different machine.
