# When does the reply reach the client kernel?

[Local EPYC](../benchmarks/results/reply-stamps/local/summary.md) · [Hosted x64](../benchmarks/results/reply-stamps/x64/summary.md) · [Hosted Arm64](../benchmarks/results/reply-stamps/arm64/summary.md) · [Measured source](https://github.com/davidfowl/rill/commit/8e8c4ec6d3a644acb0d45b71056ae78ea5ef9537) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52309114233)

**Keep the full 16-slot FIFO as the baseline.** A client carrying four positions into the next group reduced scheduled p99 in 44 of 54 comparisons on split CPUs. It increased dispatch-to-verification p99 in 107 of 108 comparisons across both placements and tied once. All three hosts failed the [blinded rerun](repeatability.md). The results describe the tradeoff and cannot establish a faster default.

## Can the load generator sustain the offer?

At 315,000 updates/s, two dedicated sender CPUs can spend 6.35 µs per update. In all 36 split Rill trials with the ordinary client, the measured client cost exceeded that limit. The lowest cost was 7.53 µs. The server also exceeded its own two-CPU budget in 24 of those trials. Faster dispatch alone cannot bring all three hosts to the target.

With four shared CPUs the combined budget is 12.70 µs per update. On the local guest the 16-slot Rill pair consumed a median 3.28 CPU equivalents at the offered rate. The same calculation gives 5.03 on the hosted Xeon and 4.38 on Neoverse N2. It extrapolates from measured CPU per update, including drain. Costs can change with load. Passing this arithmetic check does not guarantee a low tail.

| Shared Rill baseline | Blind pairs within limits | Blind runs with ≥99% delivered | Verified K/s | Server µs | Client µs | Scheduled p99 ms | With extra client work, p99 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| [Local EPYC 9V74](../benchmarks/results/reply-stamps/local/blind/summary.md) | 0/8 | 15/16 | 314.984 | 3.83 | 6.57 | 0.948 | 13.140 |
| [Hosted Xeon 8370C](../benchmarks/results/reply-stamps/x64/blind/summary.md) | 5/8 | 0/16 | 246.915 | 7.16 | 8.83 | 1,045.600 | 1,356.400 |
| [Hosted Neoverse N2](../benchmarks/results/reply-stamps/arm64/blind/summary.md) | 0/8 | 2/16 | 287.183 | 5.77 | 8.13 | 403.700 | 641.500 |

Performance columns are medians of three ordinary trials per setting, separate from the 16 blind trials. The Xeon exposes two cores with two hardware threads each. The other two hosts expose distinct cores for the four selected CPUs. The [local guest](../benchmarks/results/reply-stamps/local/manifest.txt) has five virtual CPUs and four CPU equivalents of quota.

### How much did overlap help?

Each pair holds the host, server, placement, round and client work constant. The table counts how often a 20-position window improved a metric over 16. It covers all three servers, with and without added work.

| Placement | More verified by cutoff | Less server CPU per update | Lower dispatch p99 | Lower dispatch-to-verification p99 | Lower scheduled p99 | Fewer late replies |
|---|---:|---:|---:|---:|---:|---:|
| Shared | 18/54 | 30/54 | 29/54 | 0/54 | 28/54 | 14/54 |
| Split | 44/54 | 41/54 | 44/54 | 0/54 | 44/54 | 14/54 |

Only **one of 216 ordinary trials** cleared all three WebSocket thresholds. In [local round 3](../benchmarks/results/reply-stamps/local/pressure.csv) Rill with 20 slots verified 1,259,929 updates by cutoff, used 3.62 µs of server CPU per update and recorded 485 µs scheduled p99. The other two p99s in that group were 688 and 24,754 µs. No trial with extra sender work passed. The study measured active server RSS after drain. It did not measure the idle memory target.

Across the [local TCP counters](../benchmarks/results/reply-stamps/local/tcp.csv), two trials recorded one request retransmission apiece. One involved Rill and one involved Tokio. The hosted trials had none on the client side. All trials reconciled request and reply bytes on every active connection.

## What did the receive timestamps show?

The 108 diagnostic runs checked **136,080,000 updates**. Of 120,311,771 late replies, 120,037,417 had already missed 500 µs at dispatch. Another 151,442 crossed it by the parser, 3,159 by the receive timestamp and 119,676 by verification. The clock interval straddled the deadline for 77 replies. This pooled count is dominated by overloaded runs.

| Shared Rill, instrumented | Parser → RX p99 µs, 16 / 20 | RX → verification p99 µs, 16 / 20 | Client Δ µs/update, 16 slots | Client Δ µs/update, 20 slots |
|---|---:|---:|---:|---:|
| Local EPYC 9V74 | 2 / 2 | 86 / 208 | +0.53 | +0.93 |
| Hosted Xeon 8370C | 4 / 4 | 113 / 177 | +0.51 | +0.62 |
| Hosted Neoverse N2 | 5 / 5 | 95 / 184 | +0.55 | +0.56 |

Each cell is a median of three trials or three within-round changes against the ordinary client. In the 16-slot shared trials about 94% of replies were timestamped before read entry. With overlap, earlier replies could sit through another send group. The longer wait after RX is visible on every host. The diagnostic adds a parser marker, receive timestamps, clock reads and accounting. Its cost is large enough to affect delivery at this load.

## Read a single update's clock

```mermaid
sequenceDiagram
    participant S as Sender
    participant R as Server worker
    participant K as Linux receive path
    S->>S: Intended arrival
    S->>R: Dispatch masked update
    R->>R: Complete frame in parser
    R->>K: Send reply
    K->>K: Timestamp final fragment
    K->>S: Read 18 reply bytes
    S->>S: Verify sequence and running total
```

[The original arrival probe](stamps.md) divides the path at dispatch and at the server parser. The [new diagnostic](../benchmarks/Rill.Benchmarks/ReceiveClock.cs) adds a Linux software receive timestamp. It also samples read entry, which can come before or after the kernel timestamp. Each deadline starts at intended arrival. Each reply that takes at least 500 µs goes in exactly one group.

* **Dispatch** means the client was already late before sending. This includes time blocked on previous replies and time waiting for CPU.
* **Parser** means dispatch was on time and Rill or its peer first saw the complete frame late. This includes the client's send, TCP and server scheduling.
* **RX** means the parser was on time and Linux timestamped the reply late. This includes server application processing, sending and part of the loopback receive path.
* **Verified** means Linux timestamped the reply on time and verification finished late. This includes any remaining kernel delivery, scheduling of the reader, earlier work in the FIFO and the check itself.
* **Unclear** means the interval for RX straddled the deadline. Either of the last two stages could have crossed it.

These are observations along the path. A kernel timestamp can precede the socket becoming readable. An overloaded client can also be late sending because its worker took too long with a previous batch. Neither the first late stage nor the fraction of timestamps before read entry identifies the cause alone.

## Two clocks and a control

The [Linux helper](../benchmarks/peers/matched/receive-clock.c) enables `SO_TIMESTAMPNS` only in a separate client build. It consumes one reply with `recvmsg`, retaining the final fragment’s `SCM_TIMESTAMPNS`. Every connection has at most one outstanding update. The server's [shared parser](../benchmarks/peers/matched/arrival.h) publishes the sequence and timestamp before the reply. The client validates both the payload and the sequence in that record before reusing the socket.

Linux reports the receive time on the real-time clock. The client and parser use monotonic nanoseconds. Each read brackets a real-time clock sample between two monotonic samples. Subtracting those two possible offsets from RX yields a time interval. The probe intersects it with the known parser-to-verification interval. An empty intersection, missing timestamp, truncated control message or lack of a common clock offset across measured samples fails the run. Duration histograms use the longer possible interval before rounding down to their bucket. No calculation subtracts two percentiles.

Before warm-up, the client waits for the first setup reply to become readable, leaves it unread for at least a millisecond and then reads at most seven bytes at a time. The latest possible receive timestamp must precede read entry by at least 1 ms. The test requires at least three reads for the 18-byte reply. The [CI check](../scripts/compare-reply-stamps.sh) also runs an offer that ends in a partial FIFO group with one silent connection.

## Comparing client queues

Each process pair starts 4,096 WebSockets, leaves four silent until their timers expire and verifies every update on the remaining 4,092 streams. Each trial uses two seconds of warm-up, a paced primer and four seconds at 315,000 updates/s. The rate counts checks by cutoff. The CPU costs, latency histograms and misses include all 1,260,000 arrivals, even those verified during drain.

Each sender has a FIFO. With 16 slots the sender fills it, then reads all replies before dispatching again. With 20 it verifies 16 positions and carries four into the next group. Silent positions occupy space without consuming an arrival. The first fill can use 20 slots. The final drain verifies the remainder. This tests less overlap than the [earlier eight-position experiment](overlap.md).

* **Shared** pairs each of four senders with its worker on the same logical CPU under Linux SCHED_BATCH.
* **Split** assigns two sender CPUs and two different worker CPUs under SCHED_OTHER. Separate logical CPUs can still be siblings on one physical core. See each manifest.

Changing placements changes both scheduling policy and worker count. Compare windows within one placement. Each host rotates Rill, Tokio and C++ epoll. All servers on that host use the same compiled application protocol for each kind of trial. Only the instrumented parser library and client change for the timestamp runs. The ordinary client separately repeats both windows with at least 1 µs of added CPU work per update. Every trial checks per-socket TCP byte counts, state, idle expiry and per-sender totals. The [initial pilots](../benchmarks/results/reply-stamps/pilot/README.md) use different settings and stay outside these results.

## Did the client pause for GC or compilation?

[EPYC 9V45](../benchmarks/results/reply-stamps/runtime/x64/summary.md) · [Neoverse N2](../benchmarks/results/reply-stamps/runtime/arm64/summary.md) · [Source](https://github.com/davidfowl/rill/commit/5f768eac2cda991c1b79e812c6ae97e402aa4390) · [Hosted runs](https://github.com/davidfowl/rill/actions/runs/52311267161)

In a separate diagnostic, each host ran four rounds of each placement with the 16-slot FIFO and Rill. The server was the same Native AOT executable throughout a host’s trials. The client alternated `DOTNET_TieredCompilation=1` and `0`. Both configurations used the JIT. These jobs ran on different guests from the timestamp comparison.

None of the 32 client processes reported any GC pause time or collection count increase during measurement. Across [48 x64](../benchmarks/results/reply-stamps/runtime/x64/senders.csv) and [48 Arm64](../benchmarks/results/reply-stamps/runtime/arm64/senders.csv) sender intervals, 72 measured zero allocated bytes and 24 measured 32 bytes each. The probe cannot identify the allocating code. These are load generator thread counts, separate from the [server worker measurements](../benchmarks/results/monitoring/README.md#fault-capture-on-successful-requests).

| Shared placement | Tiering | Process JIT ms | Sender JIT ms | Median verified K/s | Median scheduled p99 ms |
|---|---|---:|---:|---:|---:|
| EPYC 9V45 | On | 428.84 | 0.98 | 215.02 | 1,821.55 |
| EPYC 9V45 | Off | 15.14 | 1.14 | 217.41 | 1,763.85 |
| Neoverse N2 | On | 316.43 | 0.73 | 314.96 | 11.78 |
| Neoverse N2 | Off | 12.41 | 0.80 | 285.27 | 414.35 |

JIT columns sum four runs each. Compilation can overlap the sender threads. Very little occurred directly on those threads, even though the runtime compiled hundreds of methods across four runs. Disabling tiering changes generated code as well as background work. It did not consistently improve delivery. Keep the ordinary client settings.

Set `RILL_WS_RUNTIME=1` on a `pressure` command to collect the [runtime counters](../benchmarks/Rill.Benchmarks/DriverRuntime.cs). The control thread reads process totals across the timed run and drain. Each sender brackets its own drive loop. Reports are formatted after measurement. Both duration fields use 100 ns TimeSpan ticks.

* `CLIENT_RUNTIME` gives process JIT method count, JIT time, GC pause time and changes in Gen 0, 1 and 2 collection counts.
* `SENDER_RUNTIME` gives sender number, JIT method count, JIT time and managed bytes allocated on that thread.

To repeat, select `runtime` in the workflow or use `bash scripts/compare-reply-stamps.sh --runtime` after building the peers in a fresh output tree. Validate with `node scripts/driver-runtime-report.mjs artifacts/reply-stamps`. The timestamp study uses the same output path in its own checkout.

## Reproduce

Use the [reply timestamp workflow](../.github/workflows/reply-stamps.yml), or run the following from a fresh checkout with the [Linux dependencies](native.md), .NET 11, Node 24 and four available CPUs.

```bash
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
rid=linux-x64
if [[ $(uname -m) == aarch64 ]]; then rid=linux-arm64; fi
dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  -p:DefineConstants=RILL_REUSE_OUTPUT --artifacts-path "$PWD/artifacts/aot-build" -o artifacts/peers/aot-speed
RILL_AOT_FINISH_BATCH=1 RILL_TIMERS=HierarchicalWheel node tests/matched.mjs --aot-speed
bash scripts/compare-reply-stamps.sh
node scripts/reply-stamps-report.mjs artifacts/reply-stamps
```

The script requires a fresh output directory. The [report](../scripts/reply-stamps-report.mjs) validates the binary identities, trial order and per-stage counts. Use the [blind control](repeatability.md) before making a performance claim. It covers the shared 16-slot Rill baseline. Each report keeps the ordinary and instrumented results separate.
