# Where does Tokio gain WebSocket throughput?

**The lead depends on how the client refills its queue.** With a continuous flow of requests Tokio can collect many ready sockets in one poll and keep more server CPU busy. Rill uses less server CPU per update on the local EPYC. With the same 16 slots and a client that waits for the entire group, Rill serves more updates. This reversal also happens with the arrival clock disabled.

[Local measurements](../benchmarks/results/tokio-cpu/local/summary.md) · [Hosted x64](../benchmarks/results/tokio-cpu/x64/summary.md) · [Arm64](../benchmarks/results/tokio-cpu/arm64/summary.md) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52219520874)

## Change the refill, keep the servers

Each server processes the same native application [wire function](../benchmarks/peers/matched/wire.c). Each has two workers on CPUs 2 and 3. Each client uses two senders on CPUs 0 and 1 and checks every masked update's sequence and running total. There are 4,096 upgraded TCP sockets in shuffled order, including four required idle expirations. The local Linux guest exposes five virtual CPUs with a four-CPU quota. All rates below are **medians of three fresh untraced runs**. Compare the ranges before drawing conclusions from small differences.

The [local window control](../benchmarks/results/tokio-cpu/local/windows.csv) rotates six combinations, with two seconds of warm-up and four measured seconds. Depth and refill apply per sender. Every active connection has at most one outstanding request. All variants use the [same client and server binaries](../benchmarks/results/tokio-cpu/local/windows.txt).

| Depth | Refill after verifying | Rill k/s | Tokio k/s | Rill server µs | Tokio server µs | Rill p99 µs | Tokio p99 µs |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 16 | 1 | 258.93 | 287.93 | 5.30 | 5.96 | 303 | 217 |
| 16 | 16 | 226.74 | 208.52 | 5.39 | 7.60 | 188 | 176 |
| 64 | 1 | 273.68 | 310.97 | 4.81 | 5.55 | 927 | 902 |

A deeper queue can buy throughput at the expense of latency. Neither 64-slot run demonstrates the scheduled target. These p99s start just before encoding. A scheduled run starts the clock at each intended arrival, even when the sender is waiting for credit.

## Where the work lands

The separate [main rotation](../benchmarks/results/tokio-cpu/local/pressure.csv) uses 16 slots throughout. Saturation refills one position. The 315K/s schedule issues groups of up to 16 from a shared arrival counter. The server and client each have a two-CPU budget. The slower side constrains the pair. CPU time includes all verified replies through the drain. The scheduled throughput counts only replies checked by the four-second cutoff.

| EPYC 9V74 | k/s | Server cores | Server user µs | Server kernel µs | Client user + kernel µs | Client kernel µs |
|---|---:|---:|---:|---:|---:|---:|
| Rill saturated | 281.15 | 1.49 | 0.66 | 4.27 | 6.33 | 5.73 |
| Tokio saturated | 290.61 | 1.75 | 1.34 | 4.77 | 5.46 | 4.76 |
| Rill at 315K/s | 232.55 | 1.26 | 0.74 | 5.13 | 6.98 | 6.25 |
| Tokio at 315K/s | 200.31 | 1.58 | 1.61 | 6.02 | 6.09 | 5.43 |

Throughput equals busy server cores divided by server CPU seconds per update in each saturated trial. Separate medians do not preserve that identity. At saturation Tokio consumed more server CPU but reduced the generator's kernel CPU by about 0.97 µs/update. Its server made 55 voluntary switches per thousand replies against Rill's 115. The client switched in the opposite direction. A switch can be caused by a wait for any resource. These counters support investigating wakeups and batch sizes and cannot assign a particular wakeup to an individual request.

## Where Linux spent CPU time

