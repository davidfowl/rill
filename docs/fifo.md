# When the oldest WebSocket reply is late

**A wider FIFO can reduce dispatch delay while making verification slower.** On x64, increasing the limit from 16 to 64 cut median dispatch p99 from 42.71 ms to 18.15 ms. The p99 after dispatch rose from 185 to 628 µs. Letting the queue grow only when a reply was missing kept post-dispatch p99 at 316 µs. None of these policies established enough client headroom to measure 300K/s at a 500 µs end-to-end p99. The default generator is unchanged.

[Six transports on Arm64](../benchmarks/results/fifo/arm64/summary.md) · [x64 control](../benchmarks/results/fifo/x64/summary.md) · [Client](../benchmarks/Rill.Benchmarks/RefreshLab.cs) · [Earlier comparison](arrivals.md)

## A bounded choice at the head of the queue

A WebSocket sender can stall while checking the previous reply. At 300K scheduled updates per second, a 1 ms pause leaves 300 arrivals for the two senders to handle. A second sender can claim some of that work. If both stall, a burst of late requests follows.

The [driver](../scripts/compare-arrivals.sh) compares three FIFO policies. All three use the same schedule, groups of eight after the initial fill, fresh masks, one TCP write per request in the usual case and one outstanding update per session. Both senders claim ordinals from the same counter. A group starts only when its last member is due. Every update keeps its own original deadline.

| Policy | Initial slots | Limit | After a group |
|---|---:|---:|---|
| Short | 16 | 16 | Check the oldest eight positions before refilling |
| Wide | 64 | 64 | Check the oldest eight positions before refilling |
| Elastic | 16 | 64 | Probe the oldest replies until eight positions remain or one is incomplete |

```mermaid
flowchart TD
    A[Send due group] --> B{More than eight pending?}
    B -->|Yes| C{Oldest reply complete?}
    C -->|Yes| D[Verify sequence and total]
    D --> B
    C -->|No| E{Room for another group?}
    E -->|No| F[Wait for enough replies]
    E -->|Yes| G[Claim next group]
    F --> G
    B -->|No| G
    G --> H[Wait for last target]
    H --> A
```

Elastic uses Linux `MSG_DONTWAIT` for the probe. A partial 18-byte frame stays in one buffer on the sender. The next read resumes that frame. Only the head can be partially read. The cap never exceeds the number of sockets owned by a sender, so it cannot lap a connection and issue a second update on it. At the end the client drains all replies, verifies state and closes every active session. A [TCP test](../tests/Rill.Tests/Tests.cs) splits the header and payload across writes and checks both the next probe and a forced drain.

The CSV records completed probes in `early_reads` and incomplete probes, including short reads, in `early_empty`. In elastic mode `fallbacks` counts occasions when a probe missed and the client needed to make room. A reply can arrive before a forced read starts. These counts do not measure time asleep.

## Timed trials

Every trial uses fresh processes, a two-second warm-up, four measured seconds, disjoint client and server CPU pairs and Linux SCHED_OTHER. Four of 4,096 globally shuffled sessions must expire. Rill uses speed-optimized Native AOT with Server GC, a timing wheel, reply reuse and ready batch completion. The comparison precedes the [dequeue change](dequeue.md). Both sides of every timed comparison run without the phase sampler.

These are Rill medians of three trials. The first five measurements use 300K arrivals/s. Progress compares the least and most active sessions. The final two columns use a 360K/s offer and count replies verified by four seconds. Every late reply still enters the latency and CPU measurements.

| Machine | FIFO | Dispatch p99 µs | Send p99 µs | Scheduled p99 µs | Server µs/update | Progress | Verified k/s at 360K | Scheduled p99 µs at 360K |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Arm64 | short | 783800 | 148 | 783900 | 6.77 | 97.3% | 243.680 | 1911700 |
| Arm64 | wide | 973100 | 690 | 973600 | 6.97 | 98.0% | 252.333 | 1671200 |
| Arm64 | elastic | 796000 | 163 | 796100 | 6.80 | 98.6% | 255.526 | 1575900 |
| x64 | short | 42706 | 185 | 42788 | 4.22 | 98.6% | 358.270 | 55731 |
| x64 | wide | 18149 | 628 | 18554 | 3.86 | 98.0% | 357.241 | 47242 |
| x64 | elastic | 33781 | 316 | 34108 | 4.02 | 96.3% | 358.066 | 43570 |

Dispatch delay runs from scheduled time to encoding. Send latency includes masking, sending, server work and checking the reply. The two p99s can describe different requests. With 64 pending positions and equal shares of the 300K/s offer, refilling eight and leaving 56 in flight puts about 373 µs between sending an update and reaching the front of the FIFO. A deeper queue can consume most of the latency budget even if the replies are immediately available.

