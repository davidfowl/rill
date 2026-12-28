# Which endpoint benefits from Linux batch scheduling?

[All three transports](https://github.com/davidfowl/rill/actions/runs/52331686559) · [Measured source](https://github.com/davidfowl/rill/commit/ec581c26d1ef251c9def906fdd092a473017d945) · [Worker experiment](https://github.com/davidfowl/rill/actions/runs/52333497935) · [Worker source](https://github.com/davidfowl/rill/commit/72acc740faac5a014cbb765bc735949f00ce1b1c)

**Keep Linux scheduling policy under application control.** On these shared CPUs, making the server wait a little longer to run let senders finish a group of writes. The effect was strongest for WebSocket traffic. The [blind controls](repeatability.md) were too noisy to establish a release win. Rill’s defaults are unchanged.

## Equal throughput can hide a scheduling delay

The [Neoverse V3 run](../benchmarks/results/wake-policy/arm64/summary.md) is a useful example of why we check latency at the intended arrival. At 315,000 WebSocket updates/s, changing only the Rill server from normal to batch scheduling left the median verified rate unchanged. The number of involuntary sender switches fell sharply.

| Median of three trials on V3 | Normal server | Batch server |
| --- | ---: | ---: |
| Verified by cutoff per second | 314,988 | 314,988 |
| Server CPU per update | 4.29 µs | 3.22 µs |
| Sender CPU per update | 5.17 µs | 4.47 µs |
| Server voluntary switches per 1,000 updates | 530.0 | 62.6 |
| Sender involuntary switches per 1,000 updates | 480.5 | 0.2 |
| Scheduled p99 | 5,226 µs | 178 µs |
| Replies at least 500 µs late | 4.4279% | 0.0374% |

In a separate [trace on V3](../benchmarks/results/wake-policy/arm64/handoff.csv), the sender spent an average of 48.25 µs per send group runnable and waiting for a CPU under the normal policy. During that phase the worker ran for 47.85 µs. With a batch server both figures rounded to zero. The worker did more of its work while the sender was verifying replies. The [hosted x64 trace](../benchmarks/results/wake-policy/x64/handoff.csv) shows the same shift, even though that host could not sustain the offer.

The patterns differ by workload. On V3 with the same normal sender, HTTP median throughput went from 141.02 to 139.51 Gbit/s and Redis from 8.448 to 8.521 million GETs/s. The two policies had nearly identical HTTP server CPU costs. None of these observations establishes a general advantage for one policy or framework.

## How much carries over

* Across the three machines, changing the server from normal to batch with normal senders lowered Rill server CPU in all 27 matched WebSocket comparisons. Each host contributes three rounds each at 150K/s, 315K/s and 315K/s with extra sender work. The same comparison favored batch scheduling in 26/27 Tokio pairs and 27/27 C++ epoll pairs. Combining both endpoints’ CPU time, Rill used less CPU in 25/27 pairs. On the [local machine](../benchmarks/results/wake-policy/local/summary.md) sender CPU often increased. At 315K/s with ordinary senders, median scheduled p99 was still 4,801 µs.
* In the second experiment the [hosted x64](../benchmarks/results/worker-policy/x64/summary.md) and [Neoverse N2](../benchmarks/results/worker-policy/arm64/summary.md) machines saw lower server CPU in all 18 matched comparisons when only the four network workers changed policy. Neither machine sustained the 315K/s offer. The N2 is a different CPU from the V3 above. The [local comparison](../benchmarks/results/worker-policy/local/summary.md) also had lower server CPU in all nine pairs. At 315K/s with ordinary senders, median server CPU went from 5.47 to 4.21 µs per update. WebSocket RSS was 4.75 and 4.74 MiB respectively. Scheduled p99 remained above the 500 µs limit in all three worker-only trials.
* The first experiment’s blind controls passed all variation limits in 0/8 local, 3/8 hosted x64 and 4/8 V3 pairs. For the follow-up the counts were 0/8 local, 2/8 hosted x64 and 0/8 N2 pairs. A low p99 in one three-run sample is a reason to repeat the experiment. It is insufficient evidence to change a default.

A remote client or a dedicated client core removes the competition for one logical CPU. Repeat there before applying the result to a deployed server. The [reports](../benchmarks/results/README.md) include client balance, client and kernel CPU time, resident server memory and reply counts at cutoff.

## Why a server policy can change client CPU

A client emits a group of up to 16 masked updates, each on a different TCP stream. Its worker can wake on the very first one. Both threads are pinned to the same logical CPU in this test. If Linux switches to the worker after one send, the worker can drain the socket, reply and go back to sleep while the client still has 15 sends to issue. If the sender continues, a single epoll wait can return many readable sockets. Both cases involve the same application work and the same TCP byte counts.

```mermaid
sequenceDiagram
    participant C as Sender
    participant K as Linux
    participant W as Worker
    C->>K: Send first frame
    K-->>W: Runnable
    alt Switch during sends
        K->>W: Run worker
        W->>K: Read, reply and wait
        K->>C: Resume sender
        C->>K: Send next frame
    else Continue sending
        C->>K: Send remaining frames
        C->>K: Read first reply and block
        K->>W: Run worker on ready sockets
        W->>K: Write replies
        K->>C: Resume verification
    end
```

[Linux SCHED_BATCH](https://man7.org/linux/man-pages/man7/sched.7.html) uses the normal fair scheduling class and gives a waking task less preference. It does not set a network batch size, request a real-time priority or guarantee a particular handoff. The [previous time-slice experiment](ring-submit.md#would-a-shorter-linux-time-slice-fix-late-dispatch) varied both processes together. Here the first study uses `chrt` to vary the server and client independently. B means SCHED_BATCH, N means SCHED_OTHER. **The server is always first.**

The follow-up fixes the client at N. In W/N the [startup callback](../benchmarks/Rill.Benchmarks/ThreadPlacement.cs) runs on each Rill event loop via `ScheduleAt`. It pins the thread, sets SCHED_BATCH for the calling thread with priority zero and reads the setting back. The acceptor and runtime helpers retain their original policy. The [placement check](../scripts/Placement.cs) verifies worker, helper and client policies during warm-up. In B/N the entire server inherits SCHED_BATCH. Neither configuration adds work to the request loop. The new settings are confined to the benchmark.

## Measurement boundaries

* Each [rotation](../scripts/compare-wake-policy.sh) starts with eight pairs of blinded runs of one executable, B/B for the three-transport study and N/N for the worker-only study. A pair must meet all [repeatability limits](repeatability.md). The comparison rotates workload, stack and policy over three rounds. Compare within a machine and study. The second study uses a fresh build and different hosted runners.
* Rill, Tokio and C++ epoll run the same [application code](matched.md). Rill uses .NET 11 speed-optimized Native AOT, Server GC, reusable output, Balanced level-triggered epoll, ready batch completion and the hierarchical wheel. All four workers and their senders use pinned CPU pairs on Linux loopback. This leaves out stacks without equivalent worker pinning. The [six-server measurement](comparison.md) has a different layout.
* Two seconds of warm-up precede four measured seconds. Each WebSocket test upgrades 4,096 connections. Four must expire and the other 4,092 must progress. The client checks sequence and state after every update. FIFO refills issue at most 16 updates per sender with one outstanding per session. Throughput stops at cutoff. CPU and latency include the drain. Scheduled latency starts at each intended arrival. Adding at least one microsecond of measured sender CPU per update tests spare capacity in this layout. Client and server still share four logical CPUs.
* HTTP uses ordinary writes and eight clients checking 1 MiB bodies. Redis uses 24 clients, each verifying pipelines of 16 GETs. The [reports](../scripts/wake-policy-report.mjs) include both CPU costs and the slowest-to-fastest client progress ratio. Active RSS in these trials differs from the [4,096-idle-session and allocation measurements](edge-prefix.md).
* The [diagnostic client](../benchmarks/Rill.Benchmarks/HandoffTrace.cs) timestamps one lane in separate runs. It preallocates the group array and writes it out only after draining. The [trace](../scripts/trace-handoffs.sh) filters Linux scheduler events for that sender and worker on one logical CPU. The [analysis](../scripts/WakeTrace.cs) joins monotonic timestamps over complete groups common to both threads. A preempted thread stays runnable. A blocked thread sleeps until a recorded wakeup, then waits to run. A missing wakeup leaves the interval unknown. Running time here includes interrupt service on the scheduled CPU. A context switch alone cannot identify a syscall or prove which task caused a delay.
* Timing uses the ordinary client without these probes. The separate profiler changes execution and covers only part of one trial per policy. Raw event streams and process IDs stay on the measuring host. Only aggregate times, event counts and the trace status enter the archive.

## Tools and recorded revisions

The original hosted trials and the first local rotation predate the C# tool migration. Their manifests preserve the script names and hashes used then. The [local worker trial](https://github.com/davidfowl/rill/commit/c1086cae2f6b1d8bb0a114549e1d5b9f87487fc0) uses the [C# file-based apps](../scripts/README.md) with the same benchmark sources as the hosted worker trial. The launcher builds the placement sampler before starting a trial. Only the sampler DLL runs during warm-up.

## Reproduce

Select either study in the [workflow](../.github/workflows/wake-policy.yml). On a fresh Linux host with four CPUs, build the matched peers and both client variants as shown there. The commands below use separate output directories. Leave `PROFILE_PERF` unset to record group boundaries without scheduler events.

```sh
bash scripts/compare-wake-policy.sh
node scripts/wake-policy-report.mjs artifacts/wake-policy
bash scripts/compare-wake-policy.sh --workers
node scripts/wake-policy-report.mjs artifacts/worker-policy
```

To check the recorded trials offline with Node 24 and the .NET 11 SDK, run the following commands.

```sh
dotnet run --file scripts/WakeTrace.cs -- check
for study in wake-policy worker-policy; do
  for host in local x64 arm64; do
    node scripts/wake-policy-report.mjs "benchmarks/results/$study/$host"
  done
done
```
