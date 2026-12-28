# Benchmark records

Transport throughput runs use TCP loopback on Linux. The poller diagnostics also run on Windows and macOS. Earlier studies use x64. The Arm64 studies identify the processor in each manifest. Compare like trials within a study. The client and server use the CPU limits and placement recorded in each study. A row from a different study can have a different warm-up, load pattern, runtime revision or GC setting.

| Study | Data | How to repeat |
|---|---|---|
| Rill and Tokio CPU profiles | [Local x64](tokio-cpu/local/summary.md) · [Hosted x64](tokio-cpu/x64/summary.md) · [N2](tokio-cpu/arm64/summary.md) · [V3 counters](tokio-cpu/v3/summary.md) | [CPU samples, syscall mix and generated assembly](../../docs/tokio-cpu.md) |
| Client io_uring sends and receives | [Xeon](ring-client/x64/summary.md) · [N2](ring-client/arm64/summary.md) | [Grouped TCP submissions](../../docs/ring-client.md) |
| Native AOT counters between worker turns | [x64](worker-snapshots/x64) · [Arm64](worker-snapshots/arm64) | [Allocation controls](../../docs/isolated315.md#sampling-without-a-timer-callback) |
| Six stacks with independent CPU masks | [EPYC](isolated315/x64/summary.md) · [Neoverse N2](isolated315/arm64/summary.md) | [315K/s schedule and saturation](../../docs/isolated315.md) |
| Linux admission and idle waits | [System calls](syscalls/runtime/calls.csv) · [Idle wakeups](syscalls/idle/summary.md) · [EPYC](syscalls/epyc/summary.md) · [Xeon](syscalls/x64/summary.md) · [N2](syscalls/arm64/summary.md) | [strace, TCP_INFO and worker placement](../../docs/syscalls.md) |
| C# WebSocket CPU, GC and memory | [TCP echo and counter](ws-cost/local/summary.md) · [Hosted x64](ws-cost/x64/summary.md) · [Arm64](ws-cost/arm64/summary.md) | [Callbacks, generated assembly and connection churn](../../docs/ws-cost.md) |
| WebSocket sender capacity | [EPYC](reserve/epyc/summary.md) · [Xeon](reserve/x64/summary.md) · [Neoverse N2](reserve/arm64/summary.md) | [Group scheduling and client CPU](../../docs/reserve.md) |
| Connection context inlining | [x64 callbacks](context/x64/context.md) · [Arm64 callbacks](context/arm64/context.md) · [x64 TCP](context/x64/summary.md) · [Arm64 TCP](context/arm64/summary.md) | [Inlined checks and timer conversion](../../docs/context.md) |
| WebSocket parser timestamps | [Late updates by stage](stamps/epyc/summary.md) · [Raw records](stamps/epyc/arrivals.csv) | [Timestamp correlation](../../docs/stamps.md) |
| WebSocket session placement | [EPYC](ownership/epyc/summary.md) · [Hosted x64](ownership/x64/summary.md) · [Arm64](ownership/arm64/summary.md) | [Matched worker and sender placement](../../docs/ownership.md) |
| WebSocket dispatch and verification | [EPYC](verification/epyc/summary.md) · [Hosted x64](verification/x64/summary.md) · [Arm64](verification/arm64/summary.md) | [Client capacity and delay](../../docs/verification.md) |
| Linux epoll output initialization | [x64 waits](waitbatch/x64/wait.md) · [Arm64 waits](waitbatch/arm64/wait.md) · [x64 workloads](waitbatch/x64/summary.md) · [Arm64 workloads](waitbatch/arm64/summary.md) | [Native AOT and network costs](../../docs/waitbatch.md) |
| C# WebSocket sample | [Autobahn](websocket/cases.csv) · [x64](websocket/x64/summary.md) · [Arm64](websocket/arm64/summary.md) · [Worker allocations](websocket/workloads-x64/allocations.csv) | [Protocol and results](../../docs/websocket.md) |
| Native waits, wakeups and admission | [Linux](pollers/repeat/linux/summary.md) · [macOS](pollers/repeat/macos/summary.md) · [Windows](pollers/repeat/windows/summary.md) | [Methods and earlier run](../../docs/native-pollers.md) |
| Arm64 matched transports | [Separate CPUs](arm64/isolated/summary.md) · [Shared CPUs](arm64/shared/summary.md) · [Timer control](arm64/refresh/summary.md) | [Benchmark design](../../docs/arm64.md) |
| WebSocket senders on Arm64 | [CPU split](arm64/split/summary.md) · [Thread counts and depth](arm64/lanes/summary.md) | [Method](../../docs/arm64.md#does-the-client-have-headroom) |
| Idle memory by WebSocket handshake provider | [Six transports on x64](handshake/x64/summary.md) | [Memory attribution](../../docs/handshake.md) |
| Native AOT worker allocations | [x64](worker-allocations/x64/allocations.csv) · [Arm64](worker-allocations/arm64/allocations.csv) | [Allocation probes](../../docs/footprint.md#native-aot-worker-allocations) |
| Connection timer refresh | [x64](refresh/x64/summary.md) · [Arm64](refresh/arm64/summary.md) | [Relative deadlines](../../docs/deadlines.md#relative-deadlines-on-the-connection-api) |
| Receive handoff and six matched transports | [Paired](receive/paired/summary.md) · [Shared](receive/shared/summary.md) · [CPU budgets](receive/split/summary.md) · [HTTP source alignment](receive/source/summary.md) | [Design and reproduction](../../docs/receive.md) |
| WebSocket epoll interval and slot placement | [Saturation](locality/dispatch/summary.md) · [Fixed arrivals](locality/dispatch-paced/summary.md) · [Lifetime counters](locality/dispatch/lifetime.csv) | [Poll interval study](../../docs/dispatch.md) |
| WebSocket dispatch delays and client CPU | [Full comparison](senders/summary.md) · [Thread timings](senders/phases.csv) · [Pilots](senders/pilots/README.md) | [Arrival groups and Linux scheduling](../../docs/senders.md) |
| HTTP and Redis with four pinned workers | [Throughput, CPU, latency, RSS and fairness](network/paired/summary.md) · [All trials](network/paired/network.csv) · [Pilot](network/pilot/network.csv) | [Worker and client placement](../../docs/network-placement.md) |
| WebSocket startup and drained reply reuse | [Controlled builds](locality/storage/summary.md) · [Optimized peers](locality/lean/summary.md) | [Storage and performance](../../docs/single-process.md#startup-and-reply-buffer-reuse) |
| One listener and four pinned workers | [Matched peers](locality/single/summary.md) · [Slot layout](locality/slots/summary.md) · [Arrival schedules](locality/arrivals/summary.md) · [Idle memory](locality/resident/summary.md) | [Setup and interpretation](../../docs/single-process.md) |
| WebSocket Native AOT code generation and optimized comparison | [Generated calls](locality/codegen/calls.csv) · [AOT builds](locality/codegen/summary.md) · [Three runtimes](locality/optimized/summary.md) | [Build profiles and results](../../docs/locality.md#what-changed-in-the-native-aot-code) |
| WebSocket CPU locality and Linux scheduling | [Worker polls](locality/idle/summary.md) · [Four hosts](locality/shards/summary.md) · [Batch scheduling](locality/batch/summary.md) · [Deadline index](locality/timers/summary.md) | [Placement and policy](../../docs/locality.md) |
| Rill Native AOT reply buffer ownership | [Resident memory](buffers/summary.md) · [Throughput and CPU](buffers/speed/summary.md) | [Reuse experiment](../../docs/footprint.md#reusing-output-in-the-shared-protocol) |
| WebSocket sender and worker placement | [Comparison](placement/summary.md) · [All trials](placement/pressure.csv) | [Linux thread placement](../../docs/kernel.md#does-pairing-each-sender-with-one-worker-help) |
| Paced WebSocket arrivals and missed deadlines | [Comparison](pacing/summary.md) · [All trials](pacing/pressure.csv) | [Generator timing](../../docs/pacing.md) |
| WebSocket memory, client wakeups and timed worker allocations | [C# samples](footprint/outputs/summary.md) · [shared control](footprint/summary.md) · [throughput](footprint/speed/summary.md) | [Native AOT and memory](../../docs/footprint.md) |
| Linux kernel CPU and readiness | [Batches](readiness/summary.md) · [calls](readiness/calls/summary.md) · [profiles](readiness/kernel) | [Kernel investigation](../../docs/kernel.md) |
| Shared protocols, WebSocket load generator and scheduler controls | [Three servers](matched/summary.md) · [Policy controls](matched/policies/summary.md) | [Matched trials](../../docs/matched.md) |
| Deadline refresh, bursts and memory | [Reset](deadlines/reset.csv) · [WebSockets](deadlines/refresh.csv) · [storm](deadlines/storm.csv) | [Timer study](../../docs/deadlines.md) |
| Linux stress and diagnostics | [Minute runs](deadlines/profile/soak.csv) · [all profiles](deadlines/profile) | [CPU, stacks and syscalls](../../docs/load.md) |
| Rill, Tokio and C++ epoll | [TCP](deadlines/native/network.csv) · [idle memory](deadlines/native/idle.csv) | [Native comparison](../../docs/native.md) |
| Rill 0.5 and Tokio, ordinary bytes and shared snapshots, including mixed traffic | [Tables](paths/summary.md) · [TCP trials](paths/network.csv) · [mixed trials](paths/mixed.csv) | [Path comparison and diagnostics](../../docs/profiling.md) |
| Rill 0.5 follow-up with alternating cache trials and a minute of WebSocket traffic | [Cache](paths/cache-recheck.csv) · [WebSockets](paths/soak.csv) | [Follow-up script](../../scripts/recheck.sh) |
| Server process diagnostics | [System calls](profile/syscalls.csv) · [runtime counters](profile/counters.csv) · [managed stacks](profile) | [Profile script](../../scripts/profile.sh) |
| Rill 0.2 and 0.3 scheduling, connection timers and memory | [Tables](timers/summary.md) · [trials](timers/trials.csv) | [Historical runs](../../docs/benchmarks.md#historical-02-and-03-linux-comparison) |
| Rill 0.4 protocol, timers, worker count, quantum and memory | [Tables](inline/summary.md) · [all files](inline) · [JIT](inline/jit.txt) | [Scheduler experiments](../../docs/benchmarks.md) |
| Rill 0.4 and Kestrel with Server GC, other peers carried over | [Tables](server-gc/summary.md) · [trials](server-gc/runtime.csv) · [idle memory](server-gc/idle.csv) · [minute-long stateful runs](server-gc/soak.csv) | [Peer instructions](../peers/README.md) |
| Initial five runtimes, .NET workstation GC | [Tables](workstation/summary.md) · [all files](workstation) | Set `RILL_GC=workstation` when running the peer comparison |

The historical source revisions are `e884b5a` (0.3) and `4d2eb79` (0.4). The optional `previous` control in the 0.5 path comparison uses a separate build of 0.4. Profiling changes the measurements. Never combine instrumented samples with the uninstrumented timing trials. Generated traces and binaries stay out of Git.
