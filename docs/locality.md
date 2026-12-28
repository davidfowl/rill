# WebSocket scheduling and CPU placement

**The same server can clear 300K updates/s at saturation and miss a 300K/s arrival schedule.** The client can delay a send before starting its latency clock. In these runs the delay was much larger than the time between sending an update and verifying its reply.

[One listener and four workers](single-process.md) · [Optimized comparison](#optimized-comparison-with-sixteen-slots-per-sender) · [Worker and client trials](../benchmarks/results/locality/idle/summary.md) · [Arrival measurement](pacing.md) · [Kernel costs](kernel.md)

## Should a worker poll again before sleeping?

The [earlier pilot](../benchmarks/results/matched/exploratory/README.md) used independent applications. The new [diagnostic build](../scripts/compare-idle.sh) uses the matched WebSocket application and Linux level-triggered epoll. After a turn leaves the run queue empty, each worker gets up to zero, four or sixteen extra nonblocking poll attempts. Each miss returns to the top of the loop for timers and admissions. Only a new connection turn restores the budget. A worker that stays idle returns to a blocking wait. This experiment is compiled out of ordinary builds.

Two senders shared CPUs 0 and 2. Two Rill workers shared CPUs 1 and 3. Each sender had 32 slots. Every row uses global shuffling, FIFO verification and a fresh JIT server with Server GC, heap deadlines and Balanced scheduling. The probe order rotated over three rounds.

| Extra polls allowed | Polls/update | Voluntary server switches/1k | Server µs/update | Client µs/update | k updates/s |
|---:|---:|---:|---:|---:|---:|
| 0 | 0.54 | 158 | 5.90 | 8.44 | 228.6 |
| 4 | 1.20 | 140 | 6.46 | 8.91 | 212.5 |
| 16 | 2.84 | 102 | 8.57 | 9.64 | 186.8 |

Extra probes reduced voluntary switches. They also consumed more CPU and failed to improve median throughput. [All runs](../benchmarks/results/locality/idle/pressure.csv) are included. Linux reported nearly 20% guest steal time during the slowest trial. The ranges overlap. Keep the ordinary blocking wait.

## Does it help if the sender and worker share a CPU?

The [pilot](../benchmarks/results/locality/pilot.csv) varied sender count, placement and window size with one second of warm-up. `base` and `base3` used the two disjoint masks above, adding CPU 4 for the third sender. `few` paired two pinned senders with two workers on 0 and 2. All other runs used CPUs 0 through 3 on both sides. `free` used process masks, `mix` pinned individual threads with a global shuffle, and `same`, `wide` and `small` paired senders and workers with 16, 32 and 8 slots. The last configuration reached 317.2K updates/s. The follow-up used three fresh runs and two seconds of warm-up.

Four sender threads and four workers now share four logical CPUs. Both sides pin thread *i* to CPU *i*. Each sender keeps up to eight requests outstanding. In both configurations it visits 1,024 sockets in random order. In the global shuffle its sockets span workers. In paired order it visits only sockets admitted to the worker sharing its CPU. Both use the diagnostic binary with zero extra polls. Compare these two rows to each other. The earlier split test had a different worker count and window.

| Socket order | k updates/s | Range | Send-to-verification p99 | Server µs/update | Client µs/update |
|---|---:|---:|---:|---:|---:|
| Global shuffle | 218.4 | 181.5–226.9 | 488 µs | 7.03 | 9.40 |
| Paired | 300.3 | 293.0–309.6 | 177 µs | 6.24 | 7.06 |

The paired server and client used nearly the full four-CPU quota. At 300K scheduled arrivals/s the pair verified a median 296.7K/s within four seconds. The p99 after dispatch was 180 µs, but p99 from scheduled arrival was **209.7 ms**. At 330K/s the pair verified 273.6K/s in the window. The same generator ultimately verified every update, including catch-up. Neither result establishes client headroom.

This setup takes advantage of Rill's round-robin admission. Tokio can move a task between workers. The C++ peer uses the kernel's reuse-port distribution. Sending the same socket order to those servers would not guarantee the same CPU placement.

## Equal placement for three runtimes

The [multi-process harness](../benchmarks/Rill.Benchmarks/WebSocketHosts.cs) starts four independent single-worker servers. A single client process opens 1,024 TCP sessions to each of the four ports, in round-robin order. Sender *i* visits the sockets of endpoint *i* in a seeded random order. Each pair shares a logical CPU. There is one clock, one start barrier, one merged latency histogram and one 4,096-session workload. No per-process rates or percentiles are added together.

```mermaid
flowchart LR
    T[Shared arrival schedule] --> A[Sender 0]
    T --> B[Sender 1]
    T --> C[Sender 2]
    T --> D[Sender 3]
    subgraph CPU0
        A <-->|1,024 TCP sessions| S0[Server 0]
    end
    subgraph CPU1
        B <-->|1,024 TCP sessions| S1[Server 1]
    end
    subgraph CPU2
        C <-->|1,024 TCP sessions| S2[Server 2]
    end
    subgraph CPU3
        D <-->|1,024 TCP sessions| S3[Server 3]
    end
```

Each process runs the [same compiled application](matched.md) with its own event loop and timers. The client masks every update, never pipelines a socket, verifies the sequence and signed total on each reply and checks one three-second idle expiry per server. There are eight outstanding slots per sender. A two-second warm-up precedes four seconds of measurement. The 330K/s schedule requests 1,320,000 verified replies, including a final drain if needed. Server order rotates. The arrival modes alternate in each round. Tables give medians of three runs per setting.

The client samples CPU and memory of all four server processes. RSS sums count the same shared library mappings multiple times. Comparing these numbers to the single-host idle memory budget would be misleading. Each Rill process is a standard Native AOT build. The launcher sets `DOTNET_PROCESSOR_COUNT=2` so a one-CPU affinity mask can still use Server GC, verified at startup. Each worker and its GC threads share that one allowed CPU.

## Linux scheduling policy

The [short pilot](../benchmarks/results/locality/policy-pilot.csv) launched both sides under the Linux batch scheduling policy, then under the normal policy, then under batch again. On this host changing the policy reduced how often a sender was preempted. The following comparison runs every peer under the [normal inherited policy](../benchmarks/results/locality/shards/summary.md) and then under [SCHED_BATCH](../benchmarks/results/locality/batch/summary.md). The scheduling class applies to **both processes in a pair**. The two matrices ran sequentially. Guest steal and cgroup throttling varied, so the change in throughput cannot be attributed entirely to policy.

| Server | Policy | k updates/s | Send p99 µs | Server µs/update | Client µs/update | Client involuntary switches/1k | Sum RSS MiB |
|---|---|---:|---:|---:|---:|---:|---:|
| Rill Native AOT | Normal | 316.3 | 194 | 5.94 | 6.69 | 467.68 | 24.55 |
| Tokio | Normal | 258.0 | 203 | 7.31 | 8.17 | 332.78 | 23.10 |
| C++ epoll | Normal | 302.6 | 161 | 6.23 | 6.94 | 772.53 | 20.55 |
| Rill Native AOT | Batch | 347.0 | 152 | 4.87 | 6.65 | 0.27 | 24.55 |
| Tokio | Batch | 344.8 | 175 | 5.18 | 6.40 | 0.22 | 23.11 |
| C++ epoll | Batch | 383.3 | 149 | 4.08 | 6.29 | 0.25 | 20.55 |

The most consistent change is the drop in involuntary client switches. Under batch scheduling, each server showed about one voluntary switch per eight updates, close to the sender window. The [Rill](../benchmarks/results/locality/batch/match-aot-threads.txt), [Tokio](../benchmarks/results/locality/batch/match-tokio-threads.txt) and [C++](../benchmarks/results/locality/batch/match-cpp-threads.txt) thread snapshots show the batch policy in the CLS column. These snapshots are spot checks. Linux controls preemption and the number of messages served between switches.

In the batch trials, Rill and Tokio had similar median throughput with overlapping ranges. C++ had the highest median and the lowest server CPU cost. The difference in kernel CPU between Rill and C++ was only 0.11 µs/update. That leaves user CPU worth investigating under this particular layout. A separate client machine would change both the wakeup behavior and the CPU budget.

### Is there generator headroom?

At 330K scheduled arrivals/s with the batch policy, Rill verified a median 328.1K/s within the four seconds. Tokio verified 316.2K/s and C++ 317.8K/s. Rill's median p99 dispatch lag reached 124.6 ms. Counting the 152 µs p99 from dispatch alone would hide that delay. [Per-run results](../benchmarks/results/locality/batch/pressure.csv) include lag, verification times, CPU, throttling and switches for the entire measurement including catch-up.

The same generator sustained more than 350K verified updates/s with C++ in all three unpaced batch runs. It can handle that many requests under favorable placement. There is still no independent proof of spare client capacity at a fixed 300K/s arrival rate against Rill. Each sender shares CPU time with its server and spins between scheduled arrivals. The experiment shows how a change in client scheduling can move a server ranking.

## Does the timer index explain the user CPU gap?

Under batch scheduling Rill used a median **1.17 µs** of user CPU per update versus **0.49 µs** for C++. To isolate timer costs, a [separate rotation](../benchmarks/results/locality/timers/summary.md) compared the same Native AOT binary with the heap or the [hierarchical wheel](deadlines.md). All three-second deadlines stayed enabled. Each sender had either eight or sixteen outstanding slots.

| Timer | Slots per sender | k updates/s | Send p99 µs | Server user µs/update | Total server µs/update |
|---|---:|---:|---:|---:|---:|
| Heap | 8 | 345.4 | 138 | 1.21 | 4.89 |
| Wheel | 8 | 341.2 | 156 | 1.08 | 4.86 |
| Heap | 16 | 352.3 | 275 | 1.20 | 4.89 |
| Wheel | 16 | 353.4 | 258 | 1.08 | 4.73 |

The wheel saved about 0.12 µs of median user CPU at both window sizes. Doubling the window halved voluntary server switches per thousand updates and increased p99. The wheel with sixteen slots met the throughput and send-to-verification latency thresholds in all three runs. It still missed the 4.5 µs CPU goal on the median. This is an unpaced, Rill-only sensitivity test. Keep the eight-slot results above for comparisons across runtimes.

## What changed in the Native AOT code?

The standard Linux x64 Native AOT build leaves a six-byte method that returns a constant indicating whether the server uses protocol callbacks. The matched worker loop has three direct calls to this getter and the connection service method has two. In a separate build with `OptimizationPreference=Speed`, [disassembly](../benchmarks/results/locality/codegen/calls.csv) showed no remaining calls to the getter in either method. The loop shrank from 1,730 to 1,571 bytes. Service grew from 1,720 to 1,759 bytes. These are static call sites. Some are reachable only on particular branches. Many other code generation decisions change with this flag.

The [four alternating trials](../benchmarks/results/locality/codegen/summary.md) used the same client, compiled parser, batch scheduling, wheel deadlines and sixteen outstanding requests per sender. Both variants were built with .NET SDK 10.0.405. Here `aot` and `aot-speed` refer only to the build profile.

| Native AOT | k updates/s | Send p99 µs | Server user µs/update | Total server µs/update | Sum RSS MiB |
|---|---:|---:|---:|---:|---:|
| Standard | 358.6 | 293 | 1.04 | 4.64 | 24.62 |
| Speed | 367.5 | 295 | 0.93 | 4.47 | 25.29 |

The speed build cleared 300K/s, 500 µs p99 and 4.5 µs CPU per update together in [three of four saturation runs](../benchmarks/results/locality/codegen/pressure.csv). The third used 4.73 µs. The throughput ranges overlap. The [executable](../benchmarks/results/locality/codegen/manifest.txt) grew by 143,264 bytes and the sum of four processes’ RSS increased by 0.67 MiB. This is an opt-in build for the benchmark host. It changes no application or package defaults.

## Optimized comparison with sixteen slots per sender

A [fresh three-way rotation](../benchmarks/results/locality/optimized/summary.md) tested the selected configuration. Every peer used the same four single-worker processes, four co-located client threads, sixteen outstanding slots per sender, OS batch policy and shared compiled protocol. Rill used the speed build and wheel. The Rust and C++ binaries were unchanged. This matrix uses 300K/s for scheduled arrivals, separate from the earlier 330K/s experiment on eight slots.

| Runtime | Saturated k/s | Send p99 µs | Server µs/update | Client µs/update | Sum RSS MiB | Unverified at 4 s paced | Paced p99 from scheduled time |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 383.1 | 277 | 4.42 | 6.01 | 25.41 | 71 | 32.104 ms |
| Tokio | 358.2 | 316 | 4.96 | 6.22 | 23.08 | 21,616 | 138.000 ms |
| C++ epoll | 388.5 | 286 | 4.05 | 6.24 | 20.55 | 74 | 29.363 ms |

**Rill exceeded 300K/s while using less than 4.5 µs server CPU per update and staying below 500 µs send-to-verification p99 in each of three saturation trials.** The highest CPU cost was 4.495 µs, near the resolution limit of process CPU sampling. Rill was ahead of Tokio in each saturation round. C++ had higher median throughput and used less server CPU and resident memory. The Rill and C++ throughput ranges overlap.

At 300K scheduled arrivals/s, Rill verified a median 1,199,929 of 1,200,000 replies within four seconds. It finished all outstanding work. The send-to-verification p99 was 318 µs. However, 10.14% of replies missed 500 µs from the intended send time. Dispatch lag accounted for most of the tail. CPU per update was about 4.50 µs on the server and 8.82 µs on the spinning client. These results do not demonstrate spare client capacity. Guest steal also differed across peers, particularly on the [paced Tokio runs](../benchmarks/results/locality/optimized/pressure.csv).

This comparison isolates a Linux loopback deployment. It has four separate servers, a controlled sender assignment and a shared CPU quota. It does not establish a win on a single server or a separate network host. The ordinary deployment and its memory comparison remain in the [README](../README.md#benchmarks).

## Reproduce on Linux

Use the [matched dependencies](native.md#reproduce), .NET 11 Native AOT tools, GNU binutils, Node.js and util-linux. Allow over 4,096 file descriptors. Replace the CPU lists with four allowed logical CPUs. Choose fresh results directories. Run one matrix at a time. `chrt` changes the policy only for the launched command and its descendants.

```sh
bash scripts/build-matched.sh
MATCH_SPEED=1 bash scripts/build-aot.sh
node tests/matched.mjs --aot --aot-speed
node tests/shards.mjs
base=artifacts/locality
TWO_CPUS=0,2 RILL_SERVER_CPUS=1,3 RESULTS="$base/idle" bash scripts/compare-idle.sh
export FOUR_CPUS=0,1,2,3
RESULTS="$base/shards" chrt --other 0 bash scripts/compare-shards.sh
RESULTS="$base/batch" chrt --batch 0 bash scripts/compare-shards.sh
SHARD_TIMERS=1 RESULTS="$base/timers" chrt --batch 0 bash scripts/compare-shards.sh
RESULTS="$base/codegen" chrt --batch 0 bash scripts/compare-codegen.sh
node scripts/aot-calls.mjs > "$base/codegen/calls.csv"
MATCH_PEERS=1 RESULTS="$base/optimized" chrt --batch 0 bash scripts/compare-codegen.sh
for study in idle shards batch timers codegen optimized
do
  node scripts/locality-report.mjs "$base/$study"
done
```

The [report](../scripts/locality-report.mjs) checks the complete matrix, per-run request counts, active connections, timer expirations, bounded outstanding work and timing consistency before computing medians. Process CPU comes from snapshots spanning each run. Linux reports kernel CPU here as total minus user time. Individual medians can come from different runs. The [wire library and executable hashes](../benchmarks/results/locality/batch/manifest.txt) identify the measured builds. The timer follow-up adds a client-side launch option for the wheel and reuses the same server binary.
