# Arm64 networking measurements

[Shared CPUs](../benchmarks/results/arm64/shared/summary.md) · [Separate CPUs](../benchmarks/results/arm64/isolated/summary.md) · [Timer comparison](../benchmarks/results/arm64/refresh/summary.md) · [Ready queue experiment](ws-turn.md) · [WebSocket placement](../benchmarks/results/arm64/split/summary.md) · [Sender count and queue depth](../benchmarks/results/arm64/lanes/summary.md)

Linux Arm64 runners can report different CPU models under the same runner label. Each study rotates all of its configurations on one VM. Compare servers within a study. Even an identical label and vCPU count cannot control for different cores or host load. All traffic is TCP loopback. The HTTP numbers measure verified response bodies and do not imply an equivalent NIC line rate.

## What the client measures

```mermaid
flowchart LR
    A["Intended arrival"] -->|"Dispatch delay"| B["Encode and send"]
    B --> C["Server parses, updates state and resets idle deadline"]
    C --> D["Client verifies sequence and total"]
    B -. "Send latency" .-> D
    A -. "Scheduled latency" .-> D
```

The [WebSocket generator](../benchmarks/Rill.Benchmarks/RefreshLab.cs) upgrades 4,096 connections, keeps at most one update outstanding per session and checks every reply. Four sessions fall silent and must expire after three seconds. Each of the other 4,092 sessions must make progress. The client verifies final state and clean closure. Saturation replaces each verified reply immediately. The fixed-rate test assigns targets for 1.2 million arrivals over four seconds. A delayed send keeps its original deadline. Throughput in that test counts only replies verified by the cutoff. Its CPU and latency columns include the remaining work.

HTTP streams ordinary 1 MiB responses to eight connections and verifies every byte. Redis pipelines 16 GETs on each of 24 connections and checks the framed 64-byte values. The [same native application](../benchmarks/peers/matched/wire.c) runs above each transport. These are deliberately narrow protocols for comparing TCP runtimes. Kestrel uses a raw connection handler. The C++ peer uses epoll and the Seastar timer set.

## Optimized builds

All servers in a rotation load the same binary of the protocol, including the Nettle WebSocket handshake. Rill uses the standard input buffer ownership, speed-optimized Native AOT, Server GC, the Balanced policy on level-triggered epoll, ready batch completion, a hierarchical wheel and reply reuse after drain. Diagnostic shutdown counters are disabled. Each trial starts a fresh server. Each memory trial measures 1, 1,024 and 4,096 open connections with five-minute deadlines. The [x64 handshake study](handshake.md) measures how the provider affects idle RSS.

### Six transports with separate CPU masks

