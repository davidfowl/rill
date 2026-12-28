# Six transports with separate CPU budgets

**Rill met the ordinary HTTP and idle memory targets in every trial.** Across the two machines, its median HTTP rates were 100.72 and 102.62 Gbit/s. Median RSS at 4,096 idle WebSockets was 5.99 and 5.31 MiB, the lowest on each host. Rill missed 4M Redis GETs/s. It also missed all three scheduled WebSocket thresholds. Tokio led at WebSocket saturation on both hosts. C++ delivered the most verified replies within the 315K/s arrival schedule on each.

[Source](https://github.com/davidfowl/rill/commit/f55f602887c46ee313ce017b9b366c0fb68dab34) · [Two hosted jobs](https://github.com/davidfowl/rill/actions/runs/52213299547) · [EPYC records](../benchmarks/results/isolated315/x64) · [N2 records](../benchmarks/results/isolated315/arm64) · [Linux syscall traces](syscalls.md)

## What ran

Each server ran in its own process and loaded the same compiled [application protocol](../benchmarks/peers/matched/wire.c) on its host. Its event loop, scheduling, buffering and timer implementation belonged to that stack. Rill used speed-optimized Native AOT with Server GC, the hierarchical wheel, reply reuse and ready batch completion. Each trial started a new client and server. All six stacks rotated through three rounds per machine. Compare rows within a table. Three repetitions are enough to show variation and too few to resolve a small lead reliably.

The Linux client ran on CPUs 0 and 1 and the server on CPUs 2 and 3 under SCHED_OTHER. The [EPYC guest](../benchmarks/results/isolated315/x64/manifest.txt) exposed two hardware threads per core. Each side had both threads of one physical core. The [N2 guest](../benchmarks/results/isolated315/arm64/manifest.txt) exposed four separate cores. These are loopback transfers. Guest topology and kernel costs matter, and body throughput is independent of physical NIC speed.

The client checks every HTTP response byte, each Redis value and every WebSocket sequence and running total. HTTP uses ordinary sends of 1 MiB responses on eight connections. Redis pipelines 16 GETs on 24 connections. At WebSocket saturation, each verified reply opens one place in a 16-slot FIFO. At a 315K/s offer, two pinned senders claim consecutive groups of up to 16 arrivals after a paced primer. Socket order is globally shuffled. Four of the 4,096 sessions must expire and all remaining sessions must make progress. RSS comes from a separate idle test using Nettle for the opening handshake, with a five-minute deadline on every socket.

## Results

All columns are medians. Scheduled rate counts only replies checked before the four-second cutoff. Server CPU and scheduled p99 include the drain of all 1.26 million offered updates. The p99 clock starts at the target arrival before encoding, sending and verification.

### [EPYC 9V45](../benchmarks/results/isolated315/x64/summary.md)

| Stack | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled WS k/s | Scheduled CPU µs/update | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 100.72 | 3.383 | 202.97 | 182.518 | 8.56 | 2806.4 | 5.99 |
| C++ epoll | 101.45 | 3.350 | 205.84 | 190.869 | 8.30 | 2618.4 | 7.22 |
| Tokio | 105.57 | 3.363 | 221.07 | 179.924 | 9.36 | 2909.8 | 9.79 |
| libuv | 101.59 | 3.351 | 202.46 | 179.484 | 9.04 | 2976.6 | 7.95 |
| Netty | 99.85 | 3.347 | 199.61 | 161.342 | 10.19 | 3705.6 | 105.47 |
| Kestrel | 52.05 | 2.153 | 140.65 | 128.944 | 15.48 | 5729.5 | 80.47 |

### [Neoverse N2](../benchmarks/results/isolated315/arm64/summary.md)

| Stack | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled WS k/s | Scheduled CPU µs/update | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 102.62 | 3.173 | 218.90 | 209.091 | 7.15 | 1966.8 | 5.31 |
| C++ epoll | 100.03 | 3.083 | 212.68 | 211.329 | 6.96 | 1928.1 | 6.75 |
| Tokio | 99.48 | 3.289 | 232.66 | 171.800 | 9.18 | 3334.1 | 9.19 |
| libuv | 102.41 | 3.089 | 217.70 | 203.969 | 7.40 | 2112.3 | 7.59 |
| Netty | 92.07 | 2.804 | 159.79 | 136.722 | 12.70 | 5072.0 | 93.23 |
| Kestrel | 42.37 | 1.678 | 114.55 | 96.723 | 19.34 | 8768.1 | 80.63 |

### Why the saturation number is insufficient

Rill's send-to-verification p99 at the 315K/s offer was **160 µs on EPYC and 139 µs on N2**. Its scheduled p99 was **2.806 seconds and 1.967 seconds**. In both cases 99.99% of updates were already at least 500 µs late by dispatch. Dispatch includes waiting for previous replies. This is a growing queue.

| Host | Client cores | Server cores | Server system CPU share | Replies checked by cutoff | All three WebSocket targets |
|---|---:|---:|---:|---:|---:|
| EPYC | 1.86 | 1.59 | 90.7% | 57.9% | 0/3 |
| N2 | 1.91 | 1.50 | 90.3% | 66.4% | 0/3 |

System CPU share uses each trial's process CPU minus user CPU, divided by process CPU. Rill uses less server CPU per scheduled update than Tokio here. Each sender also comes close to consuming its own logical CPU. No transport demonstrates independent generator headroom at this rate on these runners. The [placement controls](syscalls.md#client-headroom-and-tcp-accounting) separate sender-to-worker mapping from pinning alone.

The [EPYC network records](../benchmarks/results/isolated315/x64/network.csv) also show uneven progress under HTTP load. The median ratio of the least to most productive Rill client was 59.4%, compared with Tokio's 98.0%. On N2 those ratios were 93.0% and 98.7%. This measures actual client progress. It cannot isolate server fairness from guest scheduling and client pressure.

## Allocation and correctness controls

The hosted [x64](../benchmarks/results/isolated315/x64/intervals.txt) and [Arm64](../benchmarks/results/isolated315/arm64/intervals.txt) diagnostics used the C# samples under the JIT with eight clients. Both warmed workers reported zero managed bytes on each workload and the follow-up windows. Each positive control allocated 4,120 bytes per worker.

A separate local Native AOT probe used two workers and the full workload counts. All nine [C# sample intervals](../benchmarks/results/syscalls/sample-workloads/allocations.csv) recorded zero managed bytes. The [matched probe](../benchmarks/results/syscalls/workloads/allocations.csv) **failed its strict zero-byte check**. In round two, one worker reported 64 bytes over 1,572,864 Redis GETs. The other eight workload intervals were zero. The [blank control and eight follow-up blocks](../benchmarks/results/syscalls/workloads/intervals.txt) on those same sockets were zero with no GC. The failure stays in the record.

### Can the allocation measurement allocate?

The [counter](../benchmarks/Rill.Benchmarks/AllocationLab.cs) reads `GC.GetAllocatedBytesForCurrentThread` inside a callback posted to the worker. Claiming the callback takes the timer queue lock. To isolate that operation, a [temporary build](../scripts/probe-timer-allocations.sh) also reads the worker counter immediately before acquiring the lock and just after entry. There are no connections. Each trial creates 24 servers in sequence with two workers each. It measures 128 snapshot intervals per worker after the first reading. The table combines three trials per variant, rotating order and using the same binary for repeats.

| Diagnostic | Intervals | Nonzero | Exactly 64 B at lock entry | Total bytes at entry | Other bytes |
|---|---:|---:|---:|---:|---:|
| [Original monitor](../benchmarks/results/syscalls/monitor) | 18,432 | 28 | 17 | 2,984 | 0 |
| [System.Threading.Lock](../benchmarks/results/syscalls/lock) | 18,432 | 6 | 0 | 720 | 0 |
| [TryEnter](../benchmarks/results/syscalls/try-lock) | 18,432 | 0 | 0 | 0 | 0 |

A 64-byte delta can occur without application traffic. This is a plausible source of the earlier reading. The original Redis trial lacks the additional counter, so assigning that allocation to the monitor would overstate the evidence. The first two diagnostics overlapped other test activity in the initial rotation. Event frequency is sensitive to contention. The nonblocking variant returns to the event loop when the lock is held. It can poll repeatedly with a deadline already due. It remains a diagnostic pending CPU, progress and deadline tests under sustained contention. See the [later timer gate study](timer-gate.md) for the production decision.

### Sampling without a timer callback

An [independent Native AOT diagnostic](https://github.com/davidfowl/rill/actions/runs/52218250650) asks each worker for its counter between turns. A single control thread publishes the request and wakes that worker. The worker publishes the byte count directly. This avoids scheduling a timer and acquiring its queue lock. The code is compiled only when both `AllocationProbe` and `WorkerSnapshots` are enabled.

The [x64](../benchmarks/results/worker-snapshots/x64) and [Arm64](../benchmarks/results/worker-snapshots/arm64) results each show zero managed worker bytes in 18,432 idle intervals and 180 two-worker intervals across the C# samples and matched applications. Each set of 180 includes 18 main intervals, 18 empty controls and 144 follow-ups. No GC counts increased during those intervals. Every positive control detected at least 4,096 bytes. Each main interval covered 1,024 HTTP responses, 1,572,864 Redis GETs or 524,288 WebSocket updates with 8, 24 or 4,096 clients respectively.

These results support zero steady-state managed worker allocations in the measured workloads. They exclude the clients, connection setup, teardown, native allocations and code outside the sampled workers. The earlier Redis delta remains unexplained. Reproduce with `MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh workers` on Linux with at least 8,400 descriptors available.

The [Autobahn rerun](../benchmarks/results/syscalls/autobahn.txt) against the C# sample matched the archived [517 cases](../benchmarks/results/websocket/cases.csv) byte for byte. It reported 514 passes, three informational cases and no failures.

## Reproduce

Use the [Linux build prerequisites](native.md) or the Matched transport comparison workflow with `isolated315` and `nettle` on the selected runner.

```sh
MATCH_SHARED=1 MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
node tests/matched.mjs --shared
LAYOUT=isolated315 bash scripts/receive-lab.sh
```

The manifest's `candidate` field identifies the one measured Rill revision. The generic driver's `baseline` field is unused in this six-stack mode. The [report](../scripts/receive-report.mjs) checks the rotation, byte counts, CPU accounting, expiration and cutoff counters. Saturation and scheduled latency are reported separately.

Run the allocation controls independently. The full counts need at least 8,400 available file descriptors. A nonzero worker reading fails the corresponding command after the original rows have been written.

```sh
MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh workloads
MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh sample-workloads
bash scripts/probe-timer-allocations.sh monitor
bash scripts/probe-timer-allocations.sh lock
bash scripts/probe-timer-allocations.sh try-lock
```

For the second and third rotations, rerun each printed output directory's `aot/Rill.Benchmarks` executable and save stdout as `repeat-2.csv` or `repeat-3.csv`. The second rotation starts with the blocking Lock variant, the third with TryEnter. Use `bash scripts/autobahn.sh` for the pinned conformance client.
