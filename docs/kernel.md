# Where does the WebSocket worker spend its CPU time?

For the latest Native AOT measurements, see [Linux syscall counts, socket setup and idle waits](syscalls.md).

**Sending a reply was the most expensive operation in the one-worker test.** Linux charged the server 7.54 µs of kernel CPU per verified update in the diagnostic build. The sampled send boundary cost about 5.78 µs of CPU, including native interop. This identifies a call worth profiling. It cannot tell us which TCP, copying or wakeup functions took that time.

[Uninstrumented trials](../benchmarks/results/readiness/summary.md) · [Thread and TCP snapshots](../benchmarks/results/readiness/kernel) · [Sampled calls, one worker](../benchmarks/results/readiness/calls/summary.md) · [Two workers](../benchmarks/results/readiness/calls2/summary.md)

## Three ways to measure time

| Question | Tool | Evidence and limits |
|---|---|---|
| Is the worker executing, runnable or asleep? | [Thread sampler](../scripts/kernel-sample.mjs) reading Linux task stat, schedstat and status | Separate user and system CPU, runnable queue delay and context switches. Blocking time is outside CPU time. The two snapshots include only threads present at both endpoints. |
| Which operation consumes CPU? | [Diagnostic build](../src/Rill/CallTiming.cs) using CLOCK_THREAD_CPUTIME_ID and a monotonic clock | Sample a random 1/64 of calls and measure the clock overhead on the same thread. Elapsed time includes blocking and descheduling. CPU time includes managed and native call overhead. Neither is a kernel stack. |
| How many calls actually reached the kernel? | [strace summaries](../scripts/profile-kernel.sh) with `-f -c` and separate `-f -c -w` trials | Get counts, errors and traced time, including other threads. Tracing changes scheduling and can dominate the cost of small calls. Never mix traced rates with throughput trials. |

In a passive baseline sample covering 6.02 seconds, the [Rill worker](../benchmarks/results/readiness/kernel/passive-match-rill-threads.csv) used 0.97 s user CPU and **4.52 s kernel CPU**. It spent 0.13 s runnable waiting for a CPU. The acceptor ran for 7.4 ms in total. The two generator threads consumed 2.80 and 2.99 s of kernel CPU. These counters measure both processes on the same Linux loopback host. Work done by separate kernel threads and interrupts may be charged elsewhere.

The [network namespace](../benchmarks/results/readiness/kernel/passive-match-rill-tcp.csv) recorded 1,514,381 outgoing segments, 1,200,511 original data segments, 68,074 delayed ACKs and zero retransmissions in the interval. These are namespace totals. Other connections can contribute. They cannot attribute a delay to an individual socket.

The [server trace](../benchmarks/results/readiness/kernel/server-cpu-match-rill.txt) counted 23,492 send calls in about 2.5 seconds of attachment, roughly 9.4K/s. The [passive trial](../benchmarks/results/readiness/kernel/passive.csv) completed 102K updates/s. Even the shape of a ready batch changes at that slowdown. In the [elapsed-time trace](../benchmarks/results/readiness/kernel/server-wall-match-rill.txt) all threads together spent 2.60 seconds in epoll_wait, including the normally sleeping acceptor. That figure cannot be used as a CPU budget.

## What changing epoll batching did

The default Balanced loop polls for up to 64 notifications and rechecks I/O after eight turns. With level triggering, a readable socket can appear again on the next poll while its first notification is still in the runnable queue. The dispatch check suppresses a second queue entry. Linux still copied the repeated event, and the worker still looked up its slot.

Two benchmark controls isolate that cost. **Limit** requests up to eight events each poll, retaining the existing eight-turn interval. **Batch** requests up to 64 events and sets the next interval to the larger of eight and the number returned. Empty queues always poll immediately. Both controls preserve turn budgets and check timers and admissions between turns. These settings are internal. The default is unchanged.

In the [96-socket burst test](../tests/Rill.Tests/Tests.cs), a barrier holds the worker while the client makes all sockets readable. The original loop received [448 repeated notifications](../benchmarks/results/readiness/bursts.txt) per burst. Both controls received zero. All sockets remained usable after each burst.

### Uninstrumented comparisons

The [pressure trials](../benchmarks/results/readiness/pressure.csv) used 4,096 upgraded connections, four verified idle expirations, 72 outstanding slots, shuffled order, two senders and the [same shared protocol](matched.md). Each run used two seconds of warm-up and four seconds of measurement. Throughput and p99 are medians of three runs. Repeat counts are summed across all three.

