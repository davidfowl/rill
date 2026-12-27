# Dispatching a WebSocket update

**Keep the existing FIFO.** Reusing the poll buffer cut WebSocket CPU per update in all four Neoverse N2 pairs. A second rotation on Neoverse V3 split two pairs each way. The small, inconsistent savings do not justify maintaining two ways to queue ready connections. The experiment remains reproducible from the archived revision.

[Paired results](../benchmarks/results/ws-turn/paired/summary.md) · [Raw WebSocket trials](../benchmarks/results/ws-turn/paired/pressure.csv) · [HTTP and Redis](../benchmarks/results/ws-turn/paired/network.csv) · [Memory](../benchmarks/results/ws-turn/paired/resident.csv) · [Builds](../benchmarks/results/ws-turn/paired/manifest.txt) · [Run](https://github.com/davidfowl/rill/actions/runs/52173288499)

## Why test the queue?

The [dequeue experiment](dequeue.md) keeps this FIFO and measures the cost of looking up the same connection twice on one turn.

The [C++ peer](../benchmarks/peers/cpp/peer.cc) puts a stable client pointer in the epoll cookie. It services each returned event directly and checks timers between batches. [Rill](../src/Rill/Scheduler.cs) validates a slot number and generation, checks timers between turns and merges a timer wake with any queued turn for the same connection. These guarantees matter when slots are reused or a protocol yields.

On a Neoverse N2, the [initial profile](../benchmarks/results/ws-turn/profile/summary.md) found `NotifyOwned` at 107 of 1,092 and 62 of 755 sample locations. This includes any inlined work such as slot validation and queue insertion. The two Rill processes used 0.704 and 0.711 µs of user CPU per update. The C++ processes used 0.340 and 0.317 µs. Both spent more than 5 µs per update in the kernel. Even eliminating all queue overhead would leave most CPU time elsewhere.

## The experiment

The [candidate](https://github.com/davidfowl/rill/blob/50f051f548985eafa6b03dadaa89e5eb55cfbc63/src/Rill/Scheduler.cs) changes one case. A balanced worker using level-triggered epoll, connection protocols and `FinishReadyBatch` enters a poll with an empty run queue.

```mermaid
flowchart LR
    A[epoll_wait] --> B[Validate generation and mark queued]
    B -->|Baseline| C[Link slots in FIFO]
    B -->|Candidate| D[Compact IDs in the existing poll buffer]
    D --> E[Take the next ID]
    C --> E
    E --> F[Run one protocol turn]
    F --> G[Check timers and admissions]
    G --> E
    F -->|Yield| H[Append to normal FIFO]
    H --> G
```

The candidate marks all valid IDs before starting the first turn. This lets a deadline mark the same slot ready without appending a duplicate. The remaining batch counts toward queue depth for the byte budget. The worker drains those IDs before any new admission or continuation and before reusing the poll buffer. Work stealing and one-shot pollers use the existing queue.

The [Linux burst test](../tests/Rill.Tests/Tests.cs) pauses the worker while clients send. It checks that a worker timer armed by the first read runs before the second read. In a separate case 24 clients each yield and schedule an immediate bound deadline. All deadlines must fire once and the first continuation must wait for the entire first batch.

## Paired TCP trials

Each job ran four rounds on one Linux Arm64 VM. Compare the two builds within a job. The [driver](../scripts/receive-lab.sh) builds two speed-optimized Native AOT servers with Server GC from the same tree, changing only `Scheduler.cs`. Four logical CPUs each host a worker and a sender under SCHED_BATCH. The client and server share CPU time. Rill, Tokio and C++ use the same compiled application protocol and Nettle handshake. The benchmark runs without the sampler. The active workloads warm up for two seconds and measure four seconds. The memory run samples Linux smaps after idle connections settle for 500 ms. The order rotates to balance position and predecessor.

### First rotation on Neoverse N2

| Median of four trials | Baseline | Candidate | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 101.62 | 101.63 | 101.94 | 102.61 |
| Redis M GET/s | 3.40 | 3.69 | 3.44 | 3.57 |
| WebSocket k/s | 287.07 | 319.39 | 286.04 | 318.54 |
| Server µs/update | 5.64 | 5.55 | 5.73 | 5.37 |
| User µs/update | 0.71 | 0.67 | 0.94 | 0.33 |
| Kernel µs/update | 4.92 | 4.86 | 4.84 | 5.04 |
| Client µs/update | 8.25 | 6.98 | 8.20 | 7.17 |
| Send p99 µs | 256 | 233 | 255 | 239 |
| Scheduled p99 ms at 300K/s | 153.964 | 147.469 | 238.950 | 38.409 |
| Idle RSS MiB at 4,096 | 5.41 | 5.41 | 9.14 | 6.78 |

At saturation the candidate used less server CPU in all four pairs. CPU fell by 0.6–2.4% per verified update. The WebSocket throughput changes were −16.1%, +18.8%, +2.9% and +22.1%. The candidate and C++ medians are within 0.3% of one another. The ranges overlap. The client used more CPU per update than the server, and the two shared four cores.

The candidate’s 233 µs send p99 at saturation measures from dispatch to verification. At 300K scheduled arrivals per second, median p99 was 147.469 **ms** from intended arrival. The client took 147.260 ms at p99 just to dispatch. Every server missed the scheduled latency target on this runner. No Rill trial met the 4.5 µs server CPU budget or sustained 4M GETs/s.

### Second rotation on Neoverse V3

[Summary](../benchmarks/results/ws-turn/repeat/summary.md) · [WebSocket trials](../benchmarks/results/ws-turn/repeat/pressure.csv) · [HTTP and Redis](../benchmarks/results/ws-turn/repeat/network.csv) · [Memory](../benchmarks/results/ws-turn/repeat/resident.csv) · [Builds](../benchmarks/results/ws-turn/repeat/manifest.txt) · [Run](https://github.com/davidfowl/rill/actions/runs/52174555376)

| Median of four trials | Baseline | Candidate | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 140.59 | 140.90 | 140.54 | 141.40 |
| Redis M GET/s | 9.02 | 8.98 | 9.08 | 9.32 |
| WebSocket k/s | 627.19 | 620.37 | 603.06 | 656.43 |
| Server µs/update | 2.99 | 3.00 | 3.14 | 2.76 |
| User µs/update | 0.41 | 0.42 | 0.61 | 0.25 |
| Kernel µs/update | 2.57 | 2.58 | 2.53 | 2.51 |
| Client µs/update | 3.35 | 3.43 | 3.47 | 3.32 |
| Send p99 µs | 127 | 127 | 133 | 122 |
| Scheduled p99 ms at 300K/s | 8.857 | 0.261 | 7.459 | 0.255 |
| Idle RSS MiB at 4,096 | 5.41 | 5.42 | 9.14 | 6.78 |

On V3 the candidate won two WebSocket throughput pairs and lost two. Its median server CPU cost was 3.00 µs per update against 2.99 µs for the baseline. Both builds met all saturation thresholds in every round. C++ led all three throughput medians. Rill used the least idle memory.

At 300K scheduled updates/s, the candidate met the 500 µs scheduled p99 target three times. The baseline met it twice. The individual p99s were 257, 726, 256 and 264 µs for the candidate and 258, 24,569, 17,453 and 260 µs for the baseline. In the two baseline misses, dispatch delay alone exceeded 17 ms at p99. C++ met the target in all four rounds. The candidate's better median deserves a test with the clients on separate CPUs.

Each job also runs a [separate JIT control](../benchmarks/results/ws-turn/repeat/allocations.csv) after the rotation. Both workers reported zero managed bytes on all three warmed workloads. The positive controls each reported 4,120 bytes. This control runs the checkout's sample protocols on eight clients. It cannot establish zero allocation throughout the 4,096-session Native AOT run.

## Reading the profiles

The profiler measured the [baseline](https://github.com/davidfowl/rill/actions/runs/52172804710) and [candidate](https://github.com/davidfowl/rill/actions/runs/52173675323) in separate jobs. Each job samples Rill, C++, C++ and Rill in that order, using one sampling interval per pair. Only the paired TCP trials compare scheduler performance on a single machine.

In the [candidate profile](../benchmarks/results/ws-turn/candidate/summary.md), `QueueReady` appeared in 81 of 1,521 Rill samples (5.3%). The worker loop appeared in another 82. Some work moved into that loop. Even the unchanged C++ peer varied from 0.317–0.340 µs of user CPU per update in the first job to 0.419–0.441 µs in the second. Both jobs reported Neoverse N2 cores. Comparing sample shares across these jobs cannot isolate the effect of the queue.

The [Linux sampler](../benchmarks/peers/matched/sample.c) is linked into a diagnostic copy of the common protocol library. It records the interrupted instruction pointer and a monotonic timestamp. The [symbolizer](../scripts/leaf-profile.mjs) selects samples inside the eight-second measurement window, excluding startup, warm-up and shutdown. It uses the nearest preceding text symbol for the executables and protocol. The sample archive contains aggregated counts.

The process timer advances on user CPU. Signal delivery can coalesce, interrupt another thread or land just after a system call. A sample in `send` or `recv` cannot identify a kernel function. Kernel time here is total process CPU minus user CPU. Use sample fractions to choose what to test. A paired trial measures the effect of the change.

## Reproduce on Linux

Use a full checkout with the [matched prerequisites](../benchmarks/peers/README.md), `nettle-dev`, four allowed logical CPUs and at least 4,200 file descriptors per process. The manual workflows are **Matched transport comparison** with the `turn` layout and Nettle, and **WebSocket CPU samples**. The `turn` layout reconstructs both hosts from the archived experiment. The profiler measures the checked-out revision. To repeat either profile, use the commit in that profile’s manifest.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
LAYOUT=turn bash scripts/receive-lab.sh
bash scripts/profile-turns.sh
```

Use `node scripts/receive-report.mjs benchmarks/results/ws-turn/paired` to verify the matched records. Use `node scripts/leaf-report.mjs` with either profile directory to recompute sample counts and per-update CPU.
