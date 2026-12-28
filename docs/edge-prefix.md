# Can a short TCP read save a syscall?

[Local x64](../benchmarks/results/edge-prefix/local/summary.md) · [Hosted x64](../benchmarks/results/edge-prefix/x64/summary.md) · [Hosted Arm64](../benchmarks/results/edge-prefix/arm64/summary.md) · [Measured revision](https://github.com/davidfowl/rill/commit/45e5f1d2f899796c6af27802fcd7debd154e3cb7) · [Hosted runs](https://github.com/davidfowl/rill/actions/runs/52323845451)

**Keep level-triggered epoll as the default.** The extra read on the strict edge path was real. The short-read hint eliminated it, but the level path already avoided it for these WebSocket exchanges. The hint and queue change together did not deliver a repeatable end-to-end gain.

None of the 24 pairs of identical executables passed all four [variation limits](repeatability.md). The number of baseline runs that verified at least 99% by cutoff was 16/16 on EPYC, 12/16 on Xeon and 4/16 on N2. Treat the numbers below as diagnostics. A throughput tie can hide very different latency.

## What changed with the same queue?

Each entry below is a median of three ordinary-client trials at 315,000 offered updates/s. Verified K/s counts thousands of replies checked by second four. CPU is server µs per verified update. Scheduled p99 is milliseconds from intended arrival. Hosts are virtual machines. EPYC and N2 expose four separate cores to the test. The Xeon exposes two physical cores with SMT.

| Host | Profile | Verified K/s | Server µs | Scheduled p99 ms |
|---|---|---:|---:|---:|
| EPYC | Level | 314.988 | 3.80 | 4.878 |
| EPYC | Edge with full drain | 314.984 | 4.32 | 0.755 |
| EPYC | Edge with short-read hint | 314.984 | 4.30 | 5.463 |
| EPYC | Tokio | 314.980 | 4.71 | 6.770 |
| EPYC | C++ epoll | 314.984 | 3.86 | 1.839 |
| Xeon | Level | 306.955 | 5.59 | 106.100 |
| Xeon | Edge with full drain | 314.984 | 5.86 | 20.136 |
| Xeon | Edge with short-read hint | 314.983 | 5.41 | 15.214 |
| Xeon | Tokio | 298.146 | 6.21 | 234.600 |
| Xeon | C++ epoll | 314.668 | 5.39 | 47.167 |
| N2 | Level | 279.639 | 6.12 | 505.400 |
| N2 | Edge with full drain | 279.113 | 6.32 | 504.200 |
| N2 | Edge with short-read hint | 306.365 | 6.03 | 109.700 |
| N2 | Tokio | 294.472 | 6.33 | 281.300 |
| N2 | C++ epoll | 314.696 | 5.83 | 20.069 |

Across 36 comparisons matched by machine, round, rate and client load, the short-read prefix cost less server CPU than strict edge in **31**. Relative to level it cost less in **3/12 on EPYC, 9/12 on Xeon and 12/12 on N2**. Relative to the same hint on a linked queue it cost less in 16/36. Only two of the 108 trials at 315K/s met the rate, CPU and scheduled p99 targets together. Both were ordinary-client EPYC trials, one strict edge and one short read with the linked queue. Neither repeated.

### Where was the delay?

* Across all 108 trials, **86,598,319 of 87,249,422 late replies** were already at least 500 µs late at dispatch. On N2 the level path had a median 226 µs p99 from dispatch to verification. Scheduled p99 was 505.4 **ms**. The former hides time waiting for a credit, for CPU or for other work in the same client lane.
* On Xeon with level triggering, **158,642** updates were unsent at cutoff across three ordinary trials and only **101** were in flight. Adding one microsecond of client CPU work per update raised the unsent count to **344,477**. At the observed costs, sustaining the offer would take 3.96 logical CPUs with the ordinary client and 4.37 with the loaded one. On N2 the corresponding estimates were 4.48 and 4.43. The four-CPU setup cannot demonstrate spare client capacity at this rate.
* At 150K/s, level-triggered scheduled p99 stayed below 500 µs in each ordinary and loaded trial on both hosted machines. EPYC missed that limit even at the lower rate. An average CPU budget does not guarantee timely wake-ups.

### Where was the CPU?

In the separate [Xeon](../benchmarks/results/edge-prefix/x64/cpu.csv) and [N2](../benchmarks/results/edge-prefix/arm64/cpu.csv) profiles, kernel send stacks accounted for **69.75% and 58.84%** of level-triggered Rill server samples. The corresponding sender shares were 69.36% and 64.77%. Epoll occupied 8.76% and 10.67% of server samples. On Xeon, kernel receive stacks took 11.54% for strict edge, 8.06% for short reads with the prefix and 8.56% for level. These percentages have different denominators. A reduction in share by itself cannot establish a reduction in CPU time. The next useful comparison would isolate the send path and put load generation on separate capacity.

The [EPYC](../benchmarks/results/edge-prefix/local/poll.csv), [Xeon](../benchmarks/results/edge-prefix/x64/poll.csv) and [N2](../benchmarks/results/edge-prefix/arm64/poll.csv) counters covered 45,360,000 verified WebSocket updates. The strict edge profile recorded **one would-block per update**. The other three profiles recorded zero. All 36 intervals reported zero managed allocation, collections and pause ticks. Each positive control registered 4,120 bytes. This check covers steady-state WebSocket processing in the matched Native AOT server. It excludes startup, upgrades, native allocation and the other workloads.

The [Linux scheduling follow-up](wake-policy.md) changes which endpoint receives the CPU after a wakeup and measures how often a sender is interrupted.

## Check the other workloads

Medians of three runs for the level profile are below. The short-read prefix results are alongside them. Each host report includes all six profiles, latency, process CPU on both sides and proportional memory.

| Host | Profile | HTTP Gbit/s | Redis M GET/s | Idle RSS MiB |
|---|---|---:|---:|---:|
| EPYC | Level | 123.23 | 8.005 | 4.78 |
| EPYC | Short prefix | 106.01 | 7.077 | 4.79 |
| Xeon | Level | 68.05 | 4.779 | 6.18 |
| Xeon | Short prefix | 67.64 | 4.812 | 6.20 |
| N2 | Level | 96.63 | 3.014 | 5.72 |
| N2 | Short prefix | 96.27 | 3.094 | 5.72 |

Every level trial stayed below 7 MiB RSS. The Xeon missed 80 Gbit/s HTTP in all three runs and EPYC missed it once. N2 missed 4M GET/s in all three runs.

## Hold the queue constant

The [shared poller experiment](paired-poll.md) tried a short-read hint with a linked queue. A level-triggered worker can now serve the front of the FIFO straight from the [poll buffer](ready-prefix.md). To measure what the read policy costs, this study lets an edge-triggered worker use that same buffer. Every worker has its own epoll instance. All four Rill profiles use the same polling interval after a batch, at least eight turns or the number of returned events, whichever is larger. An empty queue polls immediately.

| Label in the raw data | Trigger | Queue on an empty poll cycle | After a reply with no buffered input |
|---|---|---|---|
| `level` | Level | Poll buffer | Return to read interest. Linux reports a still-readable socket again. |
| `edge-prefix` | Edge | Poll buffer | Try another read. Reach would-block or keep a turn queued. |
| `short` | Edge | Linked | A short stream read can suppress the final probe. |
| `short-prefix` | Edge | Poll buffer | Same short-read hint. |

Compare the last row with the second to isolate the read policy, and with the third to isolate the queue. The first is the current level-triggered policy with `FinishReadyBatch` enabled in the experiment build. All use one Native AOT executable per host. The additional modes compile only with `RILL_POLL_PAIR`.

```mermaid
flowchart TD
    E[Readiness cookie] --> G{Current generation?}
    G -- No --> X[Discard]
    G -- Yes --> F[Remember FIN, hangup, error or priority data]
    F --> Q[Coalesce duplicates and schedule one turn]
    Q --> P[Process input, timers and pending output]
    P --> Y{Budget spent?}
    Y -- Yes --> T[Queue a continuation]
    Y -- No --> H{Need more bytes?}
    H -- No --> S[Honor pause, close or pending write]
    H -- Yes --> R{Short positive read this turn and no terminal flag?}
    R -- Yes --> W[Return to read interest]
    R -- No --> D[Try recv]
    D -- Bytes --> P
    D -- Would block --> W
    D -- EOF or error --> C[Close]
```

The hint applies only to the [Linux TCP experiment](../src/Rill/Transport.cs). Compare the positive byte count with the span actually offered to `recv`. A short read can contain several frames or half a frame. The protocol gets to consume those bytes first. The worker keeps unfinished input and forgets the hint when its turn ends. A full read gives no evidence of a drain. See [epoll(7)](https://man7.org/linux/man-pages/man7/epoll.7.html) and [Tokio's stream read path](https://github.com/tokio-rs/tokio/blob/tokio-1.48.0/tokio/src/io/poll_evented.rs#L172-L221).

A duplicate can carry the first FIN. The [worker](../src/Rill/Scheduler.cs) checks the generation, records the terminal flag and then coalesces queue entries. The flag disables the shortcut for the rest of that connection. The [bounded model](../model/ReadyPrefix.tla) checks delivery to the next turn. The [socket tests](../tests/Rill.Tests/PairedPollTests.cs) cover a last packet with FIN, a split frame, a burst longer than one turn with a two-byte input buffer, a stalled worker, timers and a slow reader. The follow-up change checks ownership before writing the flag in the separate shared-poller experiment. All rows here use private pollers.

## Timing and diagnosis

The [driver](../scripts/compare-ring-submit.sh) starts with eight [blind pairs](repeatability.md) of the level profile. It rotates six profiles across seven conditions for three rounds. Each worker shares a logical CPU with a sender under SCHED_BATCH. The four pairs share one Linux loopback host. Rill uses .NET 11 Native AOT optimized for speed, Server GC, reusable output and the hierarchical wheel. Tokio, C++ and Rill use the [same application code](matched.md). The [six-server trials](comparison.md) use a different setup and cannot extend this ranking.

Each stateful WebSocket trial has 4,096 sessions. Four must expire after three seconds. The client verifies ordering and state on the others, with one outstanding update per connection, at most 16 per sender and FIFO verification. After two seconds of warm-up the offer lasts four seconds. Verified throughput counts replies checked by the cutoff. Scheduled latency starts at intended arrival and includes the drain. **Unsent**, **outstanding** and **late** count different things. A reply can be late and still arrive well before cutoff. A previous slow reply can prevent the sender from dispatching on time.

The extra-work control spends at least one additional microsecond of thread CPU per update, checked on every sender. Client and server compete for CPU. A backlog alone cannot assign blame to either. The [report](../scripts/edge-prefix-report.mjs) reconciles the four lanes, TCP byte counts, per-connection progress, idle expirations and process CPU. HTTP uses ordinary 1 MiB writes and eight clients. Redis uses 24 clients and pipelines 16 verified GETs. Idle memory includes the entire process with 4,096 upgraded connections and five-minute timers. Kernel socket memory is separate.

After the timed rotation, the [diagnostic script](../scripts/profile-prefix.sh) takes three more WebSocket measurements per Rill profile. The client parks its senders at the boundaries while the server samples worker and managed allocation counters. A positive allocation control follows each window. Would-block counts both reads and writes. The earlier [syscall trace](paired-poll.md) directly identified the extra receive. The hosted machines also sample the CPU stacks of both processes for four seconds of a separate six-second run per profile. CPU-clock samples show where running threads spend time. They cannot measure off-CPU delays or hardware cycles.

## Reproduce

Use the [private epoll workflow](../.github/workflows/edge-prefix.yml) on a fresh Linux x64 or Arm64 host. It builds and checks the three matched transports, runs the comparisons and saves the records. The measured commit is linked above. To run without perf privileges, follow the same build steps and leave `PROFILE_PERF` unset for the commands below.

```sh
bash scripts/compare-ring-submit.sh --epoll
node scripts/edge-prefix-report.mjs artifacts/edge-prefix
```

Regenerate the archived tables with Node 24 from the repository root.

```sh
for host in local x64 arm64; do
  node scripts/edge-prefix-report.mjs "benchmarks/results/edge-prefix/$host"
done
```