The [profiling revision](https://github.com/davidfowl/rill/commit/e00847d8e252628875f83bf352532e511b0cf425) used perf to sample both processes at 997 Hz for four seconds in dedicated nine-second diagnostic trials. Each kernel sample is grouped by the syscall on its stack. CPU-clock samples measure time executing, excluding time asleep. The table shows percentages of **all server CPU samples at saturation**. Percentages can differ from the fraction of hardware cycles. Kernel work charged to other threads, interrupts or the client may fall outside the server samples.

| Guest | Server | Samples | User | Kernel send | Kernel receive | Kernel epoll | Kernel futex | Other kernel |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| [EPYC](../benchmarks/results/tokio-cpu/x64/cpu.csv) | Rill | 7,491 | 8.6% | 66.6% | 11.2% | 7.7% | 0.0% | 5.8% |
| EPYC | Tokio | 7,615 | 15.0% | 66.0% | 10.2% | 3.2% | 1.5% | 4.1% |
| [Neoverse N2](../benchmarks/results/tokio-cpu/arm64/cpu.csv) | Rill | 6,052 | 9.4% | 58.5% | 13.0% | 13.8% | 0.0% | 5.3% |
| N2 | Tokio | 6,980 | 15.5% | 54.9% | 12.7% | 7.0% | 5.0% | 4.8% |

On N2, Tokio verified **233.14K/s** against Rill's **216.04K/s** at saturation. Rill used 7.16 µs of server CPU against 7.56 µs for Tokio. The generator used 9.21 µs with Rill and 8.50 µs with Tokio, consuming 1.99 and 1.97 cores respectively. The same generator spent 76.9% and 75.4% of its CPU samples in the kernel send path. Its two CPUs have only 6.67 µs per update at 300K/s. This rules out spare client capacity at those measured costs.

The hosted EPYC had both client threads on one physical core and both server threads on another. The local EPYC exposed a different topology. The hosted saturation medians were 211.83K/s for Rill and 204.22K/s for Tokio, with overlapping ranges. Rill led on both hosted machines at the 315K/s offer. Both missed the latency target by a wide margin.

The [N2 samples](../benchmarks/results/tokio-cpu/arm64/leaves.csv) include connection tracking, TCP socket lookup and polling. Rill's visible user paths include NotifyOwned and Service. Tokio's include the I/O driver, connection future and timer polling. On [x64](../benchmarks/results/tokio-cpu/x64/leaves.csv) both show TCP transmission and ACK processing. Some user symbols are unresolved. These loopback paths include the local network stack in both directions. A separate generator and a physical NIC can change the balance.

The x64 guest reported hardware cycles unsupported. The N2 [hardware counters](../benchmarks/results/tokio-cpu/arm64/hardware.csv) put 91.9% of Rill's server cycles and 85.1% of Tokio's in kernel mode at saturation. The 1.5-second counter windows have different amounts of work. Dividing by the entire nine-second run's update count would give an invalid cost per update.

## Hardware cycles per completed send

A [new runner](https://github.com/davidfowl/rill/actions/runs/52220186696) supplied a **Neoverse V3**. Treat this as a separate comparison from N2. The [counters](../benchmarks/results/tokio-cpu/v3/counters.csv) measure both server workers and the rest of their process for the same 2.5-second interval. A filtered syscall exit event counts only sendto calls returning exactly 18 bytes. Each interval was normalized before taking medians. All five events reported 100% counter running time. The filter itself costs CPU. The [diagnostic runs](../benchmarks/results/tokio-cpu/v3/diagnostics.csv) stay out of throughput rankings.

| V3 server | User cycles | Kernel cycles | Total cycles | User instructions | Kernel instructions |
|---|---:|---:|---:|---:|---:|
| Rill saturated | 1,131 | 13,177 | 14,309 | 2,081 | 22,213 |
| Tokio saturated | 2,296 | 13,491 | 15,789 | 2,725 | 22,167 |
| Rill at 315K/s | 1,269 | 13,732 | 15,001 | 2,248 | 23,455 |
| Tokio at 315K/s | 2,739 | 14,268 | 17,007 | 2,919 | 22,803 |

Rill spent **9.4% fewer server cycles per completed send at saturation** in this diagnostic. Most of the difference came from user space. The denominator is completed sends on the server. A client can verify a reply later, and partial sends would contribute work without increasing this counter. The full benchmark verifies state through the drain, separately from the counter window.

## Which Linux calls differ?

[Server strace](../benchmarks/results/tokio-cpu/local/trace.csv) sampled the same rolling 16-slot test in separate processes. Both made essentially one 22-byte receive and one 18-byte send per update. Neither issued epoll_ctl in that window. No empty receives appeared. Rill collected **3.91 events per epoll call**, compared with **21.35 for Tokio**. This corresponds to 256 versus 47 epoll calls per thousand sends. Tokio additionally took 864 futex calls over 24,731 sends. A tracer can stop every thread at syscall boundaries and change coalescing. These ratios describe the traced runs.

* [Rill](../src/Rill/Scheduler.cs) uses a private epoll instance and runnable queue per worker. The measured Balanced configuration uses level readiness, processes the returned batch and polls as soon as its local queue empties. It can wait with epoll_pwait2 for fractional millisecond timeouts or epoll_wait for whole milliseconds. Interest changes only when needed. A level-triggered read can return to the poller after replying without a speculative receive.
* [Tokio 1.48](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/runtime/scheduler/multi_thread/park.rs) shares one I/O driver among the runtime workers. It can see both workers' connections in one poll. The [scheduler](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/runtime/scheduler/multi_thread/worker.rs) checks the driver periodically and when it needs work. Its default event interval is 61 ticks. [Mio](https://github.com/tokio-rs/mio/blob/v1.2.6/src/sys/unix/selector/epoll.rs) uses edge-triggered epoll. Tasks track readiness, wakeups and timers separately.

The [hosted x64 syscall tracepoints](../benchmarks/results/tokio-cpu/x64/hardware.csv) confirm the direction without ptrace stops. At saturation Rill made 323 epoll entries per 1,000 sends and Tokio made 68. Both made 1,000 receive entries. Tokio also made 59 futex entries versus 0.04 for Rill. In the 315K/s group schedule the epoll gap narrowed to 448 versus 231, while Tokio's futex entries climbed to 171 per thousand sends. Counting tracepoints has overhead. The first Arm64 attempt requested an x64 epoll_wait tracepoint that was absent on that ABI. Only x64 has these entry counts. The script now selects epoll_pwait on Arm64.

At most 32 requests are pending in this test. Rill already has room for 64 events per worker. Increasing the event array size alone cannot combine readiness across workers. The [shared epoll experiment](paired-poll.md) varies readiness ownership and short-read behavior while keeping two workers and the same sender policies.

A fresh [three-workload Rill capture](../benchmarks/results/tokio-cpu/server-calls/calls.csv) shows one ordinary full-sized send per 1 MiB HTTP object and per 16-GET Redis batch in those windows. This is a loopback observation. Partial writes and backpressure are still required on real connections.

## What the compilers generated

The [Rill x64 listing](../benchmarks/results/tokio-cpu/local/rill.asm) comes from the optimized Native AOT host. The [Rust x64 listing](../benchmarks/results/tokio-cpu/local/tokio.asm) comes from the release Tokio binary. The listings cover complete socket wrappers and selected call sites in larger methods. They include cold paths. Counting static instructions cannot establish how many cycles executed.

* Rill specializes the shard for the matched protocol. Service directly calls OnRead. OnRead calls the native wire bridge. The 256-byte recv and send wrappers each clear errno, save arguments, enter a GC transition, call the cached target, return from the transition and read errno. The slow symbol resolution branch runs only on first use. The native wire bridge also has a transition.
* Tokio's connection future calls wire_step through a relocated pointer, resets and polls its timer and polls the TCP stream. Its read and write paths check readiness before calling Mio. The final Rust standard library wrappers are 53 and 68 bytes. They call recv and send and branch to read errno only on failure. The layers above those wrappers still cost CPU. The compiled send passes MSG_NOSIGNAL, as Rill does.

The [.NET 11 follow-up](socket-calls.md) measures direct linking and a native helper that reads errno on failure. Both keep the GC transitions. Suppressing them on arbitrary socket calls would expose the runtime to a thread stalled in the kernel.

## Reproduction

Use the [CPU profile workflow](../.github/workflows/tokio-cpu.yml) or build with the [matched Linux prerequisites](native.md), Nettle and the speed Native AOT settings from that workflow. The client uses P/Invoke. The Rill server uses Server GC, reply reuse, the timing wheel and ready batch completion. Hosted Native AOT binaries retain symbols. Local symbols live in the matching .dbg file.

```sh
bash scripts/profile-tokio.sh
node scripts/tokio-cpu-report.mjs artifacts/tokio-cpu
bash scripts/profile-tokio.sh windows
PROFILE_PERF=/usr/bin/perf bash scripts/profile-tokio.sh counters
dotnet run --file scripts/Codegen.cs -- tokio artifacts/tokio-cpu
bash scripts/trace-websockets.sh --all
```

On a local machine set PROFILE_PERF to a permitted perf executable to request the extra diagnostic trials. The local environment here denied perf_event_open. The hosted workflow samples only its own benchmark processes. Raw profiles and traces stay out of the archive. To regenerate the local comparison with the extra window table, put windows.csv and windows.txt from the second run beside pressure.csv before running the report again.
