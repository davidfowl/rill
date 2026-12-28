# How much does the client’s read order change server cost?

**Keep FIFO as the default.** With one busy server CPU, reading the last reply of a group first increased throughput in 53 of 54 pairs across Rill, Tokio and C++ epoll. It reduced scheduled p99 in only 9 of 54 pairs with dedicated sender and server CPUs. The difference matters when interpreting the [one-worker results](one-worker.md).

[Local EPYC 9V74](../benchmarks/results/reply-waits/local/summary.md) · [Hosted Xeon 6973P-C](../benchmarks/results/reply-waits/x64/summary.md) · [Hosted Neoverse V3](../benchmarks/results/reply-waits/arm64/summary.md) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52257927827)

## Same sends, different reads

Each sender writes to a group of distinct WebSocket connections. FIFO verifies replies in send order. The tail-first client checks the last position and then walks the preceding positions in send order. Both refill only when the group finishes. A third control refills one credit per reply. The [client](../benchmarks/Rill.Benchmarks/ArrivalBatch.cs) keeps each request’s original timestamps, session and sequence.

A blocked sender can wake as soon as the first response arrives, then sleep again on later sockets. Waiting on a later response often gives the server time to finish many earlier responses. TCP guarantees order only within each connection. There is no guarantee that the last socket has the last ready reply.

With three senders and 16 positions each, these were Rill’s medians over three ordinary trials. The last column comes from two separate instrumented trials per variant. The arrows show FIFO to tail first.

| Machine | Verified k/s | Server CPU µs/update | Reads with a voluntary switch |
|---|---:|---:|---:|
| EPYC | 132.74 → 212.15 | 7.44 → 4.69 | 56.18% → 6.29% |
| Xeon | 176.30 → 234.33 | 5.67 → 4.26 | 45.18% → 6.28% |
| V3 | 205.74 → 240.87 | 4.86 → 4.15 | 49.83% → 6.29% |

The [probe](../benchmarks/Rill.Benchmarks/ReplyWaits.cs) samples Linux thread usage before and after each verification. A switched read includes one or more voluntary switches. Other waits during verification can count too. The ordinary timing binary omits these calls.

With either two senders of 24 or three of 16, the server process and all its threads ran on one logical CPU. Across both sender counts and all three stacks, tail first cut server CPU and voluntary client switches in 54/54 pairs, and kernel CPU in 53/54. Reply p99 improved in 28/54. Full refills can delay verification of replies already waiting in the kernel.

## Paced traffic at 315K updates/s

The [overlap study](overlap.md) keeps FIFO and changes how many replies can remain outstanding during the next send.

Each Linux host ran 126 ordinary trials and 12 diagnostic trials. All 414 trials used 4,096 connections, four idle expirations and verified state on all 4,092 active connections. The three stacks used the same wire code and Nettle handshake. Rill used .NET 11 speed-optimized Native AOT, Server GC, the hierarchical wheel, reply reuse and batch completion. Each process warmed for two seconds and measured for four. The paced runs included a 39,375-update primer. Rate counts verifications by cutoff. CPU and scheduled latency include draining the remaining replies. Scheduled p99 starts at intended arrival.

The split layout used two dedicated sender CPUs and two separate server CPUs under SCHED_OTHER. The shared layout paired one sender with one worker on each of four CPUs under SCHED_BATCH. The policies, number of lanes and placement changed together. Both layouts used groups of 16 and 1 ns sender timer slack. Loaded trials added at least 1 µs of measured sender CPU per update.

- Rill cleared 300K/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 together in 12/12 shared trials on each hosted machine. The local EPYC cleared 3/12, including 0/6 loaded. Rill missed the combined target in all 36 split trials.
- With shared CPUs and FIFO, Xeon scheduled p99 rose from 159 to 193 µs under added load. V3 rose from 142 to 159 µs. Both maintained about 315K/s. On the loaded V3, Rill used 2.83 µs of server CPU per update, Tokio 2.95 and C++ 2.65.
- Across the three stacks, tail first improved scheduled p99 in 19/54 shared pairs. At a fixed offer, reducing client switches alone does not establish that dispatch met its deadlines.

## Changing the server

[Hosted EPYC 9V45](../benchmarks/results/event-order/x64/summary.md) · [Hosted Neoverse N2](../benchmarks/results/event-order/arm64/summary.md) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52258411784)

A separate experiment reversed how Rill published the fresh events returned by each poll. Existing queued work stayed ahead of the batch. The script applied the change only to a temporary checkout. Each of eight workloads ran in four alternating pairs on each host, for 128 trials including HTTP and Redis.

With FIFO clients and one server CPU, reverse publication improved throughput and server CPU in 23/24 pairs and cut voluntary client switches in all 24. With three senders refilling 16 at once, verified k/s rose from 107.81 to 136.32 on EPYC and 114.90 to 150.51 on N2. With a tail-first client, reversing the server order lost throughput in all eight pairs. At 315K/s, scheduled p99 improved in only 6/16 pairs and neither build met the combined goal on these hosts. Production still publishes in poll order.

## Repeat

Use the build steps in the [reply workflow](../.github/workflows/reply-waits.yml) and [event workflow](../.github/workflows/event-order.yml) on a Linux host with four logical CPUs. Each report expects the directory printed by its script. The archived runs precede the [span conversion](span-interop.md). Each manifest identifies the exact measured revision.

```bash
bash scripts/compare-replies.sh
node scripts/reply-report.mjs artifacts/reply-waits
bash scripts/compare-event-order.sh event-order
node scripts/event-order-report.mjs artifacts/event-order
```
