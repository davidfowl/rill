# How much spare capacity does the WebSocket client have?

**The Arm64 client and Rill sustained the extra 20% of offered traffic together. Dispatch jitter still exceeded the latency budget.** At 300K/s, letting either sender claim the next arrival brought median scheduled p99 down from 11,311 µs to 644 µs. Only one of three pooled runs landed below 500 µs. The fixed schedule remains the default.

[Six transports on Arm64](../benchmarks/results/arrivals/arm64/summary.md) · [Arm64 trials](../benchmarks/results/arrivals/arm64/pressure.csv) · [Rill on x64](../benchmarks/results/arrivals/x64/summary.md) · [x64 trials](../benchmarks/results/arrivals/x64/pressure.csv) · [Pilots](../benchmarks/results/arrivals/pilots)

## What changes when a sender falls behind?

The [rate sweep](rates.md) separates arrivals waiting to start from requests awaiting verification at five offered rates.

The [FIFO follow-up](fifo.md) measures how often long delays coincide with a voluntary switch, CPU use or a wait to run. It tests whether letting a sender use extra slots can reduce those delays.

At 300,000 arrivals per second there is one new arrival every 3.33 µs. Each of two sender threads owns a different 2,048 sockets. With fixed assignments, a sender delayed for 1 ms still owes its 150 updates. With pooled assignments, an available sender can claim future arrivals. Each sender updates only its own connections in the original order. A pooled schedule can favor the faster partition. Use fixed assignments when every session has its own rate contract.

The [client](../benchmarks/Rill.Benchmarks/RefreshLab.cs) limits each sender to 16 positions in a FIFO and one outstanding update per session. Each send has its own mask and TCP write. There is no application message coalescing.

| Schedule | Who gets the next arrival? | When does the client start encoding? |
|---|---|---|
| Fixed | Even ordinals to one sender, odd to the other | At each target time or later |
| Batch | Same fixed partition | Once the last active position in a refill is due |
| Pooled | The sender that claims the next ordinal | At that ordinal’s target time or later |
| Pooled batch | The sender that claims the next consecutive group of ordinals | Once the last ordinal in that group is due |

```mermaid
flowchart LR
    A[Verify eight oldest positions] --> B[Count free positions with active sockets]
    B --> C[Reserve that many arrival ordinals]
    C --> D[Wait until the last one is due]
    D --> E[Send individually into the free positions]
    E --> A
```

The two batch modes fill the initial window, verify eight positions, then refill eight while the older half stays in flight. An [idle position](../benchmarks/Rill.Benchmarks/ArrivalBatch.cs) consumes no arrival ordinal, including when the FIFO wraps. The final group is capped at the original arrival count. For a full eight-request refill at 300K/s, grouping adds at least 46.7 µs to the first fixed target or 23.3 µs to the first pooled target. Each update retains its individual timestamp. A sender can still block waiting for a previous reply.

## Separate CPU budgets

Each host uses two disjoint CPU masks. One sender is pinned to each of the first two logical CPUs. Two server workers and the server's other threads share the second pair. Both processes use Linux SCHED_OTHER. The client uses the same global shuffle for each trial. Each fresh process warms up for two seconds. Four of 4,096 WebSockets go silent and must expire after three seconds. Every active session must progress, return the expected sequence and running total on each reply, pass a final state check and close cleanly.

Every 300K/s run owes exactly 1.2 million replies in four seconds. The reserve trial raises the pooled batch offer to 360K/s, or 1.44 million replies. The harness reports how many it verified **before** the cutoff. Late work must finish and counts toward CPU and latency. The client spins while awaiting a target, so high client CPU alone cannot tell us whether it could have driven more load. Look at delay before dispatch, the reserve run and the proportion of sessions served. The overload test establishes capacity for a particular client and server together. Waiting for earlier replies still links the two.

### Arm64, Neoverse V3

