# Where does the time go?

[Paired results](../benchmarks/results/receive/paired/summary.md) · [Six transports](../benchmarks/results/receive/shared/summary.md) · [CPU isolation](../benchmarks/results/receive/split/summary.md) · [HTTP source placement](../benchmarks/results/receive/source/summary.md)

These studies ran on **separate** Linux x64 GitHub-hosted runners. Each comparison used a single runner for the whole rotation. Each guest reported four logical CPUs on two cores. CPU models were not recorded. The numbers describe verified TCP loopback work, including contention with the clients. Host load, scheduling policy and thread placement differ from the [earlier VM](dispatch.md). Compare rows within a study.

## Is the receive handoff worth changing?

**Keep the existing receive path.** On the [paired runner](https://github.com/davidfowl/rill/actions/runs/52162392886), the proposed worker buffer change delivered 173.70K updates/s at saturation against 173.14K before. It lost three of four round-by-round comparisons and raised median server CPU per update from 10.96 to 11.00 µs. Both medians are well outside the 4.5 µs goal. HTTP went from 48.11 to 47.67 Gbit/s and Redis from 2.31M to 2.30M verified GETs/s. The ranges overlap. Median RSS at 4,096 idle sessions with deadlines was 10.30 MiB before and 10.31 MiB with the change.

At 300K scheduled updates/s, the candidate used more server CPU per update and had a higher scheduled p99 in all four rounds. The generator was severely backlogged for every server. At saturation, median send p99 was 428 µs. At the fixed offer, median scheduled p99 was **3.38 seconds**. The latter includes time waiting to dispatch each request. The evidence gives no reason to make the more complicated ownership transfer the default.

The [candidate](https://github.com/davidfowl/rill/commit/3b25bd18c31e10526d4fc0677e27caa284812a1e) lets a worker use a private receive array throughout a turn. Only a partially consumed stream needs to take the array with it. The existing code attaches storage at the first read and detaches a drained buffer at the end of the turn. Both paths reuse storage. The [TLA+ model](../model/InputLease.tla) checks the ownership rule.

```mermaid
flowchart TD
  A[Read into an array] --> B[Call the parser with the unread span]
  B --> C{Bytes left at end of turn?}
  C -->|Yes| D[Connection keeps exclusive ownership]
  C -->|No| E[Reuse one small array on the worker]
  D --> F[Publish to the scheduler]
  E --> F
  F --> G[Next owner can safely resume]
```

All 80 trials were retained. [Server and client clocks](../benchmarks/results/receive/paired/pressure.csv), [HTTP and Redis](../benchmarks/results/receive/paired/network.csv), [RSS and PSS](../benchmarks/results/receive/paired/resident.csv), [readiness counts](../benchmarks/results/receive/paired/lifetime.csv) and [build hashes](../benchmarks/results/receive/paired/manifest.txt) are available. The [separate JIT probes](../benchmarks/results/receive/paired/intervals.txt) measured zero managed worker bytes in the original interval and each diagnostic window. [An earlier Redis anomaly](footprint.md#steady-state-allocations) remains unexplained.

## Which side runs out of CPU first?

The [placement experiment](https://github.com/davidfowl/rill/actions/runs/52163460657) ran four sender threads and four Rill event loops for every layout. It verified the live CPU masks of all eight threads, used the same shuffled order and reversed the trial sequence on the second pass. Server GC and the reported processor count stayed fixed. Separate CPU masks assign time to one side without changing protocol logic or concurrency. Adjacent logical CPUs share a reported core on this runner.

| Logical CPUs available | Verified k/s at saturation | Client cores | Server cores | Send p99 µs |
|---|---:|---:|---:|---:|
| Both share all four | 149.05–154.47 | 1.86–1.90 | 1.73–1.77 | 915–1,041 |
| One client, three server | 55.75–55.82 | 1.00 | 0.85 | 9,329–9,331 |
| Two each, separate cores | 156.41–161.96 | 1.88–1.93 | 1.86–1.90 | 1,649–1,879 |
| Two each, one sibling on each core | 158.89–164.08 | 1.90–1.96 | 1.84–1.90 | 2,874–2,969 |
| Three client, one server | 92.96–94.88 | 1.54–1.55 | 1.00 | 1,057–1,106 |

With a single client CPU the senders spent 75% of the sample runnable and waiting. With a single server CPU the workers spent about 64% waiting. Disjoint two-plus-two budgets increased saturation throughput and hurt p99. The client has **no demonstrated headroom at 300K** here. At the offered rate the best of ten trials verified 165.43K/s inside the measurement window. Even that trial had a scheduled p99 of 3.10 seconds. A faster event loop alone cannot be assumed to resolve the deficit.

[Raw trials](../benchmarks/results/receive/split/pressure.csv) · [Thread samples](../benchmarks/results/receive/split/threads.csv) · [TCP samples](../benchmarks/results/receive/split/tcp.csv) · [Machine](../benchmarks/results/receive/split/manifest.txt)

The Linux sampler reads each named thread twice, two seconds apart during the timed phase. `schedstat` measures time running and time runnable but waiting for a CPU. The remainder can include blocked time. TCP counters cover the network namespace. They showed zero retransmissions in all 20 samples. The trial CPU totals include all process threads. The sampler adds work and these diagnostic runs stay separate from the transport ranking.

## Six transports on one runner

[All 90 trials](https://github.com/davidfowl/rill/actions/runs/52163126499) used the same compiled protocol, fixtures, request generators and verification. Each fresh process had four seconds of warm-up before a four-second measurement. Three rounds took alternating rows of a six-row rotation. This covers three start positions per server. The earlier four-server study balanced every position over four rounds. The two experiments use different runners and scheduling policies.

| Server | HTTP Gbit/s | Redis M GET/s | WebSocket k/s | Server µs/update | Send p99 µs | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| Rill candidate | 103.70 | 3.01 | 187.62 | 9.47 | 789 | 10.34 |
| Tokio | 102.05 | 2.78 | 169.17 | 9.77 | 1216 | 14.09 |
| C++ epoll | 106.08 | 3.11 | 190.69 | 9.05 | 894 | 11.49 |
| libuv | 104.46 | 2.99 | 187.35 | 9.82 | 831 | 12.45 |
| Netty | 101.23 | 2.86 | 152.53 | 11.41 | 946 | 138.89 |
| Kestrel | 58.76 | 2.24 | 128.13 | 16.91 | 1341 | 85.16 |

**Only the HTTP speed target passed for Rill**, in all three runs with ordinary writes. C++ had the highest median throughput on all three workloads. The Rill candidate exceeded Tokio's median throughput on all three, while Tokio used less active RSS on HTTP and Redis and delivered lower Redis pipeline p99. Rill and libuv were close on WebSocket saturation and Redis throughput. Compare the [ranges and fairness ratios](../benchmarks/results/receive/shared/summary.md). During HTTP the slowest client completed a median 61.4% as many requests as the fastest on Rill, against 98.0% on Tokio and 36.5% on C++.

The Rill candidate missed the 300K update rate, 4.5 µs CPU and 500 µs p99 thresholds in **every** saturation trial. Of 9.47 µs of median server CPU per update, about 8.47 µs was in the kernel. The client used 11.47 µs per update. At a fixed offer of 300K/s, 187.16K/s were verified within the four-second window at the median. Scheduled p99 was 2,364 ms. Dispatch delay alone had a p99 of 2,363.7 ms. Those are separate distributions. Subtracting the percentiles cannot isolate service time.

The idle measurement starts a fresh process, upgrades each socket, sends a verified update and waits 500 ms before sampling. All sockets must respond again afterward. At 4,096 sockets the Rill candidate used 10.34 MiB RSS and 4.92 MiB PSS. The target counts RSS, including shared pages. The same process already used 9.54 MiB of RSS with one connection.

[WebSockets](../benchmarks/results/receive/shared/pressure.csv) · [HTTP and Redis](../benchmarks/results/receive/shared/network.csv) · [Idle samples](../benchmarks/results/receive/shared/resident.csv) · [Allocation intervals](../benchmarks/results/receive/shared/intervals.txt) · [Toolchain and hashes](../benchmarks/results/receive/shared/manifest.txt)

## Why was HTTP slower in the paired run?

The [.NET 11 follow-up](http-copy.md) records the buffer offsets for all three servers and profiles the kernel on the same machines as the throughput trials.

The paired study measured roughly 527 µs of kernel CPU per response for Rill with worker-local input and 243–244 µs for Tokio and C++. Rill and C++ both submit ordinary writes with `MSG_NOSIGNAL`. One possible difference was the starting offset of the response in a page. A [separate experiment](https://github.com/davidfowl/rill/actions/runs/52164217931) compared the original managed array and nine pinned offsets in one Native AOT build. The HTTP bytes, client count, send path, CPU placement and request verification stayed fixed. The diagnostic build uses `RILL_HTTP_LAYOUT` to record the initial offset and optionally prepare a pinned copy before listening.

**The large gap did not reproduce.** Median throughput on this runner was 127.92 Gbit/s with the original array, 128.53–132.11 Gbit/s across the controlled offsets, 128.81 Gbit/s for Tokio and 131.32 Gbit/s for C++. The pinned cases added about 1 MiB of active RSS. The test does not separate pinning, the extra copy and alignment when comparing the original to a controlled case. The report keeps every offset, including the slowest. These data do not justify pinning application payloads or attributing the original gap to alignment.

[Results by offset](../benchmarks/results/receive/source/summary.md) · [Raw HTTP trials](../benchmarks/results/receive/source/network.csv) · [Machine and hashes](../benchmarks/results/receive/source/manifest.txt)

## One application protocol across six transports

The [shared library](../benchmarks/peers/matched/wire.c) performs the WebSocket upgrade, validates frame type, mask and sequence, updates the running total and constructs each response. The same binary parses HTTP and Redis. It accepts a view of up to 512 bytes, a 32-byte state record and a bounded output area. A complete frame refreshes the deadline. A fragment cannot extend it.

| Transport | Execution and buffering |
|---|---|
| [Rill](../benchmarks/Rill.Benchmarks/MatchedProtocol.cs) | The experimental receive build with Balanced level-triggered epoll, four workers, readiness batching, a hierarchical timing wheel and worker-local reuse of a drained reply. Speed-optimized Native AOT with Server GC. |
| [Tokio](../benchmarks/peers/tokio) | A multithreaded runtime in the shared layout and a current-thread executor per pinned worker in the paired layout. |
| [C++](../benchmarks/peers/cpp/peer.cc) | Direct epoll and a Seastar timer set. Per-worker listeners use SO_REUSEPORT in the shared layout. |
| [libuv](../benchmarks/peers/libuv/peer.c) | Round-robin descriptor handoff, one loop per worker, immediate write with an asynchronous fallback and a deferred idle timer. |
| [Netty](../benchmarks/peers/netty/MatchedPeer.java) | Java 21 on native epoll. JNI borrows direct buffers. A queued reply owns its mutable bytes. The event loop schedules idle expiry. |
| [Kestrel](../benchmarks/peers/Kestrel/MatchedSession.cs) | Four socket I/O queues and a raw connection handler. It reads a bounded view from a pipe and waits for a flush before reusing mutable output. A timer cancels a pending read or flush on expiry. Server GC. |

HTTP returns an immutable 1 MiB body with ordinary writes to eight clients. Redis checks 16 GETs in each pipeline and replies with 64-byte values to 24 clients. WebSocket opens 4,096 streams. Four become silent and must close after three seconds. Every other stream must make progress. The client verifies the exact sequence and running total before sending again on that stream. Each of four sender threads can have 16 outstanding requests on different sockets.

The comparison matches application work, response bytes and timer rules. Thread assignment, scheduling, buffer ownership, language boundary costs, garbage collection and startup behavior can differ. The Kestrel measurements cover its raw TCP transport. These are restricted loopback benchmarks with no TLS. The client and server share the host. A four-second warm-up gives the JITs some time to compile but does not guarantee a stable long-running JVM or CLR.

## Reproduce on Linux x64

Use .NET 11 with Native AOT prerequisites, a C++20 compiler, Rust and Cargo, Node 24, Python 3, Git, OpenSSL development headers, Boost, fmt, libuv development files, pkg-config and JDK 21. Use a full checkout for the paired baseline. Four allowed logical CPUs are required. Set `FOUR_CPUS` to a comma-separated list to change them.

```sh
MATCH_SHARED=1 bash scripts/build-matched.sh
node tests/matched.mjs --shared
LAYOUT=paired bash scripts/receive-lab.sh
RILL_RX_VERSION=scratch LAYOUT=shared bash scripts/receive-lab.sh
```

For a new six-way comparison using the current Rill source, omit `RILL_RX_VERSION=scratch` on the final command. The paired study compares [the pre-experiment version](https://github.com/davidfowl/rill/commit/23095c30b8f69016d5724eebe095b8a7e2e285c0) with [the worker-local version](https://github.com/davidfowl/rill/commit/3b25bd18c31e10526d4fc0677e27caa284812a1e). The latter remains available by commit and is excluded from the default library. The six-transport trial ran at [388242a](https://github.com/davidfowl/rill/commit/388242a3c803cc0eb489b2712d2ac271b4d28ae1), with the same worker-local receive code and an extended harness.

In these historical runs the [driver](../scripts/receive-lab.sh) built the Native AOT hosts with identical flags. The newer [optimized studies](arm64.md) omit the diagnostic counters. `RILL_REUSE_OUTPUT` enables the benchmark reply policy. `RILL_SLOT_STUDY` enables the shutdown counters and a switch for `FinishReadyBatch`. Both hosts use that switch and disable slot grouping. The counters cover process lifetime, including setup and shutdown. CPU and throughput use only the timed interval. The separate allocation probe runs after the rotation using the JIT and C# samples. Its counters cover only the worker threads.

The driver writes raw CSV, hashes, machine configuration and a checked summary under `artifacts/receive`, using a new directory if it already exists. To regenerate a summary from the archived rows, run `node scripts/receive-report.mjs benchmarks/results/receive/shared` or substitute `paired`.

For the CPU split and HTTP placement experiments, the [placement workflow](../.github/workflows/placement.yml) and [source workflow](../.github/workflows/source.yml) show the exact build flags. The manual workflows use the selected revision. The archived placement trial used [c99e1ca](https://github.com/davidfowl/rill/commit/c99e1caa26dfc97181c61f784e01c8b0b696daec) and the HTTP alignment trial used [4144130](https://github.com/davidfowl/rill/commit/4144130dfce208c59a11752e7932ca60476f885f). Regenerate their tables independently with the following commands.

```sh
node scripts/disjoint-report.mjs benchmarks/results/receive/split
node scripts/http-source-report.mjs benchmarks/results/receive/source
```
