# Rill under load

With **12,288 live WebSockets**, Rill used two worker threads and one acceptor. The Linux process settled at 14 OS threads including the runtime. The three Rill threads together occupied **124 KiB of resident stack mappings** at the last sample. The whole process used about 52 MiB of RSS. The largest cost in these runs was kernel CPU.

## A minute at saturation

[Verified trials](../benchmarks/results/deadlines/profile/soak.csv) · [Heap timeline](../benchmarks/results/deadlines/profile/heap-12288-process.csv) · [Wheel timeline](../benchmarks/results/deadlines/profile/wheel-12288-process.csv)

One run per index on the [same Linux host and workload](deadlines.md), heap first, three-second warm-up, two senders, two Balanced workers and Server GC. Each client verifies every sequence number and accumulated counter. Twelve clients per trial stop sending. Both runs observed exactly those twelve timeouts. All other connections still served updates at the end.

| Measurement | Heap | Wheel |
|---|---:|---:|
| Verified updates | 10,641,821 | 10,358,258 |
| Updates/s | 177,355 | 172,629 |
| Least / most updates on any active client | 861 / 873 | 838 / 849 |
| Server CPU seconds | 61.80 | 56.55 |
| Server CPU µs/update | 5.81 | 5.46 |
| Client p50 / p99 / p99.9 ms | 0.311 / 1.311 / 4.683 | 0.339 / 0.801 / 2.615 |
| Maximum ms | 66.003 | 212.135 |
| Updates at least 50 ms | 10 | 3 |
| Server allocation delta, bytes | 22,840 | 22,808 |
| Gen 0 collections | 0 | 0 |

These are closed-loop observations with shared host resources. The 212 ms stall is unresolved. The separate traces below cannot attribute it to JIT, CPU contention, the client or timer maintenance. The allocation deltas include control traffic. No forced collection or EventPipe attachment occurred during this pair.

## CPU and stacks

[Heap thread snapshot](../benchmarks/results/deadlines/profile/heap-12288-threads.csv) · [Wheel thread snapshot](../benchmarks/results/deadlines/profile/wheel-12288-threads.csv) · [Sampler](../scripts/linux-sample.mjs)

The one-second samples span the interior 58 seconds. CPU, context switches and faults below are last minus first. Thread totals include startup in the individual snapshot files. Context switches use the last observed values of sampled threads. The sampler can miss threads that exit between observations.

| Linux process | Heap | Wheel |
|---|---:|---:|
| User / kernel CPU seconds | 14.27 / 45.45 | 10.13 / 44.61 |
| Voluntary context switches | 3,261,622 | 3,946,765 |
| Involuntary context switches | 11,649 | 3,670 |
| Minor / major faults | 30 / 0 | 117 / 0 |
| Final RSS / proportional share / private, KiB | 53,296 / 29,942 / 18,772 | 53,324 / 35,102 / 19,440 |
| Peak observed / distinct observed / final OS threads | 15 / 15 / 14 | 15 / 15 / 14 |
| Final observed stack mappings | 14 | 14 |
| Virtual / resident stack mappings, KiB | 75,908 / 324 | 75,908 / 324 |

The final 14 consist of three Rill threads, four Server GC threads, the host main thread, finalizer, synchronization manager, EventPipe, debug pipe, debugger and signal handler. Both workers and the acceptor have 8 MiB writable virtual stack mappings each. Their resident mappings measured 48, 28 and 48 KiB. Virtual capacity differs from physical use. These are mapping sizes, not exact stack depth or peak bytes pushed.

Linux labels only the main stack reliably. The sampler reads each task's last observable user stack pointer in a syscall, finds the private writable mapping in `smaps` and deduplicates the matched regions. It exports no addresses. Threads that never expose a pointer or lack permission can be missing from the mapped count. RSS includes shared code and excludes socket memory in the kernel. PSS apportions shared pages and can change when other processes start or stop.

## Separate diagnostics

