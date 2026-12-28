# How much can one WebSocket worker serve?

The [reply order study](reply-waits.md) follows up by counting voluntary context switches during verification and varying the order of reads without changing sends.

**A third sender reduced Rill’s median saturation rate on all three hosts.** The server was already using almost a full logical CPU with two senders. On the local EPYC the extra sender coincided with a rise from 5.84 to 7.30 µs of server kernel CPU per update. Server user CPU moved from 0.71 to 0.78 µs. Any transport comparison here depends on how the client delivers work.

[Local EPYC 9V74](../benchmarks/results/one-worker/local/summary.md) · [Hosted Xeon 6975P-C](../benchmarks/results/one-worker/x64/summary.md) · [Hosted Neoverse N2](../benchmarks/results/one-worker/arm64/summary.md) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52252399234)

## Saturated traffic

Rates are thousands of verified stateful updates/s. Compare within a row. Each cell is the median of three fresh processes. The last two columns are Rill’s CPU cost and the number of voluntary client context switches per thousand replies.

| Machine | Senders | Rill | Tokio | C++ epoll | Rill µs/update | Client switches/1K |
|---|---:|---:|---:|---:|---:|---:|
| Local EPYC | 2 | 149.43 | 132.62 | 149.46 | 6.57 | 300.0 |
| Local EPYC | 3 | 121.89 | 137.60 | 147.69 | 8.08 | 524.4 |
| Hosted Xeon | 2 | 236.51 | 228.90 | 248.71 | 4.22 | 398.5 |
| Hosted Xeon | 3 | 227.71 | 222.49 | 234.12 | 4.39 | 452.0 |
| Hosted N2 | 2 | 143.03 | 142.78 | 158.56 | 6.99 | 204.0 |
| Hosted N2 | 3 | 127.04 | 131.88 | 129.32 | 7.87 | 414.6 |

Rill’s medians led Tokio in four of six comparisons. C++ led Rill in all six. The 0.03K/s local gap with two senders is too small to rank. On the Xeon, CPU 3 runs the server and CPU 1 shares its physical core. CPU 2, added for the third sender, shares a physical core with CPU 0. The two sides have distinct CPU masks but still compete for hardware.

## Can the client handle extra work?

* **Xeon.** At 120K/s Rill verified 119,995/s by cutoff with 210 µs scheduled p99 and 4.21 µs server CPU/update. The added client work measured 1.015 µs/update. The verified rate held with 241 µs p99 and 4.38 µs server CPU. All six 120K/s trials cleared the latency target. At 150K/s without extra work two of three passed. Client capacity is demonstrated for this perturbation at 120K/s. Independent capacity at 300K/s is still open.
* **N2.** Scheduled p99 was 344 µs at 90K/s and 348 µs with extra client work. Both configurations passed the latency target in all three rounds. At 120K/s the server consumed one full CPU. Median throughput fell short at 111,713/s and scheduled p99 climbed to 284.6 ms. The median reply p99 after dispatch was only 422 µs. A full FIFO can delay the next send.
* **Local EPYC.** No implementation met the latency target in any paced trial. Even at 60K/s the Rill server used only 0.30 cores but dispatch p99 was already 3.97 ms. CPU saturation alone cannot explain the misses. At 120K/s, Rill used 0.98 cores and verified 116,910/s by cutoff. The measurements cannot distinguish all causes of the waits.

None of the single-worker runs reached the project’s 300K/s target. Multiplying one worker’s throughput by a core count does not establish scaling. At a fixed total number of outstanding requests, a useful follow-up is to measure which client reads block and how many replies each wakeup covers.

## What the experiment isolates

The [process placement study](process-placement.md) showed how much an event loop and sender can gain by sharing a CPU. To see which side runs out of capacity first, isolate a single server loop. Its acceptor, poller, timers and any runtime helper threads all share **one logical CPU**. The client process has the other three. The harness checks every visible thread’s affinity on both sides before starting the clock and after the final drain.

```mermaid
flowchart LR
  subgraph Client["Client process · three logical CPUs"]
    A["Sender 1"]
    B["Sender 2"]
    C["Sender 3 when enabled"]
  end
  subgraph Server["Server process · one logical CPU"]
    P["Native TCP event loop"]
    T["Idle deadlines"]
    P <--> T
  end
  A <-->|TCP| P
  B <-->|TCP| P
  C <-->|TCP| P
```

* **Inputs.** Rill, Tokio and C++ epoll use the same compiled wire routines and Nettle handshake. The server and client are separate processes on Linux loopback under SCHED_OTHER. Rill uses speed-optimized Native AOT, Server GC, output reuse, ready batch completion and the hierarchical wheel. The experiment sets `DOTNET_PROCESSOR_COUNT=2` so a single-CPU .NET server can run Server GC. It applies the same runtime setting to the .NET client throughout. OS affinity still bounds execution.
* **Connections.** Each fresh process upgrades 4,096 WebSockets, initializes state, shuffles the session order and warms up for two seconds. Only one update can be outstanding on a session. The client checks sequence and signed total on every reply. Four sockets must expire after three seconds. All 4,092 active sessions must progress and pass a final verification. The measured offer lasts four seconds. Each host rotates three server orders over eight conditions for 72 trials.
* **Capacity.** Both saturation controls keep 48 total slots. Two senders have 24 slots each. Three have 16 each. These runs replenish a slot on each verification. Changing sender count also changes the batch of connections each thread owns and its CPU placement. A rate difference cannot be attributed to thread count alone.
* **Deadlines.** Three senders offer 60K, 90K, 120K or 150K updates/s after a paced primer of one eighth of a second. Each sender claims a group of up to 16 arrivals, sleeps until the last is due with 1 ns timer slack, and checks replies in send order. Every update keeps its original scheduled timestamp. Additional trials at 90K and 120K spend at least 1 µs of client thread CPU per actual update after release. Count only replies verified by cutoff for throughput. Charge the full drain to CPU and latency.
* **Accounting.** Dispatch lateness includes any wait for FIFO capacity. Reply latency begins at encoding. Scheduled latency runs from intended arrival until verification. These percentiles are independent. Process CPU and measured sender work include kernel time. Linux `/proc/<pid>/task/<tid>/schedstat` supplies runnable delay for threads present at both snapshots. The reported delay is for the busiest server thread. Brief helper threads may be missed and a disabled statistic may read zero. Logical CPUs can share execution resources. The guest’s steal counter covers the whole VM.

### Repeat

Use the [manual CI workflow](../.github/workflows/one-worker.yml) to install dependencies, build the native peers and run the shared wire checks. From that checkout run the following commands. Set `FOUR_CPUS` to three allowed client CPU numbers followed by one distinct server CPU, separated by commas. By default the script uses the first four available CPUs. On the local guest the selection was `0,1,2,4` so that CPU 4 had a separate reported L1 data cache. Pass the printed output directory to the report on subsequent runs.

```bash
bash scripts/compare-one-worker.sh
node scripts/one-worker-report.mjs artifacts/one-worker
```