| Workers | Mode | k updates/s | p99 µs | Server CPU µs/update | Repeated events |
|---:|---|---:|---:|---:|---:|
| 1 | Default | 112.6 | 2,623 | 8.54 | 7,327,886 |
| 1 | Limit | 127.4 | 1,991 | 7.83 | 8 |
| 1 | Batch | 125.2 | 2,107 | 7.73 | 8 |
| 2 | Default | 224.7 | 730 | 6.09 | 281,034 |
| 2 | Limit | 221.3 | 769 | 5.99 | 3 |
| 2 | Batch | 234.2 | 645 | 5.80 | 3 |

One worker benefited more from removing repeated events. With two workers, most polls already returned a short batch and all throughput ranges overlapped. The one-worker baseline consumed 0.96 cores and the client 1.06 out of two assigned CPUs. Expanding the client to three CPUs and three senders at fixed aggregate depth reduced median throughput to 96.8K/s. That changes per-lane depth as well as CPU capacity. With two workers the client consumed 1.92 of two cores. **Client headroom at 300K/s is still unproven.**

An overloaded [mixed HTTP control](../benchmarks/results/readiness/mixed.csv) tested one worker, 32 bulk clients downloading 1 MiB each and four small probe clients issuing a combined 1,000 scheduled requests/s. The matched host allows a full object write. Across the three policies, 26,705 of 27,000 probes missed 50 ms. This is an unacceptable latency result across the board. The probes wait for each previous reply before catching up. A large write budget, one worker and a saturated client can all add delay. Changing the epoll batch alone did not restore the target.

### Sampled calls

The [separate timing build](../scripts/sample-calls.sh) measured six seconds after two seconds of warm-up, with the same socket count, sender count and outstanding window. Each reported cost is per verified update. The [report generator](../scripts/call-report.mjs) subtracts each thread's mean cost of reading two clocks back to back and weights sampled calls by their inverse sampling probability. Poll includes waits with zero and positive timeouts. The acceptor is excluded from worker estimates.

| One worker | Send CPU µs | Receive CPU µs | Poll CPU µs | Process kernel CPU µs | Process total CPU µs |
|---|---:|---:|---:|---:|---:|
| Default | 5.78 | 1.13 | 1.54 | 7.54 | 9.37 |
| Limit | 5.73 | 1.00 | 1.01 | 7.19 | 8.61 |
| Batch | 5.63 | 0.92 | 0.58 | 6.53 | 7.90 |

With [two workers](../benchmarks/results/readiness/calls2/summary.md), the default used 5.93 µs of process CPU per update, including 4.57 µs of kernel CPU. Sampled worker costs were 3.66 µs sending, 0.70 µs receiving and 0.99 µs polling. Batch reduced polling to 0.89 µs here but overall process CPU rose slightly to 6.01 µs. The costs depend on the number of workers and the work available per wake.

The baseline client's receive path consumed about 2.87 µs of CPU per update and 13.86 µs of elapsed time summed across senders. The difference includes waiting for the server. Operation costs include user code within the boundary, so do not add the process kernel column to them. Independent medians and sampling error prevent exact reconstruction of the total.

## Does the client change send cost?

Yes, even with the same server binary. The [reader experiment](../benchmarks/results/footprint/summary.md) changes just the client’s first read of the next FIFO reply. The baseline blocks. In the other trials it tries up to 8 or 64 Linux `recv(MSG_DONTWAIT)` calls before falling back to a blocking read. A short read always finishes through the normal path. All modes verify the sequence and total of every reply and observe four idle disconnects.

| Server workers | Client probe limit | k updates/s | Server kernel µs/update | Worker send µs/update | Client cores | Voluntary client switches per 1,000 | Empty reads/update |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 0 | 90.9 | 7.57 | 5.73 | 1.17 | 198 | 0 |
| 1 | 64 | 132.3 | 5.82 | 4.50 | 1.47 | 123 | 12.64 |
| 2 | 0 | 190.9 | 5.12 | 4.12 | 1.80 | 4 | 0 |
| 2 | 64 | 220.8 | 4.68 | 3.72 | 1.91 | 1 | 0.12 |

