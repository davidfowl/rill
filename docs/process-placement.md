# What does a process per CPU buy?

The [single-worker follow-up](one-worker.md) separates client and server CPU sets and varies the offered WebSocket rate.

**Keep the single listener as the reference deployment.** The local four-process layout cut Rill’s median scheduled WebSocket p99 from 9.79 ms to 2.14 ms. It still missed the 0.5 ms budget and raised total idle RSS from 4.70 to 15.58 MiB. On hosted Arm64 the latency difference was under a millisecond at over half a second of scheduled delay. Splitting processes does not solve the scheduling problem.

[Local EPYC 9V74](../benchmarks/results/process-placement/local/summary.md) · [Hosted EPYC 9V45](../benchmarks/results/process-placement/x64/summary.md) · [Hosted Neoverse N2](../benchmarks/results/process-placement/arm64/summary.md) · [Hosted runs](https://github.com/davidfowl/rill/actions/runs/52246570226)

## Rill by deployment

Medians of three trials per cell. WebSocket rate counts verified replies by the four-second cutoff at a 315K/s offer. CPU is server CPU per verified update. Dispatch and scheduled p99 start at the intended arrival time. The last column uses the same offer with additional work on the client.

| Host | Processes | HTTP Gbit/s | Redis M GET/s | Idle RSS MiB | WS k/s | CPU µs | Dispatch p99 ms | Scheduled p99 ms | Loaded k/s |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Local x64 | 1 | 125.71 | 8.317 | 4.70 | 314.988 | 3.79 | 9.64 | 9.79 | 314.984 |
| Local x64 | 4 | 117.53 | 7.762 | 15.58 | 314.988 | 3.52 | 1.95 | 2.14 | 314.988 |
| Hosted x64 | 1 | 137.18 | 3.606 | 6.05 | 258.858 | 6.98 | 849.80 | 850.00 | 226.251 |
| Hosted x64 | 4 | 132.10 | 3.601 | 21.37 | 280.234 | 6.72 | 478.40 | 478.60 | 233.064 |
| Hosted Arm64 | 1 | 93.65 | 3.117 | 5.65 | 275.303 | 5.94 | 564.50 | 564.60 | 243.878 |
| Hosted Arm64 | 4 | 99.56 | 3.153 | 19.36 | 272.817 | 5.80 | 565.40 | 565.50 | 254.707 |

* **WebSockets.** Zero of 18 normal paced Rill trials met all three requirements together. Local throughput held with extra client work, while single-process scheduled p99 rose to 28.64 ms. On the hosted x64 runner, the four logical CPUs were two pairs of SMT siblings. The single-process client and server consumed 8.40 and 6.98 µs/update respectively. Sustaining 315K/s at that combined cost would require about 4.84 logical CPUs. Arm64 needed about 4.55 at its measured cost. Both budgets exceed the four available. These runs cannot isolate server scheduling at the target rate. They motivate a client on dedicated physical cores and a rate sweep below saturation on each machine.
* **Transport comparisons.** With four processes, Rill’s median saturated rate exceeded Tokio’s on all three hosts. The smallest gap was only 0.34% locally. C++ epoll led on local x64 and Arm64. Rill led the hosted x64 saturation and HTTP medians. C++ led Redis on both x64 machines and libuv led on Arm64. Three trials do not establish a durable ranking for small gaps. See each host table for Netty, Kestrel, client CPU, progress and every threshold count.
* **Memory.** Single-process Rill stayed under 7 MiB RSS in all nine trials. Four processes missed in all nine, even though local aggregate PSS was 6.31 MiB. The [separate managed allocation study](footprint.md#worker-allocation-checkpoints) uses the sample protocols. No allocation claim follows from this native wire comparison.

## What changed in this experiment

A faster event loop can still miss deadlines when its client wakes late. This test asks two questions. Does dedicating a whole process to a CPU change the cost of handling a connection? Can the client sustain the offered traffic when asked to do extra work?

* **One process.** One listener, four event loops, each pinned to one of four logical CPUs. Rill, Tokio and C++ epoll expose this placement in the harness.
* **Four processes.** Four listeners, each with one event loop. The full process inherits one CPU before runtime startup. The client assigns each connection to a listener once. There is no proxy or routing work in the timed loop. This gives libuv, Netty and Kestrel the same placement as the other three servers. It duplicates per-process state and changes how connections are admitted. Compare all six **within this layout**.
* Both layouts use Linux loopback, SCHED_BATCH and the same four CPUs for client and server. Each connection stays with its original worker. The corresponding client thread is pinned to the same CPU. Check the CPU topology in each manifest. Two logical CPUs can share one physical core. Never pool results across hosts.

```mermaid
flowchart LR
  subgraph cpu[One logical CPU, repeated four times]
    C[Sender with 16 FIFO slots] -->|masked updates over TCP| L[Server loop]
    L -->|sequence and running total| C
  end
  W[One shared listener] -. one process .-> L
  P[One listener per CPU] -. four processes .-> L
```

### Work and accounting

* Each server uses the [same wire routines](../benchmarks/peers) and Nettle handshake. Rill runs the speed-optimized Native AOT build, Server GC, reply reuse, ready batch completion and the hierarchical wheel. Kestrel uses Server GC too. The single-CPU .NET replicas report two processors to the runtime to keep Server GC enabled. The OS still restricts each to one CPU. The script checks both affinity and GC mode.
* Three rotations interleave the controls with the six replica deployments. Each rotation moves the starting workload and server order. There are 162 fresh trials per machine. Two seconds of warm-up precede four measured seconds of traffic. HTTP verifies every byte of 1 MiB ordinary writes over eight connections. Redis verifies 16 GETs per pipeline over 24 connections. No sendfile or preverified responses.
* Each WebSocket trial starts 4,096 sessions. Four unrefreshed timers must expire after three seconds. Each of the 4,092 active sessions has one update outstanding at most. The client verifies the sequence and signed running total. Saturation refills one slot at a time. A paced primer verifies 39,375 updates before the measured offer of 315,000/s. Each sender sleeps until its group of up to 16 is due, with 1 ns timer slack. The loaded control adds at least 1 µs of thread CPU per update after the group is due. The sender counters record the actual added work.
* A rate pass counts only replies verified by the cutoff. We charge server and client CPU and scheduled latency through the last verified response. Dispatch lateness precedes encoding. Reply latency starts at encoding. The percentiles cannot be added. Backpressure from a full FIFO can delay dispatch, as can the host scheduler. A pass with extra work is evidence of headroom for that specific perturbation. The colocated client still competes for CPU.
* Idle memory uses separate processes, five-minute deadlines and 4,096 upgraded sessions. The client verifies an update before sampling and another before closing. Sum all processes for the deployment. RSS charges each mapping in each process. PSS shares the charge. The memory target uses RSS. Neither number measures managed allocation rate.

### Reproduce

Use the [manual Linux workflow](../.github/workflows/process-placement.yml) for tool versions, packages, build flags and wire checks. After its build step run the following commands from a clean checkout. The script prints a fresh directory if the default already exists.

```bash
bash scripts/compare-processes.sh
node scripts/process-report.mjs artifacts/process-placement
```

The [first local attempt](../benchmarks/results/process-placement/pilot/) stopped after nine WebSocket trials because the script omitted the worker count from the first HTTP command. The [first hosted attempt](https://github.com/davidfowl/rill/actions/runs/52246405206) used the same command. All comparisons restart from round one after the [argument fix](https://github.com/davidfowl/rill/commit/b2b928d3b981431965efe4d5e9271bb443fc605c). No pilot observations enter the tables.