[Machine and binary hashes](../benchmarks/results/arrivals/arm64/manifest.txt) · [Workflow](https://github.com/davidfowl/rill/actions/runs/52177787027)

All six transports ran in a three-round rotation on the same guest. Rill used an optimized Native AOT build with Server GC, the timing wheel, reply reuse and ready batch completion. This study used the memory-slice adapter that preceded the [array-range experiment](write-range.md). The shared native parser, Nettle handshake and state checks were the same for all six.

The first three measurements are medians at saturation. The next three are p99 from scheduled arrival through verification at a 300K/s offer, in µs. The last column counts replies verified within the four-second window at a 360K/s offer.

| Server | Saturation k/s | Server µs/update | Send p99 µs | Fixed p99 | Pooled p99 | Pooled batch p99 | Verified k/s at 360K |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 441.18 | 4.34 | 106 | 11311 | 644 | 668 | 359.992 |
| C++ epoll | 467.87 | 4.15 | 95 | 1782 | 360 | 490 | 359.992 |
| Tokio | 357.14 | 5.10 | 117 | 766 | 396 | 632 | 341.712 |
| libuv | 427.43 | 4.47 | 110 | 445 | 508 | 1108 | 359.992 |
| Netty | 330.25 | 5.65 | 188 | 19997 | 16507 | 18453 | 325.759 |
| Kestrel | 207.70 | 9.57 | 276 | 1578000 | 1705900 | 1731800 | 209.781 |

At saturation Rill met the throughput, server CPU and send-to-verification p99 targets together in two of three rounds. C++ epoll did so in all three. At 300K/s Rill used 4.98 µs of server CPU per update with fixed assignments. The senders used 1.99 cores and dispatch alone took 11,205 µs at p99. Keeping the fixed partitions and refilling eight positions at a time brought scheduled p99 down to 1,297 µs.

Pooling individual arrivals gave Rill its best median scheduled p99. Both pooled modes passed the latency target once each. The least active connection completed 99.7% as many updates as the busiest with fixed assignments and 99.0% with pooled batches. With pooled batches 1.385% of updates took longer than 500 µs from their scheduled time.

At 360K/s Rill verified 1,439,968 to 1,439,969 of the 1,440,000 updates by the cutoff. Its median dispatch p99 was 3,164 µs, send-to-verification p99 was 81 µs and scheduled p99 was 3,233 µs. All six stacks missed the scheduled latency budget in every reserve run. The next capacity test needs to separate waiting for earlier replies from delays in running a sender.

### x64, AMD EPYC 9V74

[Machine and binary hashes](../benchmarks/results/arrivals/x64/manifest.txt)

The VM exposed five logical CPUs, a four-CPU quota and shared L1 and L2 cache IDs within each selected pair. This is a separate 18-trial Rill control. At saturation the median was 314.50K/s, 4.28 µs server CPU per update and 242 µs p99 from dispatch. Two of three trials met all saturation thresholds.

| 300K/s offer | Fixed | Batch | Pooled | Pooled batch |
|---|---:|---:|---:|---:|
| Verified before cutoff, k/s | 294.466 | 288.188 | 299.940 | 299.961 |
| Dispatch p99, ms | 157.000 | 303.400 | 49.228 | 43.007 |
| Scheduled p99, ms | 157.100 | 303.400 | 49.344 | 43.091 |
| Least / most active | 99.7% | 99.7% | 98.6% | 98.0% |

Pooling groups reduced median scheduled p99 compared with fixed assignments. The client still missed the target on every run. The 360K/s reserve trial verified a median 343.051K/s by the cutoff and had 212.5 ms scheduled p99. This VM did not demonstrate spare capacity for timely arrivals at 300K/s. Percentiles are computed independently. The raw records also sum the pre-dispatch and post-dispatch intervals of the same late requests.

## Reproduce

Install the [matched dependencies](../benchmarks/peers/README.md) and `nettle-dev`. Allow at least 4,200 open descriptors per process. Use [the measured commit](https://github.com/davidfowl/rill/commit/b4a0feab10444b76676ff82d6928f4d337f794c6) to repeat this study. The [workflow](../.github/workflows/arrivals.yml) builds all six hosts and runs protocol checks. From an equivalent build run `bash scripts/compare-arrivals.sh`. Set `STUDY=client` for Rill only or `FOUR_CPUS=0,1,2,3` to choose four logical CPUs explicitly. Rebuild the checked-in reports with `node scripts/arrival-report.mjs benchmarks/results/arrivals/arm64` and the corresponding x64 path.