Three runs per setting used the separate call timing build with 4,096 sockets, 72 outstanding slots and two sender threads. Each measurement lasted six seconds after a two-second warm-up. The [one-worker calls](../benchmarks/results/footprint/wakes/calls.csv) and [two-worker calls](../benchmarks/results/footprint/wakes2/calls.csv) use the same per-thread clock correction as above.

With one worker, client voluntary switches fell as server send costs fell. Changes to arrival spacing, ACK handling, CPU placement and the cost of waking readers can all contribute. A voluntary switch can occur for other reasons and a blocking read can return immediately. Use scheduler tracepoints and kernel stacks to separate those contributions. With two workers the throughput ranges overlap and the client already uses most of two CPUs. This experiment does not establish headroom at 300K/s. Keep the blocking client as the comparison control.

[Reproduction commands](footprint.md#reproduce-on-linux) include the reader controls. Use separate, uninstrumented runs to compare throughput.

## Where does the generator spend its time?

See the [paced arrival study](pacing.md) for the effect of a third sender, dispatch backlog and the delay between a reply becoming available and the client checking it.

The [client-only probe](../benchmarks/results/footprint/client/summary.md) samples the same two FIFO senders against three uninstrumented servers. Each uses the shared application, two workers, 4,096 connections, a three-second deadline and 64 outstanding slots. The OS places both processes across five visible CPUs sharing a four-CPU quota. Three rotating trials per server used two seconds of warm-up and six seconds of measurement. The following medians are CPU microseconds per verified update except for the last column.

| Server | Server CPU | Client CPU | Client kernel CPU | Client send | Client receive | Server voluntary switches per 1,000 updates |
|---|---:|---:|---:|---:|---:|---:|
| Rill Native AOT | 5.95 | 8.59 | 7.63 | 7.34 | 0.91 | 167 |
| Tokio | 6.44 | 7.47 | 6.49 | 6.09 | 1.02 | 71 |
| C++ epoll | 5.39 | 8.93 | 7.95 | 7.70 | 1.05 | 230 |

The largest difference was **sending the 22-byte client update**. The sampled send boundary cost 1.25 µs more against Rill than against Tokio. Receive CPU was slightly lower against Rill. Kernel CPU covers the entire process and overlaps the send and receive estimates. Do not add the columns together. [Individual trials](../benchmarks/results/footprint/client/pressure.csv) and [calibrated call costs](../benchmarks/results/footprint/client/costs.csv) show variation even within one configuration.

A server that sleeps more often may shift wakeup work onto the sender in loopback TCP. The ordering of server voluntary switch counts is consistent with this explanation. It does not prove causation. The next useful trace would correlate scheduler wakeups and kernel stacks on the sending thread with server poll transitions.

At 300K/s two fully occupied generator threads have just 6.67 µs of CPU per update between them. In these runs the client used 1.90–1.95 cores and every median client cost exceeded that budget. At the measured 8.59 µs/update, sustaining 300K/s against Rill would take about 2.58 client cores if costs stayed constant. This is a capacity estimate. The measured rates describe the pair, and independent generator headroom is still missing.

```sh
bash scripts/build-matched.sh
bash scripts/build-aot.sh
CLIENT_ONLY=1 RESULTS=artifacts/client bash scripts/sample-calls.sh
node scripts/call-report.mjs artifacts/client
```

## Does pairing each sender with one worker help?

The [placement experiment](../benchmarks/results/placement/summary.md) tested whether keeping one client thread’s traffic on one worker would reduce wakeups. In **all nine** comparisons within a round and CPU layout, pairing increased voluntary server context switches per thousand verified updates. With only process masks, the median rose from 162 to 278. Server polls per update rose from 0.55 to 0.81. The median throughput fell from 239.8K to 223.5K updates/s, with overlapping ranges. These counters give little reason to change the scheduler.

The client upgrades sockets sequentially. Balanced assigns them to workers round robin. The regular shuffle mixes all 4,096 sockets. The paired order splits by admission ordinal modulo two, then shuffles within each half. Each of two senders holds up to 32 updates in flight and verifies replies in FIFO order. Four sessions time out. The server uses JIT, Server GC, level-triggered epoll and heap deadlines. Each run gets two seconds of warm-up and four seconds of measurement. A [six-run pilot](../benchmarks/results/placement/pilot.csv) used a shorter one-second warm-up and is excluded from the matrix.

| Placement | Senders | Workers |
|---|---|---|
| Mask | Linux chooses within CPUs 0 and 2 | Linux chooses within CPUs 1 and 3 |
| Aligned | Threads pinned to 0 and 2 | Pinned to 1 and 3, respectively |
| Crossed | Threads pinned to 0 and 2 | Pinned to 3 and 1, respectively |

The [guest topology](../benchmarks/results/placement/manifest.txt) reports a common L2 for CPUs 0 and 1, and for 2 and 3. Actual host placement is unknown. The [startup callbacks](../benchmarks/Rill.Benchmarks/ThreadPlacement.cs) run on each worker before the server announces its port. The diagnostic checks each thread’s allowed CPU mask before pinning and verifies the result. Only paired order fixes the sender-to-worker mapping.

The two slowest [runs](../benchmarks/results/placement/pressure.csv) delivered 132.6K and 138.3K updates/s. Linux reported 18.9% and 19.4% steal time during those intervals. This is the change in steal ticks divided by the change in total ticks across every guest CPU in `/proc/stat`. It measures time withheld by the hypervisor. It is distinct from cgroup throttling and the scheduler’s work stealing. The report keeps every run unadjusted. These data cannot isolate a cache locality effect.

The [shared CPU follow-up](locality.md) runs each sender on the same logical CPU as its worker and measures Linux scheduling policy, wakeups and fixed arrival rates across three runtimes.

## Reproduce on Linux

Install the [matched dependencies](native.md#reproduce), Node.js 24, taskset, procps, coreutils and strace. Use a host with adequate file descriptor limits. The [recorded CPU topology](../benchmarks/results/readiness/manifest.txt) has five visible CPUs and four CPUs of quota. Choose appropriate disjoint CPU lists for another machine. The extra client CPU still shares the quota.

```sh
bash scripts/build-matched.sh
export RILL_SERVER_CPUS=1,3 TWO_CPUS=0,2 THREE_CPUS=0,2,4
GENERATOR=1 bash scripts/compare-readiness.sh
node scripts/readiness-report.mjs artifacts/readiness
PEERS="match-rill match-limit match-batch" bash scripts/profile-kernel.sh
bash scripts/sample-calls.sh
node scripts/call-report.mjs artifacts/calls
WORKERS=2 RESULTS=artifacts/calls2 bash scripts/sample-calls.sh
node scripts/call-report.mjs artifacts/calls2
```

Each script prints its output directory and creates a fresh one on rerun. `MODES=passive` avoids ptrace. The normal build contains no call timing instrumentation. The [generator pilot](../benchmarks/results/readiness/generator.csv) used one second of warm-up and one run per setting before adding the readiness counters. `RILL_WS_COMPLETIONS=ready` uses a Linux level-triggered epoll set per sender to select readable replies. The sender still verifies the full 18-byte response, so a partial read can block. It keeps the original send order and at most one update per connection. The default `fifo` reads in send order. The [placement pilot](../benchmarks/results/readiness/placement.csv) used 64 slots. The first two layouts used CPUs 0,1 for clients and 2,3 for servers. The split layouts used 0,2 and 1,3. The three-client-CPU layouts added CPU 4 and used four senders. Neither pilot is a ranking.

For the placement diagnostic, select four distinct CPUs allowed by the host, in the desired pairing order. The matched peers and JIT client must be built first.

```sh
TWO_CPUS=0,2 RILL_SERVER_CPUS=1,3 bash scripts/compare-placement.sh
node scripts/placement-report.mjs artifacts/placement
```

## Getting kernel function stacks

This host denied both user and kernel perf_event_open CPU-clock events. It exposed neither tracefs nor kernel BTF. No kernel function samples were collected. The following optional mode needs a Linux profiling host with perf installed, access to kernel CPU events and usable kernel symbols.

```sh
MODES="server-stacks client-stacks" PEERS=match-rill bash scripts/profile-kernel.sh
```

This records separate process-scoped five-second `perf record -e cpu-clock:k -F 499 --call-graph fp` captures and writes self-time reports. Check for lost samples and unresolved symbols. Look for the distribution between TCP send and receive processing, socket wakeups, scheduler work and epoll event delivery. Use scheduler tracepoints or an approved eBPF off-CPU profiler to investigate blocking separately. Keep raw captures local. On Windows use WPR with CPU sampling and context switches, then WPA. On macOS use Instruments Time Profiler and System Trace.
