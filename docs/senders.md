# What makes WebSocket sends late?

[Raw comparison](../benchmarks/results/senders/pressure.csv) · [Validated tables](../benchmarks/results/senders/summary.md) · [Instrumented trials](../benchmarks/results/senders/diagnostic.csv) · [Per-sender timings](../benchmarks/results/senders/phases.csv) · [Exploratory runs](../benchmarks/results/senders/pilots/README.md)

At 300K scheduled updates/s, letting the client sleep between groups freed **0.53 CPU cores** compared with spinning for those same groups. The Rill server consumed 1.36 cores in both cases. Even with this spare capacity the client missed 7.11% of dispatch deadlines before it started encoding the update. The experiment cannot establish independent client headroom or a 500 µs scheduled p99.

## Keep each request on the clock

The [client](../benchmarks/Rill.Benchmarks/RefreshLab.cs) assigns every fourth arrival to one sender. At 300,000 updates/s that gives each sender 13.33 µs between targets. A delayed sender still owes every update. The clock continues through stalls, masking, sends, queueing, server execution and checks of the reply. With a full window the sender must verify an older reply to make space. A late dispatch can therefore originate on either side of the socket.

All trials used one listener and four workers on CPUs 0–3, each sharing its CPU with one sender under Linux SCHED_BATCH. The VM exposed five CPUs under a shared four-CPU quota. The client opens 4,096 sessions, shuffles sockets within each worker's partition and checks the per-session sequence and running total. It allows one outstanding request per socket. Four sockets stop sending and must expire. After the last timed reply, every survivor gets a final state check and a WebSocket close. All three servers use the [same wire implementation](matched.md) and refresh deadlines on complete frames.

| Case | Outstanding slots per sender | Replies to drain | When the client can send |
|---|---:|---:|---|
| fixed | 16 | 1 | Spin until each request is due |
| full | 12 | 12 | Spin until each request is due |
| batch | 12 | 12 | Spin until the last request of this group is due |
| sleep | 12 | 12 | Sleep until the last request of this group is due |

The [grouped modes](../benchmarks/Rill.Benchmarks/ArrivalBatch.cs) still send separate masked frames on different sockets. The first request in a full group waits an extra 147 µs at 300K/s even with a perfect clock. Silent sockets take no arrival ordinal. The final partial group waits only for its last real target. Each measured dispatch must be at or after its individual target. The two lower-rate controls use 200K/s. Comparing batch with sleep isolates how the sender waits. Comparing fixed with full changes both window size and refill count.

## How much CPU did we free?

