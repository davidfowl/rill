# Does cheaper socket interop speed up Rill?

For the current buffer lifetimes, JIT listings and Native AOT costs, see [passing spans to native calls](span-interop.md).

[Measured source](https://github.com/davidfowl/rill/commit/3838d8fcd31022fb017a41f0f6c07ca5cd602a6b) · [Hosted runs](https://github.com/davidfowl/rill/actions/runs/52235072406) · [CPU profiles](tokio-cpu.md#what-the-compilers-generated)

**Keep normal binding.** Direct linking shrank the generated send and receive stubs on both architectures. Across 375 application trials, neither alternative consistently reduced server CPU per verified update. On the hosted EPYC, both cost more scheduled WebSocket CPU than regular Rill in all five rounds. The native helper would also require an extra build and a different contract for the last error.

## Socket cost

The full exchange covers both TCP endpoints on one CPU. Each time is the median of 12 processes. The last three columns show bytes per managed receive stub in the optimized server. The send stubs have the same sizes. Each bridge also needs a native function and error translation in the caller.

| Host and diagnostics | Rill ns | Direct ns | Bridge ns | Rill bytes | Direct bytes | Bridge bytes |
|---|---:|---:|---:|---:|---:|---:|
| [Local EPYC 9V74](../benchmarks/results/socket-calls/local/calls.md) | 3,620 | 3,681 | 3,828 | 256 | 231 | 136 |
| [Hosted EPYC 7763](../benchmarks/results/socket-calls/x64/calls.md) | 12,740 | 12,764 | 12,864 | 256 | 231 | 136 |
| [Neoverse N2](../benchmarks/results/socket-calls/arm64/calls.md) | 5,089 | 5,086 | 5,037 | 316 | 276 | 176 |

Every timed probe interval reported zero managed bytes. The archived [local](../benchmarks/results/socket-calls/local/wrappers.asm), [hosted x64](../benchmarks/results/socket-calls/x64/wrappers.asm) and [Arm64](../benchmarks/results/socket-calls/arm64/wrappers.asm) disassemblies show where the size difference comes from. Direct removes the resolver branch, most of which runs only on first use. The bridge removes the unconditional errno calls. Its native functions add a combined 64 bytes on x64 and 72 on Arm64.

## What happens under traffic?

These are medians of five application runs per server using regular Rill. Follow the host links for the ranges, the two experimental builds, client CPU, fairness and memory. Scheduled p99 starts at the intended arrival. Each row uses a single machine. All three Rill builds used less than 7 MiB of whole-process RSS at 4,096 idle WebSockets in all 45 idle trials.

| Host | Server | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled WS k/s | Scheduled CPU µs | Scheduled p99 ms | Idle MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| [Local 9V74](../benchmarks/results/socket-calls/local/summary.md) | Rill | 112.45 | 8.43 | 472.83 | 314.98 | 3.63 | 0.933 | 4.68 |
| | C++ epoll | 131.81 | 8.76 | 486.30 | 314.98 | 3.53 | 0.478 | 5.19 |
| | Tokio | 142.00 | 8.41 | 450.32 | 314.98 | 4.15 | 1.100 | 8.42 |
| [Hosted 7763](../benchmarks/results/socket-calls/x64/summary.md) | Rill | 48.23 | 2.29 | 175.03 | 182.88 | 10.56 | 2,836.800 | 6.16 |
| | C++ epoll | 84.37 | 2.36 | 182.34 | 187.38 | 10.11 | 2,662.000 | 7.27 |
| | Tokio | 85.39 | 2.32 | 176.46 | 174.17 | 11.27 | 3,322.300 | 9.71 |
| [N2](../benchmarks/results/socket-calls/arm64/summary.md) | Rill | 97.18 | 3.16 | 251.92 | 264.80 | 6.01 | 739.900 | 5.53 |
| | C++ epoll | 98.29 | 3.22 | 254.55 | 279.10 | 5.71 | 515.200 | 6.78 |
| | Tokio | 97.78 | 3.16 | 244.47 | 256.80 | 6.21 | 898.200 | 9.14 |

* **CPU.** Rill used less median scheduled server CPU than Tokio on each host. C++ used less than both. On N2 and the 7763, Rill's median system CPU alone reached 5.29 and 9.60 µs per scheduled update. Even eliminating all user CPU at those system costs would miss 4.5 µs. On the local EPYC the corresponding split was 2.97 µs system and 0.66 µs user.
* **Tail latency.** On the local EPYC, direct linking passed the scheduled rate, CPU and latency thresholds together in three trials, the bridge in two and normal binding in one. Across the same 6.3 million updates per build, Direct had 141,180 updates at least 500 µs late, versus 95,099 for Rill. Of the latter, 75,012 were already late at dispatch. For that late population, 91.24% of total elapsed time accumulated before dispatch. A separate [timer slack experiment](capacity.md#linux-timer-slack) measures how client wakeups contribute.
* **Throughput.** Within rounds, Direct's median change at WebSocket saturation was +0.73%, +0.01% and +1.21% in table order. It used less CPU in only 7 of 15 pairs. The bridge lost saturated rate in 11 of 15. On the 7763 the largest gap was HTTP. Rill spent 533.25 µs of system CPU per verified body and Tokio 244.31 µs. Both Rill alternatives stayed above 530 µs. These process counters cannot identify the kernel code responsible.

The [HTTP copy study](http-copy.md) investigates the system CPU gap with a single response buffer, syscall traces and sampled server and client stacks.

## What changed in the executable?

The earlier [WebSocket traces](tokio-cpu.md#which-linux-calls-differ) found one receive and one send per update on both Rill and Tokio. Rill's .NET wrappers did more work around those calls. The [build script](../scripts/build-socket-calls.sh) creates three independent copies of the same Linux runtime source to test whether that work matters.

| Build | Target of the managed stub | Error handling |
|---|---|---|
| Rill | Resolve the libc symbol on first use, then call through a cached pointer | Clear errno before each call, copy it into managed thread state on return |
| Direct | [Link recv and send at build time](../benchmarks/peers/SocketCalls/Calls.targets) | Same as Rill |
| Bridge | Link a small [C function](../benchmarks/peers/SocketCalls/bridge.c) per operation | On failure return negative errno, then [save it and return -1](../benchmarks/peers/SocketCalls/bridge.patch) in managed code |

All three retain the runtime's GC transitions around blocking-capable OS calls, the socket flags, interrupted-call retries and normal handling of partial transfers. The bridge leaves the last managed error untouched on success. The caller may only use it after a failure. Both alternatives are benchmark builds. The library has no new native dependency.

## Two different measurements

**Socket diagnostic.** One pinned process drives both endpoints of a loopback TCP connection. The [probe](../benchmarks/peers/SocketCalls/Program.cs) checks bad descriptors, empty reads, MSG_PEEK, short reads, EOF, partial writes and backpressure. It times empty reads, zero-length sends, peeks and a complete verified 22-byte request with an 18-byte reply. It includes the delegate call and checks inside each iteration. All six process orders run twice. The probe measures managed allocation only on its executing thread, independently of the [worker allocation tests](net11.md#separate-allocation-controls).

**TCP workloads.** The [comparison](../scripts/compare-socket-calls.sh) rotates five servers through five positions over five rounds on each host. Each round includes HTTP, Redis, WebSocket saturation, a scheduled WebSocket stream and a separate idle memory run. Each timed trial has two seconds of warm-up and four measured seconds. The controls are C++ epoll and Tokio with the same compiled [application protocol](../benchmarks/peers/matched/wire.c) and Nettle handshake. Rill uses .NET 11 Native AOT optimized for speed, Server GC, the hierarchical wheel, reply reuse and ready batch completion.

* Each of four workers shares a logical CPU with its client threads under Linux SCHED_BATCH. For WebSockets the [paired sender](ownership.md) shuffles sessions within its worker's round-robin admission group. The [six-stack study](net11.md) used disjoint CPU masks, different scheduling and two workers. Compare servers within the same experiment and host.
* The client verifies 1 MiB HTTP bodies over eight connections and all Redis values over 24 connections with 16 GETs per pipeline. The idle test measures whole-process RSS at 1, 1,024 and 4,096 WebSockets. Every connection must answer before and after sampling.
* Four of 4,096 WebSockets must expire. Each other session must progress with at most one outstanding update. The sender checks the sequence and total on every reply. At saturation each reply opens one of 16 slots. Under a 315K/s offer the senders reserve groups of up to 16 arrivals, sleep until the last one is due, then verify the group before refilling. A paced primer covers 39,375 updates.
* The scheduled rate counts replies verified by four seconds. CPU and scheduled p99 cover **all** 1,260,000 arrivals through drain. Each update keeps its own original deadline. The sender starts its dispatch clock before encoding. A late dispatch can reflect the time spent waiting for an earlier reply, scheduling delays or client work. See the [client capacity test](capacity.md).

## Reproduce

Use Linux x64 or Arm64 with at least four allowed logical CPUs, the .NET 11 SDK and Native AOT prerequisites, Node.js 24, Python 3, Rust with Cargo, Git, GCC with C++20, GNU binutils, patch, pkg-config and the Boost, fmt and Nettle development headers. Start from a clean checkout. The staged builds extract the runtime from HEAD. Alternatively, run the [manual workflow](../.github/workflows/socket-calls.yml).

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
node tests/matched.mjs
bash scripts/compare-socket-calls.sh
```

Set `FOUR_CPUS` to choose a comma-separated list of four logical CPUs. The driver prints the output directory and chooses a fresh one if a previous capture exists. To verify the archived records and regenerate the reports, run

```sh
for host in local x64 arm64; do
  dir="benchmarks/results/socket-calls/$host"
  node scripts/receive-report.mjs "$dir"
  node scripts/socket-report.mjs "$dir"
done
```

Each manifest identifies the runtime tree, build inputs, executables, kernel and CPU topology. The local run started at [3a11c72](https://github.com/davidfowl/rill/commit/3a11c722aa325d2b9959faea413903056cea3fa0) with the new experiment files in the working tree. The hosted revision includes those files. Both use the same runtime tree.
