# One connection lookup per dequeue

**Keep the single lookup for queues with one owner.** It removes a second page lookup without changing who can take a turn. The Arm64 candidate reduced user CPU in all four saturated WebSocket pairs and total server CPU in three. The independent x64 repeat split four pairs each way on throughput and server CPU. There is no reproducible x64 throughput gain here.

[Measured scheduler](https://github.com/davidfowl/rill/blob/283c91c0a6b219d2a6bc825befab6a6856549bda/src/Rill/Scheduler.cs) · [Original scheduler](https://github.com/davidfowl/rill/blob/85b4f7f300ec9073f2811586125e24fd9c5e05e9/src/Rill/Scheduler.cs) · [Previous queue experiment](ws-turn.md)

## Why look here?

The [read watch follow-up](readwait.md) tests whether an owner can skip work after service when the read registration stays in effect.

The [x64 Native AOT listing](../benchmarks/results/dequeue/x64/codegen.txt) shows two calls to `Slots.Entry` for a nonempty dequeue before the change. The worker called `Pop`, which jumped to `Take`. That method located the slot to read its next link and update dispatch state. The worker then translated the same ID into the same slot a second time to call the protocol. Each lookup follows a page reference and indexes one of 64 entries.

```mermaid
flowchart TD
    Q{Can a thief take work?}
    Q -->|No| H[Owner reads first ID]
    H --> L[Look up slot once]
    L --> U[Unlink head and clear next]
    U --> S[Service the same slot]
    Q -->|Yes| G[Acquire home queue gate]
    G --> P[Choose and unlink under gate]
    P --> R[Release gate]
    R --> V[Look up owned slot for service]
    V --> S
```

Only the home worker can mutate its private FIFO. The acceptor posts admissions separately. Before servicing a connection the owner still clears the link, decrements the count and clears both ends if the queue became empty. A stealable FIFO still removes its head under the home gate. A thief leaves the last item for the owner. The callback runs after releasing the gate. Polling, generation checks, timers and publication order are unchanged.

In the candidate's x64 listing the worker calls `Slots.Entry` at byte offset +943 in `Loop`, updates the queue through that reference and reaches `Service` at +1110. The worker loop grew from 1,571 to 1,641 bytes. These offsets describe the exact x64 binaries in this study. The extra 70 bytes and the removed call are static observations. The TCP tests measure the net effect.

## Protocol and placement

Four client threads and four workers share four logical CPUs, one pinned pair per CPU, under Linux SCHED_BATCH. All servers run the same compiled wire protocol and use TCP_NODELAY. The client verifies the same application state for each server. The two Rill builds differ only in `Scheduler.cs`. Both use optimized Native AOT, Server GC, a hierarchical wheel, worker reply reuse and ready batch completion. The driver rotates server order over four rounds on each machine. The HTTP workload verifies ordinary 1 MiB responses. The Redis workload uses pipelines of 16 GETs.

Every WebSocket trial checks progress, sequence and total on 4,096 connections, with four deliberately silent sessions expiring. Saturation starts the latency clock at dispatch. The separate 300K/s test includes time waiting to dispatch. The [client study](fifo.md) uses disjoint CPU pairs, a different worker count and a global shuffle. It cannot be compared directly to this placement.

### Linux x64, AMD EPYC 9V74

[Validated report](../benchmarks/results/dequeue/x64/summary.md) · [Trials](../benchmarks/results/dequeue/x64) · [Build details](../benchmarks/results/dequeue/x64/manifest.txt)

| Median of four trials | Original | Candidate | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 132.25 | 134.96 | 135.55 | 146.87 |
| Redis M GET/s | 9.99 | 10.14 | 9.82 | 10.54 |
| Verified WebSocket k/s | 595.68 | 605.02 | 559.12 | 622.47 |
| Server µs/update | 2.89 | 2.81 | 3.26 | 2.69 |
| User µs/update | 0.50 | 0.46 | 0.87 | 0.31 |
| Kernel µs/update | 2.39 | 2.34 | 2.38 | 2.38 |
| Client µs/update | 3.82 | 3.67 | 3.90 | 3.73 |
| Send p99 µs | 218 | 211 | 231 | 211 |
| Scheduled p99 ms at 300K/s | 6.928 | 20.534 | 9.497 | 16.724 |
| Idle RSS MiB at 4,096 | 4.54 | 4.54 | 8.39 | 5.19 |

The candidate used less server CPU at saturation in three of four rounds, but won only one WebSocket throughput pair. Its higher throughput median includes a 7.82% gain in the second round. Scheduled p99 increased in every round. The largest scheduled p99 was 51.744 ms. In that trial dispatch p99 reached 51.530 ms. These are separately computed percentiles. Neither build met the 500 µs scheduled target.

#### Repeating the WebSocket tests

[Repeat summary](../benchmarks/results/dequeue/x64/repeat.md) · [32 additional trials](../benchmarks/results/dequeue/x64/repeat.csv) · [Driver](../scripts/repeat-dequeue.sh)

The four losses at a fixed arrival rate prompted a separate repeat. The driver verifies both server executables, the wire library and the client assemblies against the original manifest. It alternates server order and balances the position of the two load types. No rebuild or placement change occurs between tests.

The candidate had lower scheduled p99 in five of eight new pairs. The medians were 6.795 ms before and 2.612 ms after. One baseline trial reached 344.9 ms scheduled p99. Every individual scheduled p99 in the repeat exceeded 500 µs. The saturation comparison split four wins each on throughput, CPU and send p99. Both server CPU medians rounded to 2.849 µs per verified update. The repeat reproduced neither the original scheduled regression nor a consistent improvement.

### Linux Arm64, Neoverse N2

[Validated report](../benchmarks/results/dequeue/arm64/summary.md) · [Trials](../benchmarks/results/dequeue/arm64) · [Build details](../benchmarks/results/dequeue/arm64/manifest.txt) · [Workflow](https://github.com/davidfowl/rill/actions/runs/52182254531)

| Median of four trials | Original | Candidate | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 97.98 | 99.56 | 99.52 | 100.59 |
| Redis M GET/s | 3.17 | 3.20 | 3.18 | 3.22 |
| Verified WebSocket k/s | 261.76 | 264.55 | 250.76 | 267.42 |
| Server µs/update | 5.86 | 5.76 | 6.14 | 5.60 |
| User µs/update | 0.72 | 0.67 | 1.06 | 0.36 |
| Kernel µs/update | 5.13 | 5.09 | 5.09 | 5.24 |
| Client µs/update | 9.36 | 9.31 | 9.77 | 9.31 |
| Send p99 µs | 279 | 276 | 292 | 281 |
| Scheduled p99 ms at 300K/s | 830.300 | 777.500 | 934.250 | 622.850 |
| Idle RSS MiB at 4,096 | 5.41 | 5.41 | 9.13 | 6.78 |

User CPU fell 3.18% to 8.90% per saturated update across all four pairs. The candidate also used less total server CPU in three pairs, delivered more WebSocket updates in three and had lower scheduled p99 in four. At the fixed offer it verified a median 252.19K/s by the cutoff. Every transport missed the WebSocket throughput, CPU and scheduled latency targets on this host. All four builds fell short of 4M GET/s. Ordinary HTTP exceeded 80 Gbit/s.

C++ led the three throughput medians on both machines. Rill had the smallest median idle RSS at 4,096 sockets. The two machines differ in CPU, OS, cache sharing and guest load. The medians do not measure the effect of architecture alone.

The separate JIT checks on [x64](../benchmarks/results/dequeue/x64/allocations.csv) and [Arm64](../benchmarks/results/dequeue/arm64/allocations.csv) reported zero managed bytes on both warmed sample workers in each workload. Both positive controls recorded 4,120 bytes. These runs used eight connections. They do not establish allocation behavior for every thread at 4,096 connections.

## Reproduce

Check out [the measured revision](https://github.com/davidfowl/rill/commit/283c91c0a6b219d2a6bc825befab6a6856549bda) with full history on x64 or Arm64 Linux. Install the [matched prerequisites](../benchmarks/peers/README.md) and `nettle-dev`. Use at least 4,200 file descriptors per process. The [manual workflow](../.github/workflows/receive.yml) accepts layout `dequeue` with the Nettle handshake. The [driver](../scripts/receive-lab.sh) uses Git history to select the original scheduler file.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
LAYOUT=dequeue bash scripts/receive-lab.sh
```

For the Linux x64 disassembly, run the [listing script](../scripts/dequeue-codegen.mjs) from the current tree with the new `artifacts/hosts.*` directory and the output directory from that run. It needs GNU nm, objdump and the Native AOT debugging files next to the executables. For the separate WebSocket repeat pass those same two directories to `bash scripts/repeat-dequeue.sh`, then run `node scripts/repeat-dequeue-report.mjs` on the newly printed repeat directory.

The listing script checks the executable hashes against the manifest. Offsets are decimal byte positions within each method. Both branches appear in the listing.
