# When can the WebSocket client keep up?

**On a Xeon 6975P-C, Rill, Tokio and C++ each met the three WebSocket targets in all 15 paired trials.** With the client sleeping between groups, Rill verified 359,984 updates/s at 2.73 µs of server CPU per update and 209 µs scheduled p99. The same client used 1.27 cores. Each of the three trials had a scheduled p99 between 208 and 210 µs.

This establishes capacity above 300K/s for that client and server together. With separate CPU budgets on the same host, Rill's scheduled p99 rose to 10.28 ms at 360K/s. The server and client can both limit the measurement. **Independent client headroom remains unproven.**

[Hosted x64](../benchmarks/results/reserve/x64/summary.md) · [Arm64](../benchmarks/results/reserve/arm64/summary.md) · [Local EPYC](../benchmarks/results/reserve/epyc/summary.md) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52202595105) · [Source](https://github.com/davidfowl/rill/commit/3d91530ce7425f2553b14d31059fb55797866d8a)

## What a sender controls

The [placement experiment](ownership.md) paired each sender with its worker and refilled one slot after each reply. Here each sender has a 16-position FIFO. It checks the entire group before taking another. All groups keep the original arrival clock. Every active position uses its own masked TCP frame, sequence number, running total and timestamp. A silent position never claims an arrival. The first update in a group must wait at least until its last member is due.

| Mode | Assignment | How the sender waits |
|---|---|---|
| Fixed | Every fourth ordinal belongs to a particular sender | Spin |
| Spin | Claim consecutive ordinals from a shared counter | Spin |
| Park | Same shared counter | Sleep and recheck the clock |
| Separate | Same shared counter, two senders and two workers on disjoint CPU pairs | Spin |

At 315K/s, the first request of a full group waits at least 190.5 µs in fixed mode and 47.6 µs with pooling. Pooling gives an available sender the next group. A sender still cycles through its own connections and cannot take a group that another sender has already claimed. This works for an aggregate arrival rate. It changes the rate seen by individual sessions. On EPYC at 360K/s, the least active session in park mode received 93.9% as many updates as the most active at the median.

The first three modes use one listener, four workers, four pinned senders and round-robin admission. Worker and sender share a logical CPU. Session order is shuffled within each worker. The separate test uses a global shuffle and lets the server schedule its two workers within its own CPU pair. This also allows libuv, Netty and Kestrel to participate. Switching layouts changes worker count, scheduling and session order together. The Xeon exposes four logical CPUs on two physical cores, with one hardware thread from each core assigned to each side in the separate test. The local EPYC has a four-CPU quota.

## Which resource did sleeping save?

Medians of three trials per cell. CPU is charged to the whole process. Rates count verified replies before the cutoff. The clock keeps running for CPU and latency through the last verified reply.

| Rill at a 360K/s offer | Mode | Verified k/s | Client cores | Server µs/update | Dispatch p99 µs | Scheduled p99 µs |
|---|---|---:|---:|---:|---:|---:|
| Xeon 6975P-C | Spin | 359.988 | 2.90 | 3.03 | 57 | 151 |
| Xeon 6975P-C | Park | 359.984 | 1.27 | 2.73 | 120 | 209 |
| EPYC 9V74 | Spin | 359.987 | 2.69 | 3.62 | 15,433 | 15,558 |
| EPYC 9V74 | Park | 359.984 | 1.86 | 3.66 | 2,716 | 2,885 |
| Neoverse N2 | Spin | 286.551 | 2.35 | 5.72 | 1,018,800 | 1,019,000 |
| Neoverse N2 | Park | 277.121 | 2.37 | 5.83 | 1,169,100 | 1,169,200 |

On the Xeon, sleeping freed 1.63 client cores while adding 58 µs to scheduled p99. At the same 360K/s offer in park mode, C++ used 2.56 µs of server CPU per update and Tokio used 2.68 µs. In spin mode, C++ used 2.85 µs and Tokio used 3.25 µs. The arriving work capped all three throughputs. Changing the sender was enough to reverse the Rill and Tokio CPU ranking.

### Where did the delays appear?

A process-wide percentile can hide a stalled sender. At 315K/s on the Xeon, fixed Rill had a median scheduled p99 of 307 µs. The median of the slowest sender's p99 in each run was **1,259 µs**. Pooling with spinning brought those values to 157 and 159 µs. The [per-sender records](../benchmarks/results/reserve/x64/lanes.csv) also show how much work each sender actually received.

The [separate Xeon trials](../benchmarks/results/reserve/x64/pressure.csv) at 360K/s verified 359.992K/s for Rill, C++ and libuv, 331.124K/s for Tokio, 302.864K/s for Netty and 194.627K/s for Kestrel at the medians. Even the fastest three missed the scheduled latency target. Rill was already late before encoding for a median 97.9% of its late replies. Dispatch delay includes waiting for earlier responses. A busy sender cannot establish independent server capacity by driving another run at the same ceiling.

The Neoverse N2 was below the offered rate even with four pairs. Its scheduled clock accumulated over a second of delay at 360K/s. In contrast, the [Neoverse V3](context.md#baseline-on-neoverse-v3) sustained a pooled 315K/s offer with a 138 µs scheduled p99. Those measurements used different hosts. Neither demonstrates that Arm64 processors in general will behave the same way.

The [parser timestamp diagnostic](stamps.md) separates requests already late at dispatch from those that first crossed the budget by the time the server saw a complete frame. The [window pilots](../benchmarks/results/reserve/pilots) guided the choice of 16 positions and are excluded from the three-round comparison.

## Reproduce

Use the [matched build](verification.md#reproduce) with Nettle and the speed-optimized Native AOT host. Run `bash scripts/compare-verification.sh reserve` or select `reserve` in the WebSocket arrival schedules workflow. The [driver](../scripts/compare-verification.sh) rotates server order under Linux SCHED_BATCH. Rill uses Server GC, the timing wheel, worker output reuse and ready batch completion. These runs use the shared application protocol. The [C# WebSocket sample](websocket.md) has separate conformance and performance results.

Each of the 243 trials starts fresh processes with 4,096 WebSockets. A two-second warm-up includes a 125 ms paced primer. In four measured seconds every active session must progress, four silent timers must expire and every reply must verify, including after the cutoff. Each host verified 108,540,000 measured updates. The [validator](../scripts/verification-report.mjs) checks that lane totals reproduce global counts, deadlines, bounded outstanding work and per-session progress. Thread CPU clocks bracket the measured loop. The sender histograms are read after the measurement barrier.