The Arm64 guest used Neoverse N2 cores. With a short FIFO and no rate limit, Tokio had the highest throughput median at 244.41K/s. Rill reached 229.56K/s and C++ epoll reached 221.49K/s. None of the six server and client pairs reached the offered rate consistently. When Rill used an elastic FIFO at 300K/s, the client used 1.99 cores. It verified 250.61K/s before the cutoff and the server used 6.80 µs per update. This machine could not separate server capacity from client capacity at the target rate.

On x64 the wide FIFO had the lowest scheduled p99 at 300K/s. Its median latency **after dispatch alone** reached 628 µs. The elastic version checked a median 1,198,405 updates by probe out of 1.2 million and forced a drain 406 times. All nine 300K/s trials and all nine 360K/s trials missed the scheduled p99 budget. At saturation the same pair verified a median 398.85K/s with 3.72 µs server CPU per update and 223 µs p99 from dispatch.

## What happened during long intervals?

[Arm64 phases](../benchmarks/results/fifo/arm64/phases.csv) · [Arm64 counters](../benchmarks/results/fifo/arm64/gaps.csv) · [x64 phases](../benchmarks/results/fifo/x64/phases.csv) · [x64 counters](../benchmarks/results/fifo/x64/gaps.csv)

The [diagnostic client](../benchmarks/Rill.Benchmarks/SenderGaps.cs) records wall time per phase. At a phase boundary at least 100 µs after the previous sample, it checks the Linux thread CPU clock, runnable delay in `/proc/thread-self/schedstat` and voluntary and involuntary context switches with `getrusage(RUSAGE_THREAD)`. A phase lasting 500 µs or longer triggers such a sample. The start barrier has no earlier counter sample. The report counts it separately.

The interval between samples can include preceding work, preemption inside a probe and the probes themselves. The bracket column includes that extra time. Kernel counters update at different points. A voluntary switch is consistent with waiting for a reply, but cannot identify what the other process was doing. The trace can perturb scheduling. Compare it only with other traced rows.

Across the three x64 short FIFO traces, 202 of 217 long verification intervals included a voluntary switch. The brackets covered 310.60 ms, with 46.45 ms of client CPU and 27.70 ms of runnable delay. The 135 long sends showed a different pattern. Their brackets contained 179.27 ms of CPU in 185.20 ms, with just six showing a voluntary switch. The send phase includes encoding, mask generation and the TCP send.

The [phase trace](../benchmarks/Rill.Benchmarks/SenderTrace.cs) groups consecutive late dispatches by their first miss on each sender. Among 1,366,676 late starts with the short FIFO on x64, 26.32% belonged to streaks that began after a long verification interval and 27.87% after a long send. Another 42.50% began without any single phase lasting 500 µs. This classification locates the preceding delay. It cannot assign every late update to a particular system call.

On Arm64 all 18 diagnostic sender traces began missing dispatch deadlines during the first pacing interval. None recovered before the end. Long verification intervals still fell from 80 with the short FIFO to 31 with the elastic one. The two-second warm-up runs unpaced, so the initial paced group can include first-use costs. Attributing the entire backlog to that one interval would be misleading. A useful follow-up is to warm the pacing path itself and sweep the offered rate below saturation to find the point where dispatch delay stops recovering.

The [rate sweep](rates.md) exercises the paced path during warm-up and measures how much work has yet to reach the wire every 250 ms.

## Reproduce

Use [the measured revision](https://github.com/davidfowl/rill/commit/85b4f7f300ec9073f2811586125e24fd9c5e05e9) and the [matched build instructions](../benchmarks/peers/README.md) with Nettle and at least 4,200 file descriptors per process. The [manual workflow](../.github/workflows/arrivals.yml) offers the `fifo` study. It builds the client, peers and optimized Rill server. With the same binaries, run `bash scripts/compare-arrivals.sh fifo` for six transports or `STUDY=client bash scripts/compare-arrivals.sh fifo` for Rill alone. Rebuild either table using `node scripts/fifo-report.mjs benchmarks/results/fifo/arm64` or the x64 path.

[Arm64 run](https://github.com/davidfowl/rill/actions/runs/52181974782) · [Arm64 build details](../benchmarks/results/fifo/arm64/manifest.txt) · [Arm64 trials](../benchmarks/results/fifo/arm64/pressure.csv) · [x64 build details](../benchmarks/results/fifo/x64/manifest.txt) · [x64 trials](../benchmarks/results/fifo/x64/pressure.csv)
