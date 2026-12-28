# The cost of clearing the Linux epoll buffer

This experiment measured a per-call stack allocation. The [follow-up](wait-storage.md) moves that allocation to the event loop and removes `SkipLocalsInit`.

**Keep the smaller amount of work on each wait.** With the normal capacity of 64 events, both hosts saved 16–21 ns per call for zero, one or eight ready sockets. The candidate won all six pairs in each of those cells. That saving did not produce a consistent throughput gain on TCP. In particular, median saturated WebSocket throughput on Arm64 fell by 4.1%.

[EPYC 9V74 job](https://github.com/davidfowl/rill/actions/runs/52197660633/job/161411840993) · [Neoverse V3 job](https://github.com/davidfowl/rill/actions/runs/52197660633/job/161411841193) · [Original poller](https://github.com/davidfowl/rill/blob/16bed54c5deaec70d1626ff39d8faa8a59a2bcd7/src/Rill/Poller.cs)

## Why is there work before the system call?

The Linux poller in this experiment reserved 16 bytes per requested event on the stack. The kernel ABI packs an x64 event into 12 bytes. Arm64 uses a 16-byte stride. For the worker's 64-event batch, the original x64 Native AOT code pushed two zero words in a loop 64 times. Even a zero-timeout poll returning no events did that work.

The [candidate](https://github.com/davidfowl/rill/commit/700164da1c9b146360a8a38562c6543e01500ece) scopes `[SkipLocalsInit]` to `Epoll.Wait`. Both [epoll_wait and epoll_pwait2](https://man7.org/linux/man-pages/man2/epoll_wait.2.html) supply the first `n` records. The loop reads only each returned record's eight-byte cookie. It skips ABI padding and never reads the rest of the batch. An interrupted wait returns zero to the caller. Other failures throw. The listener and connection generation checks, the wake cookie and the poll interval are unchanged. The optimization does not apply to Windows or macOS.

## Isolating the wait

The [probe](../benchmarks/peers/PollBatch.cs) registers 64 IPv4 loopback connections and leaves one byte pending on a chosen subset. It measures zero-timeout waits with different output capacities and different counts of readable sockets. The count must match on every call. After each block the probe checks the returned cookies for duplicates and confirms that the unused output still contains its sentinel. A second check combines a signal with a 999 µs timeout when there is room for the wake record.

Each host ran six pairs of Native AOT processes on the same pinned CPU, reversing the order on alternate pairs. Each process used a warm-up block and nine timed blocks per cell. A block contains 8,192 calls for zero, one or eight ready descriptors and 1,024 calls for 64 ready descriptors. The median block time per call gives one observation per process. The table reports the median across processes.

See the compiled [x64 loop](../benchmarks/results/waitbatch/x64/wait-code.txt) and [Arm64 loop](../benchmarks/results/waitbatch/arm64/wait-code.txt). Arm64 originally used a repeated pair of zero stores. The new versions still check the stack as they reserve space.

| Host, 64 event slots | Empty ns | One ready ns | Eight ready ns | 64 ready ns |
|---|---:|---:|---:|---:|
| [EPYC](../benchmarks/results/waitbatch/x64/wait.md) before → after | 323.2 → 305.1 | 511.8 → 493.5 | 1,039.3 → 1,018.4 | 5,811.1 → 5,797.9 |
| [V3](../benchmarks/results/waitbatch/arm64/wait.md) before → after | 179.1 → 162.0 | 266.0 → 249.7 | 577.5 → 561.9 | 3,353.8 → 3,363.4 |

At capacity 128, an empty wait saved 35.5 ns on x64 and 37.4 ns on Arm64. At capacity eight the difference was small or reversed. Filling all 64 slots costs several microseconds in either build. A per-wait saving is spread over every connection returned by that wait.

## Matched network trials

The driver rotated both versions of Rill, Tokio and C++ epoll over four rounds. Each cell used fresh processes, two seconds of warm-up and four measured seconds. Four pinned workers shared their CPUs with four pinned senders under Linux SCHED_BATCH. All servers ran the same compiled wire protocol. Both Rill binaries used Native AOT optimized for speed, Server GC, the timing wheel, reply reuse and ready batch completion. Only `Poller.cs` changed between the two builds.

| Host and build | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Server µs/update | Scheduled p99 at 300K/s | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| [EPYC](../benchmarks/results/waitbatch/x64/summary.md) before | 98.90 | 3.17 | 215.57 | 8.34 | 1,587.05 ms | 6.10 |
| EPYC after | 98.73 | 3.19 | 215.19 | 8.26 | 1,599.10 ms | 6.09 |
| [V3](../benchmarks/results/waitbatch/arm64/summary.md) before | 138.92 | 9.06 | 595.04 | 3.05 | 265 µs | 5.48 |
| V3 after | 138.95 | 9.01 | 570.68 | 3.11 | 263 µs | 5.48 |

The x64 candidate improved saturation throughput in three pairs, but its median was slightly lower. On Arm64 it lost three pairs on throughput and total CPU. The user CPU component fell in three pairs on each architecture. The network scatter is larger than the isolated saving. The optimization stays confined to the Linux wait. The measurements give no reason to enlarge the batch or change the polling interval.

With the V3 candidate, the scheduled 300K/s runs used 3.26 µs of server CPU per update and checked 299.99K/s by the deadline. C++ used 3.16 µs and Tokio used 3.58 µs. An offer of exactly 300K cannot prove throughput above it. The [placement follow-up](ownership.md) raises the offer, and the [separate CPU study](verification.md) checks how much time is spent on the client.

The idle samples include the whole server at 4,096 upgraded sessions with five-minute idle timers. The separate [x64](../benchmarks/results/waitbatch/x64/allocations.csv) and [Arm64](../benchmarks/results/waitbatch/arm64/allocations.csv) allocation controls recorded zero managed bytes on both workers for the three timed C# sample workloads. These are eight-client JIT controls, separate from the Native AOT comparisons.

## Reproduce

Use the [matched prerequisites](native.md), four logical CPUs on Linux and a clone containing both measured revisions. The Matched transport comparison workflow also offers `waitbatch`. Choose Nettle for the handshake.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
LAYOUT=waitbatch bash scripts/receive-lab.sh
```

The [driver](../scripts/receive-lab.sh) restores the two poller sources in otherwise identical trees. [Probe scripts](../scripts/compare-poll-batches.sh) extract the beginning of the compiled wait from both server binaries and measure the separate wait probe. The [wait report](../scripts/poll-batch-report.mjs) validates all 132 rows per machine. The [network report](../scripts/receive-report.mjs) checks traffic counts, placement, progress and CPU accounting.
