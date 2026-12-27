# How often should a busy worker poll?

[Results](../benchmarks/results/locality/dispatch/summary.md) · [Raw trials](../benchmarks/results/locality/dispatch/pressure.csv) · [Readiness counters](../benchmarks/results/locality/dispatch/lifetime.csv) · [Worker loop](../src/Rill/Scheduler.cs)

## One change to the worker loop

The default Balanced loop checks for more ready sockets after eight turns. Suppose a level-triggered epoll call returns sixteen readable sockets. After eight turns the remaining eight can still be readable, so the next poll can return them again. Rill finds them already queued and skips the duplicate. That check still touches the connection slot.

With `FinishReadyBatch = true`, a sixteen-event result allows sixteen turns before the next poll. A second poll can still see repeats if a queue was already busy, a callback yielded or a socket remained readable. See [usage and limits](polling.md#when-to-poll-again).

## Separate poll frequency from slot placement

Each trial uses four worker and sender pairs on the same four CPUs as the [client study](senders.md). Here each sender keeps up to sixteen sockets in flight and replaces one verified update at a time. This is closed-loop saturation. Latency starts immediately before encoding. The client checks 4,096 stateful WebSocket sessions, every sequence and total, four idle expirations, per-session progress, the final state and close. The two-second warm-up precedes each four-second interval.

Four configurations use one Native AOT executable with Server GC, speed optimization, a hierarchical wheel and [reuse of drained replies](single-process.md#startup-and-reply-buffer-reuse). The default row uses the ordinary poll interval and admission order within a slot page. Home groups nearby slots by worker. Finish changes the poll interval alone. Both combines them. Tokio and C++ use their [matched pinned configurations](single-process.md#controlling-socket-ownership). All use the same compiled WebSocket parser and Linux SCHED_BATCH. The six-round order puts each configuration in every position and before every other configuration once within rounds.

## Saturation results

The client verified 53,097,168 measured updates across 36 fresh processes. Values are medians of six runs.

| Server | k updates/s (range) | Server µs/update | Client µs/update | Send p99 µs | Active RSS MiB |
|---|---:|---:|---:|---:|---:|
| Rill default | 371.4 (359.3–389.2) | 4.39 | 6.28 | 266 | 6.94 |
| Rill home | 367.5 (317.9–386.2) | 4.43 | 6.43 | 301 | 6.93 |
| Rill finish | 378.2 (356.2–406.8) | 4.23 | 6.27 | 287 | 6.93 |
| Rill both | 362.6 (339.7–383.2) | 4.44 | 6.53 | 274 | 6.94 |
| Tokio | 355.2 (346.6–361.4) | 4.88 | 6.36 | 292 | 10.83 |
| C++ epoll | 381.6 (330.5–413.3) | 4.12 | 6.31 | 269 | 7.62 |

**The repeat reduction was consistent. The throughput gain was smaller and less consistent.** Counting the whole process lifetime, the default observed a median 1,119,852 duplicate events, 33.14% of returned events. Finish recorded zero duplicates across all six runs and reduced polls per thousand turns from 133.15 to 71.08. These counters include admission, warm-up and final checks. The AOT host prints them only after the workers join.

Finish beat the default on throughput and server CPU in four of six rounds. Its p99 was higher in four rounds. It exceeded Tokio on throughput and used less CPU in every round. C++ delivered more throughput in four rounds and used less CPU in five. The ranges overlap. Grouping slots did not repeat its [earlier improvement](single-process.md#slot-layout-and-memory). With finish, the least active session received at least 93.2% as many updates as the most active session in every run.

Five of six finish trials exceeded 300K/s with less than 4.5 µs server CPU per update and send p99 below 500 µs. The fifth trial used 4.51 µs. This workload slows its arrival rate whenever verification stalls. Use the scheduled tests to judge deadline compliance and the [idle study](single-process.md#startup-and-reply-buffer-reuse) for memory at exactly 4,096 live sessions.

## Fixed arrivals

The [second rotation](../benchmarks/results/locality/dispatch-paced/summary.md) keeps the same sender window and socket order, and assigns 300K updates/s to the original arrival clock. Four rounds, 1.2 million verified updates per trial, 19.2 million total. [Raw trials](../benchmarks/results/locality/dispatch-paced/pressure.csv) and [lifetime counts](../benchmarks/results/locality/dispatch-paced/lifetime.csv) include every rotation.

| Server | Server µs/update | Send p99 µs | Scheduled p99 ms (range) | Missed 500 µs |
|---|---:|---:|---:|---:|
| Rill default | 4.59 | 388 | 50.907 (19.079–90.770) | 25.48% |
| Rill finish | 4.58 | 348 | 25.496 (17.065–71.133) | 16.72% |
| Tokio | 5.05 | 368 | 33.599 (14.098–118.000) | 21.58% |
| C++ epoll | 5.01 | 453 | 153.454 (27.027–258.000) | 58.24% |

Finish eliminated repeated readiness in these trials too. The scheduled p99 improved relative to the default in two of the four rounds. Its median still exceeded the 500 µs budget by over 50 times. A median 93.06% of its late replies were already late at dispatch, including time spent waiting for previous replies. The four workers and senders together used almost the entire CPU quota. Guest steal and throttling varied, and the client has yet to demonstrate independent headroom. Use the switch for a measured workload with many short ready turns. The data do not justify changing the default for other traffic.

## Reproduce on Linux x64

Use the [matched toolchain](matched.md) with four allowed CPUs. Set `FOUR_CPUS` if the default `0,1,2,3` is unavailable. The Native AOT host was built at [f6107ea](https://github.com/davidfowl/rill/commit/f6107ea049112a3f14097d5fefb57da5a65f2879). Both rotations used that same executable. The second used a rebuilt managed client after exposing the option publicly. The scheduler algorithm did not change between runs.

```sh
dotnet build Rill.slnx -c Release
dotnet run --project tests/Rill.Tests -c Release --no-build
bash scripts/build-matched.sh
MATCH_DISPATCH=1 bash scripts/build-aot.sh
RILL_GROUP_SLOTS=1 RILL_AOT_FINISH_BATCH=1 RILL_TIMERS=HierarchicalWheel \
  node tests/matched.mjs --placed --aot-dispatch
STUDY=dispatch chrt --batch 0 bash scripts/compare-single.sh
STUDY=dispatch-paced chrt --batch 0 bash scripts/compare-single.sh
```

The [driver](../scripts/compare-single.sh) selects the same study binary for every Rill configuration. The two environment switches and shutdown counters are diagnostic build features. Ordinary applications set `Options.FinishReadyBatch`. The [burst test](../tests/Rill.Tests/Tests.cs) makes 96 connections readable together and schedules a worker timer in the first read callback. The timer must run before the second read callback even if the next epoll call is deferred.
