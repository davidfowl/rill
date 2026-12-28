# Should Rill batch io_uring receives?

[EPYC x64 results](../benchmarks/results/ring-submit/x64/summary.md) · [Neoverse N2 results](../benchmarks/results/ring-submit/arm64/summary.md) · [Measured source](https://github.com/davidfowl/rill/commit/f3baef61122a96479bfe35650d7db598347d12cd) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52316975905)

**Keep epoll as the Linux default.** Batching reduced `io_uring_enter` calls per asynchronous read by about 86% on both hosts. It used less server CPU per WebSocket update than immediate submission in all 24 comparisons matched by host, round, offered rate and sender load. Epoll took less CPU than batching in all 24. The experiment stays internal. The [blind controls](repeatability.md) failed on both hosts, so these observations cannot establish a reproducible ranking.

## Where the savings went

The diagnostic workers [on x64](../benchmarks/results/ring-submit/x64/counts.csv) submitted 7.47 receives per group. Calls per read fell from 1.002 to 0.136. [On Arm64](../benchmarks/results/ring-submit/arm64/counts.csv) the corresponding measurements were 7.51 receives and a drop from 1.002 to 0.135 calls. Each receive still needs an operation cell, a kernel submission, a completion and a copy from the receive cell. The experiment changes how often the worker submits to Linux.

The following are medians of three uninstrumented runs with an ordinary client offering 315,000 WebSocket updates/s. Kernel time is server process CPU less user time. The server and client CPU columns use microseconds per verified update. K/s counts only replies verified by the four-second cutoff.

| Guest | Rill backend | K/s | Server µs | Kernel µs | Client µs | Scheduled p99 ms | HTTP Gbit/s | Redis M GET/s | Idle RSS MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| EPYC 9V74 | epoll | 211.202 | 8.47 | 7.61 | 10.40 | 1,942.9 | 100.79 | 3.181 | 6.22 |
| EPYC 9V74 | immediate | 194.934 | 9.98 | 8.87 | 10.45 | 2,448.9 | 103.35 | 2.858 | 7.25 |
| EPYC 9V74 | batched | 201.583 | 9.21 | 8.29 | 10.46 | 2,205.4 | 101.85 | 2.949 | 7.25 |
| Neoverse N2 | epoll | 254.192 | 6.32 | 5.60 | 9.29 | 930.6 | 89.68 | 3.122 | 5.66 |
| Neoverse N2 | immediate | 236.720 | 7.21 | 6.17 | 9.47 | 1,273.9 | 89.02 | 2.807 | 6.73 |
| Neoverse N2 | batched | 245.734 | 6.73 | 5.82 | 9.29 | 1,065.3 | 91.44 | 2.844 | 6.73 |

The hosted epoll runs cleared 80 Gbit/s and stayed below 7 MiB idle RSS in all six trials for each workload. No transport reached 4M Redis GET/s or met all three WebSocket targets. At the high offer, Tokio verified 203.960K/s on EPYC and 242.411K/s on N2. C++ epoll verified 215.405K/s and 254.063K/s. These tests compare the shared protocol only. The [six-transport study](net11.md) also includes libuv, Netty and Kestrel on other machines.

## Is the client keeping up?

**At 315K/s the shared hosts are overloaded.** Four logical CPUs allow 12.70 µs of combined CPU per update. At the observed cost, the ordinary Rill epoll pair would need 5.94 logical CPUs on EPYC and 4.92 on N2. This assumes costs remain constant. The [EPYC guest](../benchmarks/results/ring-submit/x64/manifest.txt) exposes two cores with two threads each. The [N2 guest](../benchmarks/results/ring-submit/arm64/manifest.txt) exposes four cores. All 32 blind immediate runs missed 99% delivery by cutoff. Only three of eight pairs on EPYC and five of eight on N2 stayed inside all variation budgets.

On N2 with epoll, median p99 from dispatch to verification was just 260 µs. Measured from the intended arrival, p99 was 930,600 µs. A sender can wait for its own turn or for credit held by an earlier request. The two endpoints compete for CPU. A miss before dispatch alone cannot identify the party that caused it.

**At 150K/s** on N2, all three Rill epoll trials with extra client work verified the full stream including the drain, with scheduled p99 between 440 and 454 µs. On EPYC those p99s ranged from 576 to 3,578 µs. The lower offer provides a control for spare capacity, and does not qualify the higher rate.

## What the worker does

At a read wait, the immediate backend publishes one `IORING_OP_RECV` and calls `io_uring_enter`. Balanced workers poll at least every eight turns and poll immediately when their FIFO empties. The experimental policy can use that interval to submit several receives together. It stages directly in unused SQ entries without publishing the producer tail. No extra receive buffer or queue node is needed. A sparse connection can still produce a group of one.

```mermaid
flowchart LR
    R[Receive wait] --> S[Stage in the worker SQ]
    S --> F{Poll, full SQ or immediate operation?}
    F -- No --> R
    F -- Yes --> E[Publish tail and enter]
    E -- Consumed --> Q[Wait for target CQEs]
    E -- Short or interrupted --> H[Read kernel head]
    H -- Suffix remains --> E
    H -- All consumed --> Q
    E -- Fatal error --> X[Retract only unconsumed suffix]
    X --> D[Drain accepted targets on shutdown]
```

A [receive cell](../src/Rill/CompletionPoller.cs) stays unavailable from staging to retirement. `OutstandingIo` includes staged receives. A send, wake registration or cancellation flushes the staged requests first. That ordering also holds when the disposer takes over after joining the workers. No SQPOLL thread can race a retraction. The [model](../model/ReceiveBatch.tla) and [partial-submission tests](../tests/Rill.Tests/BatchTests.cs) cover different parts of that contract. The existing work-stealing path continues to issue immediately under the producer lock.

## How we measured

The [driver](../scripts/compare-ring-submit.sh) starts with eight blinded pairs of immediate submissions. It rotates five choices through three rounds. Within a host, one speed-optimized .NET 11 Native AOT executable with Server GC selects all three Rill modes. All use the hierarchical wheel and output reuse. Finishing the returned batch is a level-triggered epoll optimization. It does not change ring poll cadence. All peers use the same compiled [application protocol](matched.md). Each of the four logical CPUs runs a worker and its sender under SCHED_BATCH. These are loopback measurements with a shared CPU budget.

Each WebSocket run upgrades 4,096 connections, keeps four silent until expiry, and verifies state and ordering on the remaining 4,092. Each sender can have 16 updates in flight and uses FIFO verification. The clock starts at intended arrival. Rates count verified updates by the four-second cutoff, after two seconds of warm-up. The p99, late counts and CPU costs include the drain. The [report](../scripts/ring-submit-report.mjs) also checks per-sender progress, extra thread CPU and TCP byte counts. A client that stays on time with an extra microsecond of CPU work per update has demonstrated tolerance to that specific load on this host.

HTTP uses ordinary writes of a 1 MiB body to eight clients. Redis uses 24 clients with 16 GETs per pipeline. Idle RSS includes the entire server process with five-minute deadlines on all 4,096 upgraded connections. It excludes kernel socket storage. The separate syscall build counts each worker's calls over its whole lifetime, including startup and shutdown. Async receives are the denominator for these counts. The CPU column in the timed runs measures the whole process per verified update.

## Would a shorter Linux time slice fix late dispatch?

The [local EPYC control](../benchmarks/results/slices/summary.md) ran the ordinary epoll build, with [source](https://github.com/davidfowl/rill/commit/f8171fdee3ef4d2bdb819c19795d0e0a3bd6f8df) and [binary hashes](../benchmarks/results/slices/blind/binaries.sha256) recorded separately from the hosted ring trials. A [second driver](../scripts/compare-slices.sh) requested a 100 µs slice for each participant, down from 2.1 ms, under SCHED_BATCH and SCHED_OTHER. It checked the policy, slice and CPU of every sender and worker during warm-up. This setting concerns competition for CPU. It cannot put a ceiling on wake-up delay.

With SCHED_BATCH and the ordinary client, **both slices delivered a median 314,984 verified updates/s**. Scheduled p99 was 3.215 ms with the default slice and 31.531 ms with the short one. Only one of the 24 trials met all three WebSocket targets. That trial used the default slice and measured 423 µs. The same setting reached 25.050 ms in another trial. None of the twelve extra-work trials passed.

All 16 [identical-binary controls](../benchmarks/results/slices/blind/summary.md) delivered at least 99% by cutoff, yet zero of eight pairs met all variation limits. In the [24-trial rotation](../benchmarks/results/slices/pressure.csv), 97.1% of late replies were already late at dispatch. Guest-wide CPU steal ranged from 0.94% to 3.45%. The cgroup reported some throttling in 18 trials. Neither metric assigns a cause to a particular delay. Keep the default slice. This machine cannot support a repeatable tail-latency claim.

To repeat with a Linux kernel and util-linux supporting `chrt -T` for non-real-time policies, use the [matched build](native.md) with `MATCH_HANDSHAKE=nettle`. Publish the ordinary speed-optimized RillAot server to `artifacts/peers/aot-speed` using only `RILL_REUSE_OUTPUT` as in the [reply study](reply-stamps.md#reproduce). Run `bash scripts/compare-slices.sh`, then `node scripts/slices-report.mjs artifacts/slice-control`. Use a fresh directory for each rerun.

## Reproduce

Run [Linux receive submission](../.github/workflows/ring-submit.yml) on Linux x64 and Arm64 with permission to create rings. The workflow builds both executables, checks real socket traffic with each backend and preserves the raw records and reports. The timed binary defines `RILL_REUSE_OUTPUT` and `RILL_RING_SUBMIT`. The instrumented binary additionally defines `RILL_RING_COUNTS`. The host accepts `RILL_AOT_IO=epoll`, `ring` or `batch` in the experiment build. The normal server API stays unchanged.

To verify the archived rows offline with Node 24, run the following commands.

```sh
node scripts/ring-submit-report.mjs benchmarks/results/ring-submit/x64
node scripts/ring-submit-report.mjs benchmarks/results/ring-submit/arm64
node scripts/slices-report.mjs benchmarks/results/slices
```