Medians from three fresh processes per row, with two seconds of warm-up and four timed seconds. These 30 trials verified 33.6 million timed updates. The Rill server used Balanced level-triggered epoll, Server GC, a hierarchical wheel and [reply buffer reuse](single-process.md#startup-and-reply-buffer-reuse). Tokio and C++ kept an output buffer per socket. Each pair shares a CPU. Results include the load generator's decisions about when to read replies.

| Client | Server | Verified in window, k/s | Client cores | Server µs/update | Send p99 µs | Scheduled p99 ms | Over budget |
|---|---|---:|---:|---:|---:|---:|---:|
| Fixed | Rill | 299.98 | 2.63 | 4.55 | 323 | 24.944 | 11.12% |
| Fixed | Tokio | 299.41 | 2.43 | 5.10 | 378 | 95.078 | 34.58% |
| Fixed | C++ epoll | 299.98 | 2.75 | 4.14 | 354 | 22.325 | 9.19% |
| Full | Rill | 299.99 | 2.64 | 4.44 | 197 | 17.114 | 8.25% |
| Batch | Rill | 299.98 | 2.63 | 4.53 | 173 | 19.503 | 14.41% |
| Sleep | Rill | 299.98 | 2.10 | 4.53 | 151 | 18.348 | 7.47% |
| Sleep | Tokio | 299.98 | 2.03 | 4.88 | 161 | 24.537 | 9.50% |
| Sleep | C++ epoll | 299.98 | 2.08 | 4.23 | 156 | 20.577 | 8.91% |

Over budget means at least 500 µs from target to checked reply. The median hides wide ranges. With sleep the three scheduled p99s for Rill were 16.702, 18.348 and 154.100 ms. The three runtimes overlap. At 200K/s the sleeping client used 1.58 cores and the server 0.93. Even then, 2.44% of updates missed the budget and scheduled p99 was 2.271 ms. Lower CPU utilization gives no guarantee that a particular sender runs when its next request is due.

## Why do a few stalls matter?

The [instrumented client](../benchmarks/Rill.Benchmarks/SenderTrace.cs) records when each sender enters a phase. All measurements are elapsed time including preemption. The send interval includes accounting, masking, randomness and TCP writes. Verification includes waiting for the FIFO head, reading and checking a frame. A separate category captures waiting for a scheduled release. The regular build compiles out the instrumentation calls.

In the fixed diagnostic, **415,437 late starts occurred in 423 runs of consecutive misses** across four senders. Of those runs, 316 began without any single interval reaching 500 µs. Just 51 began with a verification interval of at least 500 µs as the largest gap since the previous dispatch. Those 51 contained 217,723 late starts. The longest run lasted 69,248 requests on one sender. One verification interval spanned 100.15 ms. These observations do not distinguish the time waiting for the server from time a client was descheduled.

A sender with a 75K/s target accumulates 7,500 requests of debt during a 100 ms pause. If it can then sustain 85K/s, clearing that backlog takes another 750 ms. This is an illustration of recovery at 10K/s spare capacity. The trace measures consecutive misses directly.

| Eight-second diagnostic | Send, s | Verify, s | Pace, s | Other including startup, s | Worker runnable, waiting |
|---|---:|---:|---:|---:|---:|
| Fixed | 13.69 | 12.96 | 4.98 | 0.37 | 61.89% |
| Sleep | 13.19 | 12.02 | 6.45 | 0.34 | 38.93% |

The first four columns sum wall time across the four client threads. Sleeping can increase elapsed waiting time while reducing CPU use. The last column is a separate Linux measurement. The [passive sampler](../scripts/kernel-sample.mjs) reads each thread's scheduler accounting during the middle six seconds. In the [fixed trace](../benchmarks/results/senders/fixed-threads.csv) the four Rill workers spent 34.32% on CPU and 61.89% runnable waiting for a CPU. In the [sleep trace](../benchmarks/results/senders/sleep-threads.csv) the figures were 32.97% and 38.93%. Worker wait can overlap client execution. No TCP retransmissions appeared in the six namespace samples. Cgroup throttling and guest steal also varied across trials. There is no causal attribution to a particular kernel path.

## Reproduce on Linux x64

Use the [matched prerequisites](matched.md) and the same four allowed CPUs for all runs. Set FOUR_CPUS to a comma-separated list if 0,1,2,3 are unavailable. The storage build uses Git history for its reference executable.

```sh
dotnet build Rill.slnx -c Release
bash scripts/build-matched.sh
MATCH_STORAGE=1 bash scripts/build-aot.sh
node tests/pacing.mjs
node tests/matched.mjs --placed --aot-speed-reuse
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 --artifacts-path "$PWD/artifacts/sender-trace" \
  -p:DefineConstants=RILL_SENDER_TRACE -p:UseSharedCompilation=false
chrt --batch 0 bash scripts/compare-senders.sh
node scripts/sender-report.mjs benchmarks/results/senders
```

The [driver](../scripts/compare-senders.sh) uses separate binaries for the six diagnostic trials and the 30 ordinary trials. The [report](../scripts/sender-report.mjs) verifies every expected combination, arrival totals, per-session progress, time bounds and attribution of every late start back to the independent latency histogram.