| Tool | Heap | Wheel | Interpretation |
|---|---|---|---|
| dotnet-stack | [4 managed stacks](../benchmarks/results/deadlines/profile/heap-stacks.txt) | [4 managed stacks](../benchmarks/results/deadlines/profile/wheel-stacks.txt) | Main waiting for control input, two event loops and one accept loop |
| dotnet-trace | [31.05% WaitNative](../benchmarks/results/deadlines/profile/heap-top.txt) | [32.38% WaitNative](../benchmarks/results/deadlines/profile/wheel-top.txt) | Sampled thread time includes blocked waits and diagnostics threads. It is not a CPU breakdown. |
| strace | [117,458 sends and reads](../benchmarks/results/deadlines/profile/heap-syscalls.txt) | [111,053 sends and reads](../benchmarks/results/deadlines/profile/wheel-syscalls.txt) | Each column gives the count of each syscall. No clone or clone3 during either attachment. |
| epoll waits | 18,072 | 17,128 plus 32 epoll_pwait2 | About 6.5 reads per wait in both traces, including the acceptor |

[System.Runtime counters](../benchmarks/results/deadlines/profile/counters.csv) recorded no GC pause, collection, managed thread-pool work or monitor contention in four one-second increments per server. Both still compiled methods. Stack reports, counters and five-second EventPipe traces were collected with 4,096 clients. Syscall counts came from separately traced 1,024-client runs including teardown. Attaching strace changes batching and service rate substantially. The data motivates reducing wakeups and measuring batch size before further tuning the timer fast path. A larger batch must also meet latency targets for other connections.

## Expiry bursts and retained memory

The [storm test](../benchmarks/Rill.Benchmarks/StormLab.cs) arms 2,048 connections for a common deadline, extends each timer 16 times and moves it back. Sixteen readers stop reading a 4 MiB response. Another client repeatedly checks echo latency around expiry. Four cohorts per combination reuse slots on the same server. The test verifies exact dispatch, no early callbacks, continued probe service, blocked output, closure, faults and rejection counts. All **32,768 callbacks** in the [controlled run](../benchmarks/results/deadlines/storm.csv) passed. The table uses medians of four per-run p99s and the worst callback in each group.

| Index and policy | Callback p99 lateness ms | Worst ms | Echo p99 µs |
|---|---:|---:|---:|
| Heap Balanced | 12.92 | 16.51 | 102 |
| Heap Steal | 27.83 | 37.04 | 198 |
| Wheel Balanced | 15.99 | 92.88 | 56 |
| Wheel Steal | 15.65 | 19.26 | 95 |

The [initial storm](../benchmarks/results/deadlines/baseline/storm.csv) had between one and sixteen stalled writes per cohort. A subsequent run failed a combined assertion without recording which condition failed. The new test sets SO_SNDBUF to 16 KiB on each designated slow socket, requires all sixteen to remain blocked and logs the individual counters on failure. The two sets use different pressure.

[Heartbeats](../benchmarks/results/deadlines/heartbeats.csv) used 128 clients, one worker and 100 aligned ticks each at 50 Hz. The first of three runs missed one period on 77 heap and 58 wheel callbacks. The [earlier locked wheel trial](../benchmarks/results/deadlines/baseline/heartbeats.csv) recorded 425 late callbacks and a 61.1 ms maximum. With [tiered compilation disabled](../benchmarks/results/deadlines/heartbeats-no-tier.csv), none of 76,800 callbacks missed a period. The worst was 19.68 ms. This small repeat cannot isolate the cause.

The [forced-GC memory sweep](../benchmarks/results/deadlines/memory.csv) used three fresh processes per index. For 4,096 idle WebSockets with five-minute deadlines the median managed growth was 737,304 bytes for each, about 180 bytes per connection over a warmed baseline. After all clients closed, 184,824 bytes remained above baseline for both. Arrays retain capacity. The empty wheel baseline was 4,728 bytes higher across two workers. For process RSS under Native AOT see the [separate idle comparison](native.md).

## Reproduce

Build Release first. The profile script needs Linux, Node 24, strace, the .NET diagnostic tools on PATH (tested with 9.0.661903), local attach permissions and enough descriptors and ephemeral ports for 12,288 clients. It attaches only to the child launched for that trial. Leave diagnostic files under the ignored artifacts directory. Stack traces and raw captures may contain host details.

```sh
bash scripts/stress-deadlines.sh
bash scripts/profile-load.sh all
```

Use `os` or `trace` to run a single phase. Set `CLIENTS` to a multiple of 1,024, `LOAD_SECONDS` to the desired duration and `RESULTS` for a new output location. Ensure that a complete active rotation fits within the three-second timeout.