[Summary](../benchmarks/results/arm64/isolated/summary.md) · [Raw CPU and latency records](../benchmarks/results/arm64/isolated/pressure.csv) · [Machine and builds](../benchmarks/results/arm64/isolated/manifest.txt) · [Workflow run](https://github.com/davidfowl/rill/actions/runs/52167398264)

The Neoverse V3 guest exposed four cores. CPUs 0 and 1 ran the client with one WebSocket sender pinned to each. The server had CPUs 2 and 3 and two workers. All servers used their own scheduling within that mask. HTTP and Redis clients shared their two CPUs. The two senders each used a FIFO window of 16 with immediate refill. Server GC was checked at startup for Rill and Kestrel.

Rill led the HTTP and Redis throughput medians. On Redis the three Rill trials ranged from 5.60 to 5.64M GETs/s. C++ reached 5.47–5.61M and libuv reached 5.58–5.60M. The intervals overlap. Rill’s slowest HTTP client completed 77.2% as much work as its fastest in the median trial. Tokio reached 94.5%. Aggregate throughput alone hides that difference.

| Stateful WebSockets | Rill | Tokio | C++ epoll | libuv |
|---|---:|---:|---:|---:|
| Verified k/s | 444.52 | 375.56 | 472.22 | 441.08 |
| Server µs/update | 4.27 | 4.88 | 4.03 | 4.31 |
| User µs/update | 0.42 | 0.73 | 0.23 | 0.30 |
| Kernel µs/update | 3.85 | 4.17 | 3.79 | 4.02 |
| Client µs/update | 3.88 | 4.01 | 3.84 | 3.93 |
| Send p99 µs | 107 | 112 | 100 | 108 |
| Slowest/fastest active session | 99.3% | 99.2% | 98.9% | 98.6% |

The C++ advantage remained in every saturation trial. Its lowest result was 470.74K/s and Rill’s highest was 449.40K/s. Most of Rill’s absolute CPU cost was kernel time. The difference between the two servers was larger in user time than in kernel time. User and kernel columns are separate medians from process accounting and need not sum to the median total. These data cannot apportion that difference to specific runtime functions.

At 300K scheduled arrivals/s, the Rill client dispatched all 1.2 million requests in each four-second window and verified all but 27–28 by the cutoff. The last replies were verified during drain. The median client CPU cost of 6.64 µs/update at this rate consumed almost two cores. Send p99 was 107 µs, dispatch delay p99 was 781 µs and scheduled p99 was 885 µs. The percentiles are measured independently. Rill’s server cost rose to 4.63 µs/update at this load. None of the six transports met the scheduled p99 target in the median trial.

### Six transports on a shared CPU mask

[Summary](../benchmarks/results/arm64/shared/summary.md) · [Raw CPU and latency records](../benchmarks/results/arm64/shared/pressure.csv) · [Machine and builds](../benchmarks/results/arm64/shared/manifest.txt) · [Workflow run](https://github.com/davidfowl/rill/actions/runs/52167108596)

The Neoverse N2 guest gave each process the same four cores under the normal Linux scheduler. There were four workers and four senders, each with 16 slots. This setup changes processor model, worker count, CPU placement and total in-flight window relative to the V3 study. The throughput difference between machines cannot be assigned to any single factor.

Rill reached 96.87 Gbit/s for HTTP, 2.83M Redis GETs/s and 197.63K WebSocket updates/s. Tokio reached 198.02K updates/s using 7.82 µs server CPU/update against Rill’s 8.64 µs. The ranges overlap and the throughput difference is small. At the fixed rate, Rill’s send p99 was 629 µs but the scheduled p99 was 2.557 seconds. This host could not sustain the arrival rate.

### Measuring the timer change over TCP

[Summary](../benchmarks/results/arm64/refresh/summary.md) · [WebSocket trials](../benchmarks/results/arm64/refresh/pressure.csv) · [HTTP and Redis](../benchmarks/results/arm64/refresh/network.csv) · [Machine and builds](../benchmarks/results/arm64/refresh/manifest.txt) · [Workflow run](https://github.com/davidfowl/rill/actions/runs/52168088196)

The two six-transport comparisons above preceded the [relative deadline optimization](deadlines.md#relative-deadlines-on-the-connection-api). A separate V3 runner tested the modified runtime and the previous conversion with the same application, current host and flags. The [driver](../scripts/receive-lab.sh) replaces only `IProtocol.cs` in the reference tree. Each of four logical CPUs runs a pinned client group and a pinned server worker under Linux SCHED_BATCH. Each WebSocket sender owns sockets assigned to its worker. Tokio uses a current-thread executor per worker. This controlled mode uses a different scheduling policy and placement from either six-way study.

| Median of four trials | Rill before | Rill after | Tokio | C++ epoll |
|---|---:|---:|---:|---:|
| HTTP Gbit/s | 139.55 | 139.49 | 138.71 | 140.29 |
| Redis M GET/s | 8.84 | 8.85 | 8.91 | 9.22 |
| WebSocket k/s | 644.13 | 641.97 | 620.91 | 668.93 |
| Server µs/update | 2.96 | 2.96 | 3.08 | 2.73 |
| Send p99 µs | 122 | 123 | 126 | 117 |
| Scheduled p99 µs at 300K/s | 261 | 1,075 | 262 | 257 |
| Idle RSS MiB | 5.41 | 5.41 | 9.13 | 6.78 |

The new conversion was faster in the isolated reset benchmark. Over TCP it won two of four WebSocket saturation pairs. The throughput ranges overlap. Both versions met the saturation thresholds four times. HTTP and Redis, which do not reset an idle deadline per request, moved less than 0.2% in median throughput. There is no evidence here for an overall throughput gain from the conversion.

Under fixed arrivals, scheduled p99 was 260, 261, 257 and 16,067 µs before the change, and 2,159, 261, 1,879 and 270 µs after it. The new build passed the 500 µs threshold twice, down from three times. The worst observation occurred on the previous build. The small trial count and variation in dispatch delay leave the effect on scheduled latency unresolved. C++ led all three throughput medians and met the fixed-rate latency threshold in every trial.

## Does the client have headroom?

Two diagnostic jobs used OpenSSL and the same Rill scheduling options with lifetime counters enabled. Each layout ran twice, with the layout order reversed on the second pass. Both passes included saturation and 300K scheduled arrivals/s. The [driver](../scripts/compare-disjoint.sh) checks the live Linux affinity mask on each named thread and [samples](../scripts/kernel-sample.mjs) two seconds of scheduler counters inside the four-second interval. Run-queue wait is runnable time waiting to be scheduled, averaged per named thread. Process CPU includes other threads. TCP retransmits are namespace-wide.

### Neoverse V3, changing CPU budgets

[All 20 trials](../benchmarks/results/arm64/split/summary.md) · [Per-thread samples](../benchmarks/results/arm64/split/threads.csv) · [CPU topology](../benchmarks/results/arm64/split/manifest.txt) · [Run](https://github.com/davidfowl/rill/actions/runs/52166130854)

Four senders and four workers used a window of 16 per sender. With just one CPU the generator stayed at one core and completed 176–180K/s. Giving the server only one CPU capped it at 215–218K/s. With two CPUs each, both sides sustained **421–427K verified updates/s** with 386–411 µs send p99. The lowest [raw server CPU value](../benchmarks/results/arm64/split/pressure.csv) was 4.50066 µs/update. The rounded table displays 4.50. Every disjoint trial missed the strict CPU threshold.

This host established capacity to move more than 300K/s at saturation. It also showed that precise arrivals are harder. With the same two CPUs per side at a fixed 300K/s, senders spent 44–46% of their sampled wall time runnable but waiting for CPU. Dispatch p99 was 21.06–86.56 ms and p99 from intended arrival was 21.27–86.78 ms. Almost the entire delay accumulated before dispatch. An outstanding window can fill while waiting for replies, so that interval can include backpressure from the server as well as sender scheduling.

### Neoverse N2, changing thread counts and queue depth

[All 32 trials](../benchmarks/results/arm64/lanes/summary.md) · [Per-thread samples](../benchmarks/results/arm64/lanes/threads.csv) · [CPU topology](../benchmarks/results/arm64/lanes/manifest.txt) · [Run](https://github.com/davidfowl/rill/actions/runs/52167060993)

Both sides retained two CPUs. Each step below changes one setting from the preceding step.

| Layout | Change |
|---|---|
| `blocks` | Four senders, four workers, 16 slots per sender |
| `two_clients` | Two senders, 32 slots each to preserve the total window |
| `pin_clients` | Pin one sender per client CPU |
| `two_workers` | Two event loops |
| `pin_both` | Pin one loop per server CPU |
| `paired` | Shuffle within the group assigned to each worker, instead of across all connections |
| `paired16`, `paired8` | Halve the sender window at each step |

At saturation, reducing four senders to two cut their run-queue wait from 47.3–47.7% to 1.0–1.7%. Send p99 fell from 3.17–3.18 ms to 354–416 µs. The generator still spent 1.95–1.97 cores on the two-sender trials. The shallowest paired window produced 82–87 µs send p99, but throughput ranged from 241K to 302K/s. Even the best fixed-rate trial missed the intended-arrival latency target by orders of magnitude. Removing oversubscription improved dispatch-to-reply latency on this host. It did not demonstrate enough spare capacity for a 300K/s open-loop test.

## Reproduce

Install the [matched prerequisites](../benchmarks/peers/README.md) and `nettle-dev` on Linux. Use a full checkout with four allowed logical CPUs, at least 4,200 open descriptors per process and a .NET 11 SDK. Each manifest records the measured revision, machine, compiler versions and hashes. Use that revision for historical comparisons. The `refresh` and `turn` layouts rebuild the original pairs of server implementations. The six-transport layouts build the local checkout. The manual **Matched transport comparison** workflow accepts a runner, provider and layout.

```sh
MATCH_HANDSHAKE=nettle MATCH_SHARED=1 bash scripts/build-matched.sh
node tests/matched.mjs --shared
LAYOUT=shared bash scripts/receive-lab.sh
LAYOUT=isolated bash scripts/receive-lab.sh
LAYOUT=refresh bash scripts/receive-lab.sh
```

To reproduce the diagnostics, choose **WebSocket CPU placement** and select `split` or `lanes`. The [workflow](../.github/workflows/placement.yml) builds a separate Native AOT binary with diagnostic counters, runs the protocol and timer tests and invokes the placement driver. It uses OpenSSL. Rebuild the common library with the selected provider before switching studies.
