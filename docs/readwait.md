# Does keeping a read watch save CPU?

**Keep ordinary publication.** Skipping it lost all four saturated WebSocket pairs on Arm64 and split the four x64 pairs. The measurement does not justify a second set of dispatch rules in the worker loop. The regression test and model remain.

[Baseline](https://github.com/davidfowl/rill/blob/ad150d0e099c6f17a07014289cc0e0a67e2a7bb3/src/Rill/Scheduler.cs) · [Candidate](https://github.com/davidfowl/rill/blob/d98d7cfddca0d1cbb7ad80662b96e7a2626d034c/src/Rill/Scheduler.cs) · [Dequeue study](dequeue.md)

## What can the worker safely skip?

With a persistent read registration, the normal publication path already avoids a kernel call if the requested direction is unchanged. The experiment moves the check into the worker loop so the hot path can skip a pair of managed methods and an idle-state write. A private dequeue already put the connection in the idle dispatch state. Stealable queues must still synchronize with the home worker.

```mermaid
flowchart TD
    S[Service a protocol turn] --> C{Closed?}
    C -->|Yes| D[Drop the connection]
    C -->|No| P{Private queue, waiting for read?}
    P -->|No| F[Publish normally]
    P -->|Yes| A{Armed for read?}
    A -->|No| F
    A -->|Yes| T{Timer work pending?}
    T -->|Yes| F
    T -->|No| W[Keep the read watch]
```

The timer check matters. The [worker](../src/Rill/Transport.cs) can invoke eight callbacks before trying I/O. A ninth timer can still need service when the receive returns would-block. A client waiting for the callback may never send more input. Publishing normally gives that connection another turn. The [TCP regression](../tests/Rill.Tests/ProtocolTests.cs) requires the ninth callback to reply without further input using both timer indexes. The [bounded model](../model/README.md) checks that the shortcut preserves ordinary wait publication and detects the loss of the guard.

## Matched measurements

Each table reports medians across four rounds on a single host. Both Rill builds use the same optimized Native AOT settings, Server GC, hierarchical wheel, reply reuse and ready batch completion. The only runtime file replaced is `Scheduler.cs`. Four pinned worker and sender pairs share four logical CPUs under Linux SCHED_BATCH. All servers use the same compiled wire protocol. The driver rotates order and runs fresh processes. The HTTP workload serves ordinary 1 MiB responses. Redis pipelines 16 GETs.

The saturated WebSocket test verifies sequence numbers, signed totals, active session progress and idle expiry on 4,096 connections. Send p99 starts at encoding. A separate 300K/s offer includes time waiting to dispatch. It keeps the original unpaced warm-up, 16 slots per lane and fixed single refills for comparability with the [dequeue study](dequeue.md). The [rate sweep](rates.md) uses a different client configuration.

### x64, AMD EPYC 9V74

[Tables](../benchmarks/results/readwait/x64/summary.md) · [WebSocket](../benchmarks/results/readwait/x64/pressure.csv) · [HTTP and Redis](../benchmarks/results/readwait/x64/network.csv) · [Memory](../benchmarks/results/readwait/x64/resident.csv) · [Builds](../benchmarks/results/readwait/x64/manifest.txt) · [JIT allocations](../benchmarks/results/readwait/x64/allocations.csv)

| Metric | Rill before | Rill candidate | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 140.17 | 119.76 | 131.88 | 130.19 |
| Redis M GET/s | 9.92 | 9.74 | 9.82 | 10.20 |
| Verified WebSocket k/s | 539.34 | 528.70 | 510.22 | 567.09 |
| Server µs/update | 3.11 | 3.13 | 3.51 | 2.92 |
| User µs/update | 0.53 | 0.54 | 0.97 | 0.33 |
| Kernel µs/update | 2.58 | 2.57 | 2.52 | 2.55 |
| Client µs/update | 4.31 | 4.41 | 4.33 | 4.15 |
| Send p99 µs | 239 | 255 | 251 | 235 |
| Scheduled p99 ms at 300K/s | 7.918 | 11.541 | 12.028 | 16.680 |
| Idle RSS MiB at 4,096 | 4.56 | 4.50 | 8.41 | 5.19 |

The candidate won two of four saturated WebSocket pairs on throughput and CPU, one of four on scheduled p99 and none of four on HTTP throughput. Redis throughput improved once. The guest reported median steal time of 3.19% before and 3.54% with the shortcut during saturation. In one round WebSocket throughput fell 19.65% and in another it rose 11.44%. The variation limits how much of the difference we can attribute to a small code change.

The [Native AOT listing](../benchmarks/results/readwait/x64/codegen.txt) shows the `Loop` body growing from 1,641 to 1,687 bytes. The baseline calls `Publish` at offset +1310. The candidate branches back to the loop at +1342 after testing ownership, outcome and three flags. It still calls `Publish` at +1364 when a test fails. Both helper bodies remain available. Static code size does not tell us how often each branch ran.

### Arm64, Neoverse N2

[Tables](../benchmarks/results/readwait/arm64/summary.md) · [WebSocket](../benchmarks/results/readwait/arm64/pressure.csv) · [HTTP and Redis](../benchmarks/results/readwait/arm64/network.csv) · [Memory](../benchmarks/results/readwait/arm64/resident.csv) · [Builds](../benchmarks/results/readwait/arm64/manifest.txt) · [JIT allocations](../benchmarks/results/readwait/arm64/allocations.csv)

| Metric | Rill before | Rill candidate | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 96.17 | 95.37 | 95.48 | 96.34 |
| Redis M GET/s | 3.16 | 3.03 | 3.12 | 3.18 |
| Verified WebSocket k/s | 245.13 | 242.53 | 236.49 | 248.44 |
| Server µs/update | 6.09 | 6.16 | 6.46 | 5.92 |
| User µs/update | 0.70 | 0.72 | 1.14 | 0.37 |
| Kernel µs/update | 5.40 | 5.46 | 5.32 | 5.55 |
| Client µs/update | 10.18 | 10.28 | 10.41 | 10.13 |
| Send p99 µs | 329 | 330 | 338 | 326 |
| Scheduled p99 ms at 300K/s | 991.050 | 991.850 | 1168.100 | 893.800 |
| Idle RSS MiB at 4,096 | 5.42 | 5.41 | 9.14 | 6.78 |

In the [Arm64 run](https://github.com/davidfowl/rill/actions/runs/52186673887/job/161376552609), WebSocket throughput declined in all four pairs by 0.28% to 2.17%. Server CPU rose in each pair. Scheduled p99 improved in two pairs. Unlike x64, HTTP improved in three pairs. Redis improved once. Neither Rill build cleared 300K/s or 4M GET/s on this guest.

Idle RSS stayed below 7 MiB for both Rill builds in all eight trials each. A separate JIT diagnostic recorded zero bytes on both sampled workers for HTTP, Redis and WebSocket on each host. It used eight clients and two workers. The optimized Native AOT runs did not measure allocations. The JIT result cannot establish zero allocation on every connection or application path.

## Reproduce

Use [the measured candidate](https://github.com/davidfowl/rill/commit/d98d7cfddca0d1cbb7ad80662b96e7a2626d034c) with full history, four available CPUs, the [matched dependencies](../benchmarks/peers/README.md) and at least 4,200 descriptors per process. The current driver also pins both runtime revisions when selecting `readwait`.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
LAYOUT=readwait bash scripts/receive-lab.sh
```

Run `node scripts/receive-report.mjs benchmarks/results/readwait/x64` to regenerate the x64 report or use the Arm64 directory. To inspect a new Linux x64 run, pass its `artifacts/hosts.*` directory and the printed results directory to [the listing script](../scripts/dequeue-codegen.mjs). The script checks the measured executable hashes before reading symbols and requires GNU nm and objdump.

For a negative control on Linux, in an isolated checkout of the measured candidate, omit the `!c.TimerReady` conjunct from the shortcut and run the protocol tests. The ninth-callback wait timed out in this control. The guarded candidate and the retained implementation both passed.
