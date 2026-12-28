# Does one epoll queue help two workers?

[Local x64](../benchmarks/results/paired-poll/local/summary.md) · [Hosted x64](../benchmarks/results/paired-poll/x64/summary.md) · [Hosted Arm64](../benchmarks/results/paired-poll/arm64/summary.md) · [Measured revision](https://github.com/davidfowl/rill/commit/acf71dc60af1ae3029b25ed1d2c2620a85646a42) · [Hosted runs](https://github.com/davidfowl/rill/actions/runs/52222580028)

**Keep the private poller.** Sharing readiness helped some continuous runs. Under the 315K/s arrival schedule, all nine comparisons of shared versus private polling across the three machines cost more server CPU per update and verified fewer replies by the cutoff. None of the 81 scheduled trials met the rate, CPU and latency targets together.

The [private poller follow-up](edge-prefix.md) tests the short-read hint with the same ready queue as level-triggered epoll on four workers.

## Where Tokio leads

The following are medians of three runs per cell. Throughput is thousands of verified updates/s. CPU is server µs per verified update. The scheduled columns count replies by second four. The EPYC guest has four CPUs of quota. The Xeon presents each side with two SMT siblings on **one** physical core. The N2 presents four separate cores. Compare across servers within a row.

| Guest | Load | Stock Rill k/s | Tokio k/s | C++ k/s | Rill CPU | Tokio CPU | C++ CPU |
|---|---|---:|---:|---:|---:|---:|---:|
| EPYC | Continuous | 310.19 | 308.08 | 313.35 | 4.49 | 5.53 | 4.62 |
| Xeon | Continuous | 227.99 | 208.79 | 224.67 | 7.97 | 8.78 | 7.99 |
| N2 | Continuous | 234.11 | 256.48 | 232.00 | 6.71 | 6.94 | 6.38 |
| EPYC | 315K/s | 251.53 | 209.95 | 247.71 | 4.93 | 8.09 | 5.08 |
| Xeon | 315K/s | 187.21 | 161.27 | 187.36 | 8.28 | 9.95 | 8.25 |
| N2 | 315K/s | 242.35 | 194.77 | 243.01 | 6.53 | 8.05 | 6.29 |

The local continuous ranges overlap for all three transports. On N2, Tokio completed **9.6% more** continuous updates than Rill with 1.78 versus 1.55 server cores. The sender also spent 7.70 versus 8.50 µs per update and used 1.97 versus 1.99 cores. At those costs even two fully utilized client cores could supply only about 260K/s and 235K/s respectively. This is a coupled client/server limit. The ranking alone cannot establish the servers' maximum throughput.

Stock Rill led Tokio in all three scheduled medians. The local 178 µs dispatch-to-reply p99 hides a **907.7 ms** scheduled p99. A request that waits for a full group to finish can miss its deadline before the client sends a byte. At this offer, the fastest local stock run counted 267.19K/s by second four. C++ and Rill had overlapping scheduled ranges on every host.

## What did the poller save?

Hold edge triggering and the short-read hint fixed. These rows show scheduled medians from the same diagnostic build. Waits, forwarded tags and monitor waits are per 1,000 verified updates. Arrows go from private to shared. The two rightmost columns apply to shared polling.

| Guest | Native waits | Server µs/update | Verified k/s | Forwarded | Monitor waits |
|---|---:|---:|---:|---:|---:|
| EPYC | 561.8 → 389.7 | 5.19 → 6.45 | 242.89 → 208.90 | 501.6 | 63.9 |
| Xeon | 503.6 → 346.7 | 8.14 → 8.55 | 187.68 → 183.88 | 504.7 | 66.8 |
| N2 | 537.8 → 354.4 | 6.48 → 7.43 | 236.33 → 215.58 | 500.1 | 62.9 |

The driver saved about a third of the native waits while forwarding half the events. The extra queue transfers, monitor operations and different wake timing are part of this design. Counts alone cannot separate their CPU costs. A different shared driver or migration strategy could behave differently.

* With level triggering, a worker can repeatedly collect a remote socket while its owner is busy. Even after merging 11,084 notifications per 1,000 local scheduled replies, the shared loop delivered 1,397 events and hit 397 would-block returns. Its 337.72K/s local continuous median cost 5.57 µs per update. The scheduled rate fell to 214.15K/s at 8.15 µs.
* Private edge triggering incurred one would-block return per update. The short-read hint eliminated those probes and lowered scheduled CPU cost on all hosts. Its continuous throughput median fell on all three. It did not consistently beat the stock level-triggered binary. The local diagnostic level control itself ran at 274.30K/s continuous versus 310.19K/s stock. Keep build effects and trial variability in view.
* Across 123,871,341 replies in 108 diagnostic windows, 106 recorded zero allocated bytes. Two recorded 120 bytes each, in [Xeon pair-edge continuous round 2](../benchmarks/results/paired-poll/x64/poll.csv) and [N2 pair-level scheduled round 3](../benchmarks/results/paired-poll/arm64/poll.csv). No window recorded a collection or GC pause. The samples cannot attribute the two allocations to individual call sites. Each positive control allocated 4,120 bytes. Stock Rill's continuous active RSS medians were 4.51, 5.99 and 5.30 MiB on EPYC, Xeon and N2 respectively.

## Did the counters match the syscalls?

The [local strace pass](../benchmarks/results/paired-poll/local/summary.md#server-strace-with-continuous-refills) reuses the server binaries above. It uses the [updated client](../benchmarks/results/paired-poll/local/tracer.txt) with a fix for interrupted connections during setup. One 1.5-second attachment per server during continuous refills counts completed calls across its threads. Each rate below is per 1,000 successful 18-byte sends.

| Server | Successful 22-byte receives | Empty receives | Epoll waits | Futex calls |
|---|---:|---:|---:|---:|
| Stock Rill | 1,000 | 0 | 232.5 | 0 |
| Tokio | 1,000 | 0 | 48.5 | 33.6 |
| C++ epoll | 1,000 | 0 | 244.8 | 0 |
| Rill edge | 1,000.1 | 1,000.1 | 204.9 | 0 |
| Rill short | 1,000 | 0 | 216.6 | 0 |
| Rill pair-short | 1,000 | 0 | 227.8 | 2.9 |

No server made an epoll_ctl call in its sampled interval. The edge probe really did issue a second recvfrom that returned EAGAIN. The short-read path removed it. The shared short-read driver made slightly **more** waits per reply under tracing, reversing the untraced ordering. Stopping threads at syscall boundaries changes which sockets are ready together. Use the untraced counters for the scheduling comparison. A monitor wait can complete without a kernel futex call, and a futex call can return without sleeping. Neither number measures time waiting.

## What changes

In the [CPU profiles and strace study](tokio-cpu.md), Tokio collected more ready streams per syscall. Its Linux runtime can share one I/O driver across workers. Rill normally has a poller per worker with a fixed owner per stream under the balanced policy. This experiment changes who can **collect** readiness. The same home worker still runs each protocol, applies backpressure and owns each deadline. Tokio can also move work between threads. We leave that variable alone.

```mermaid
flowchart LR
  subgraph Private
    A[epoll A] --> U[Worker A]
    B[epoll B] --> V[Worker B]
  end
  subgraph Shared
    P[One epoll fd] --> D[Either worker waits]
    D -->|Local generation tag| L[Own ready queue]
    D -->|Foreign generation tag| Q[Bounded inbox]
    Q -->|Wake peer| R[Peer ready queue]
  end
```

The [shared poller](../src/Rill/PairedPoll.cs) elects one driver under a lock, releases the lock across the syscall, then publishes a batch before another worker can poll. Each inbox uses a FIFO of slot indices and a pending tag per slot. Repeats for a generation preserve terminal events. A new generation replaces an old pending tag. The two inboxes cost 24 bytes per configured slot in total, plus array headers. With 4,096 slots that is 96 KiB even if no connection is active.

An earlier timer or admission wakes the driver through eventfd. The peer can wait on a monitor, with a flag to remember a wake between checking work and sleeping. The monitor timeout rounds up to milliseconds. A wake can arrive earlier. The [TLA+ model](../model/PairedPoll.tla) checks driver exclusion and eventual delivery under weak fairness. [Socket tests](../tests/Rill.Tests/PairedPollTests.cs) exercise stalled callbacks, FIN with unread data, fragmented frames, timers, slow readers and connection churn. This two-worker Linux experiment requires the RILL_POLL_PAIR build symbol. It adds no public configuration.

## Separate the trigger from ownership

| Private | Shared | Read behavior |
|---|---|---|
| level | pair-level | Persistent level readiness. Return after a complete reply with no buffered input. |
| edge | pair-edge | Edge readiness. Continue until would-block or yield a runnable turn at the work budget. |
| short | pair-short | Edge readiness with a positive short TCP read as a hint that the stream was drained. |

The [short-read path](../src/Rill/Transport.cs) follows the idea in [Tokio's PollEvented](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/io/poll_evented.rs#L172-L221) and [epoll(7)](https://man7.org/linux/man-pages/man7/epoll.7.html). It handles buffered frames and outstanding writes first. It only skips the final read probe for this turn. A full read still requires draining or yielding. FIN, hangup, errors and priority data disable the shortcut for that connection. It is specific to stream reads. A short TCP read says nothing about whether the application frame is complete.

## Method

All servers run the [same native wire logic](../benchmarks/peers/matched/wire.c) through their respective transports. These measurements isolate scheduling and I/O. They do not price the full C# WebSocket parser. Two workers share a two-CPU mask. Two senders share a disjoint two-CPU mask on the same Linux guest. Each sender has 16 credits, at most one per connection. The sender verifies every running total and sequence before restoring credit. Four of the 4,096 shuffled connections must expire on a three-second idle timer.

Each host rotates nine profiles through two workloads in three rounds, with new server processes, two seconds of warm-up and a four-second measurement window. The stock Native AOT speed build, Tokio and C++ epoll provide uninstrumented comparisons. The six experimental profiles use a separate speed build. Both Rill builds use server GC, the timing wheel and full ready batches. Compare level with stock to gauge the combined effects of the diagnostic build and run variability.

* Continuous refills restore one credit at a time. The measured rate includes the short final drain.
* At 315K scheduled arrivals/s the sender refills a full group. A 39,375-update primer precedes measurement. Count only replies verified by second four for throughput. Charge CPU for all 1,260,000 updates including drain. Scheduled p99 includes waiting for a sender. Dispatch-to-reply p99 excludes that wait.

The client parks both senders around the counter snapshots. The report checks byte deltas against 22 bytes in and 18 bytes out per verified update. Wait counts entries to the native poller. A compatibility fallback from epoll_pwait2 to epoll_wait can issue two syscalls in one entry. Poll counters include all worker visits, including those that only collect inbox work. Neither count measures cycles. The GC sample covers managed allocations in the instrumented server process. RSS after traffic includes native memory and differs from idle RSS.

## Repeat on Linux

Install the [matched peer prerequisites](../.github/workflows/paired-poll.yml) and allow four logical CPUs. The script selects the first four in the affinity mask. Set FOUR_CPUS to choose the two client CPUs followed by the two server CPUs. Inspect the recorded core topology before comparing hosts.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
bash scripts/compare-paired-poll.sh
bash scripts/trace-paired-poll.sh artifacts/paired-poll
node scripts/paired-poll-report.mjs benchmarks/results/paired-poll/local
```

The harness checks HTTP, Redis and WebSocket interoperability for each mode before measuring WebSockets. Fresh output goes under artifacts/paired-poll with a unique suffix if needed. Pass that directory to the optional [trace script](../scripts/trace-paired-poll.sh) on Linux hosts that allow strace to attach to the benchmark child. It verifies the server hashes and writes a separate report under the study directory. The archive retains all rows including slow trials, CPU placement, tool versions and binary hashes. The [report](../scripts/paired-poll-report.mjs) recomputes medians and verifies the trial matrix.
