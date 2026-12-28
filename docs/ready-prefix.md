# Poll storage and dispatch cost

The two experiments below changed one thing at a time. [Dispatch replay and TCP](https://github.com/davidfowl/rill/actions/runs/52272794160) compared the owner FIFO with the linked queue. [Fixed stack bounds](https://github.com/davidfowl/rill/actions/runs/52273815791) then held that FIFO constant. Both used the Linux epoll path before the [completion backend changes](completions.md). The measured revisions and executable hashes are in each manifest.

**The replay shows a smaller dispatch cost. TCP results are mixed.** The [blind control](repeatability.md) found wide latency spreads between identical executables. The TCP medians here describe the runs. They do not establish a speedup.

## Stack capacity and poll limit

The worker reserves its tags once at the validated maximum of 64. Its active slice sets the kernel limit, which may be as small as one. A small batch now uses the same stack space as a large batch. No allocation length comes from configuration or a virtual call. The byte count in the table covers the two worker spans, excluding ordinary locals, alignment and the call frame.

| Worker | Tags | Native scratch | Total bytes |
|---|---:|---:|---:|
| Linux x64 epoll | 512 | 768 | 1,280 |
| Linux Arm64 epoll | 512 | 1,024 | 1,536 |
| macOS kqueue | 512 | 2,048 | 2,560 |
| WSAPoll, IOCP or io_uring | 512 | 0 | 512 |

A listener reserves a single 8-byte tag and at most 32 bytes of native scratch. Pollers still check the supplied range before passing it to the kernel. See [ownership and layout](wait-storage.md) for the ABI differences. [Burst tests](../tests/Rill.Tests/Tests.cs) check the first return against the configured limit and cover one, eight and 64 events.

In the [x64 Native AOT listing](../benchmarks/results/poll-constants/x64/stack-code.txt) the worker uses immediate stack adjustments of `0x200` and `0x300`. The [Arm64 listing](../benchmarks/results/poll-constants/arm64/stack-code.txt) reserves 512 bytes with a post-indexed load and subtracts `0x400` for epoll. Native method sizes below include the whole method. They are code bytes, separate from stack storage.

| Host | Worker bytes before → after | Acceptor bytes before → after | Saturated WS k/s | HTTP Gbit/s | Redis M GET/s | Idle RSS MiB at 4,096 |
|---|---:|---:|---:|---:|---:|---:|
| [EPYC 9V74](../benchmarks/results/poll-constants/x64/summary.md) | 2,164 → 2,137 | 913 → 852 | 211.30 → 212.53 | 104.82 → 104.96 | 3.18 → 3.18 | 6.16 → 6.14 |
| [Neoverse N2](../benchmarks/results/poll-constants/arm64/summary.md) | 2,576 → 2,500 | 1,016 → 900 | 249.47 → 258.53 | 94.05 → 93.61 | 3.12 → 3.16 | 5.66 → 5.65 |

## Use the tag buffer until the next poll

The [worker](../src/Rill/Scheduler.cs) can compact live tags into an ordered list of slot IDs when a private level-triggered Balanced poll returns into an empty protocol queue with `FinishReadyBatch` enabled. It marks each slot queued before another notification can see it. A stale generation contributes nothing. A duplicate retains the first position.

```mermaid
flowchart LR
    P[Poll result] --> V[Validate and coalesce]
    V --> F[Unconsumed prefix in tag span]
    A[Admissions and yields] --> L[Linked tail]
    T[Timer] --> M{Already queued?}
    M -->|yes| B[Mark timer ready in place]
    M -->|no| L
    F -->|first| S[One service turn]
    L -->|after prefix| S
    S --> D[Check timers and admissions]
    D -->|prefix empty and poll due| P
```

The queue depth includes both parts. No wait can overwrite the unconsumed prefix. A yielded continuation joins the tail behind every ready socket. Stealable queues and other poll modes retain the linked path. [ReadyPrefix.tla](../model/ReadyPrefix.tla) checked 49 distinct states, including rejection of a deliberately reversed dequeue order in the negative control.

## Isolated dispatch replay

The [probe](../benchmarks/peers/DispatchReplay.cs) substitutes a fixed event source and a checked service turn in private builds. It first checks duplicate and stale cookies, a timer that merges with a queued connection, an admission and a yield. Timed streams cycle through 4,096 shuffled slots. Each process warms up, checks for zero new worker allocations, then measures five blocks of 1,048,576 turns per batch size. Six process pairs alternate order under each of .NET 11 JIT with tiering disabled and speed-optimized Native AOT. All 216 paired process medians across the three hosts and six batch sizes favored the prefix. Batch sizes within a process share conditions.

| Host | AOT ns/turn, one event | AOT ns/turn, 16 events | Paired TCP saturation k/s | Scheduled p99 ms at 315K/s |
|---|---:|---:|---:|---:|
| [Local 9V74 replay](../benchmarks/results/ready-prefix/local/replay.md) · [TCP](../benchmarks/results/ready-prefix/local/summary.md) | 31.03 → 27.28 | 27.32 → 20.31 | 472.64 → 466.89 | 2.145 → 0.798 |
| [EPYC 7763 replay](../benchmarks/results/ready-prefix/x64/replay.md) · [TCP](../benchmarks/results/ready-prefix/x64/summary.md) | 39.52 → 35.94 | 33.04 → 25.27 | 176.67 → 177.01 | 2,943.150 → 2,926.250 |
| [Neoverse N2 replay](../benchmarks/results/ready-prefix/arm64/replay.md) · [TCP](../benchmarks/results/ready-prefix/arm64/summary.md) | 37.38 → 34.05 | 33.07 → 26.16 | 279.12 → 266.51 | 96.611 → 116.950 |

At 16 events, saving around seven nanoseconds is small compared with several microseconds of CPU per update. No new Rill trial in either paired comparison met the combined WebSocket target with ordinary scheduled arrivals. Saturation latency starts at dispatch and cannot substitute for the scheduled result.

## Six servers on four logical CPUs

The paired runs put each sender on its corresponding worker CPU under SCHED_BATCH. The six-server runs put senders and workers in one shared four-CPU set under SCHED_OTHER, using globally shuffled connections. Every server uses the same application protocol. Four of 4,096 sessions must expire. The client verifies the reply sequence and total on every update. Per-stream TCP_INFO deltas check 22 request bytes and 18 reply bytes per update after adjusting for retransmissions.

| Rill on shared CPU set | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Verified k/s by cutoff | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| [Local 9V74](../benchmarks/results/shared315/local/summary.md) | 90.00 | 3.55 | 285.91 | 240.90 | 1,216.2 | 4.71 |
| [EPYC 7763](../benchmarks/results/shared315/x64/summary.md) | 82.49 | 2.22 | 148.36 | 130.84 | 5,543.6 | 6.22 |
| [Neoverse N2](../benchmarks/results/shared315/arm64/summary.md) | 98.79 | 2.94 | 196.86 | 168.67 | 3,377.9 | 5.65 |

All three hosts fell behind the 315K/s offer. On the local host adding at least 1 µs of sender CPU per update reduced verified throughput from 240.90K/s to 214.99K/s. The N2 moved in the opposite direction. Waiting for replies also limits the rate at which a sender can claim a new batch. Low sender CPU alone cannot rule out a client-side constraint.

Each summary includes all peers, scheduled misses, separate server and client CPU, per-sender progress checks and a separate JIT allocation control. In the local six-server run the shell stopped after the last timed trial when its script changed. All 108 trials were present. The post-run allocation probe was run separately using the same hash-verified binaries. The report validates the complete rotation. The JIT probe's worker counts and GC counts were zero on all three protocols. This observation covers its measured intervals only.

## Reproduce

Use the [matched comparison workflow](../.github/workflows/receive.yml) with the Nettle handshake and both runners. Select `prefix-both` for the fixed replay, four paired rounds and three six-server rounds. Select `constants` for the separate buffer comparison. Both choices pin the measured Rill server revisions. Select `shared315` on its own to test a working server revision. Use `node scripts/receive-report.mjs <directory>` to regenerate a TCP report and `node scripts/dispatch-replay-report.mjs <directory>` for a replay.
