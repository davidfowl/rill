# Where did each update cross 500 µs?

The [receive timestamp follow-up](reply-stamps.md) separates the return path at the Linux software receive timestamp and checks the cost of keeping four replies in flight.

**90.6% of late replies were already late when the client began encoding their request.** This fraction pools all late replies in 27 instrumented runs on a local EPYC 9V74. A sender can be delayed by the previous group of responses, a CPU pause or its own work. A late dispatch alone cannot assign blame to the client.

[Per-run deadlines](../benchmarks/results/stamps/epyc/arrivals.csv) · [Verified throughput and CPU](../benchmarks/results/stamps/epyc/pressure.csv) · [Median intervals](../benchmarks/results/stamps/epyc/summary.md) · [Uninstrumented study](reserve.md)

## Four times on one clock

```mermaid
sequenceDiagram
    participant C as Sender
    participant S as Server
    participant M as Timestamp record
    C->>C: Scheduled arrival
    C->>C: Dispatch starts
    C->>S: Masked 22-byte update
    S->>S: Complete frame available to parser
    S->>M: Publish timestamp and sequence
    S->>C: 18-byte state reply
    C->>C: Verify sequence and total
    C->>M: Check timestamp and sequence
```

The diagnostic adds one server timestamp after the [shared parser](../benchmarks/peers/matched/wire.c) has a complete frame and before unmasking it. The [server](../benchmarks/peers/matched/arrival.h) reads Linux `CLOCK_MONOTONIC`. The [client](../benchmarks/Rill.Benchmarks/ArrivalRecords.cs) uses the same clock through `Stopwatch` on 64-bit Linux. The two processes run on one host. The observed interval from dispatch to the parser includes client encoding, the TCP write, kernel work and server scheduling. The interval after that includes parsing, response submission, TCP and the client's FIFO verification. Neither interval measures pure server service time.

The driver upgrades sockets serially. The instrumented server uses the nonzero upgrade field as a one-based index into a shared mapping, then checks that the first update's total equals the original zero-based admission index. Shuffling keeps the client's original index for each socket. There are 4,096 records of 64 bytes each. Each record carries the timestamp and sequence for one connection.

The server publishes the sequence with release ordering after writing the time. The client reads it with acquire ordering after verifying the TCP response. Only one request can be outstanding on a session, so the server cannot overwrite the record until the sender has checked it. The run fails on a stale sequence, an out-of-order clock, a missing reply or an inconsistent sum of intervals. No timestamp travels on the wire.

## Counting first misses

Each row sums three runs. An update is counted in exactly one of the three miss columns. The final column divides the first miss count by the sum of the three. This keeps every comparison on the same request, including replies verified after the four-second cutoff.

| Mode | Server | Updates | Late at dispatch | Newly late by parser | Newly late at verification | Share already late at dispatch |
|---|---|---:|---:|---:|---:|---:|
| Fixed 315K | Rill | 3,780,000 | 338,734 | 21,587 | 16,157 | 89.97% |
| Pooled 315K | Rill | 3,780,000 | 164,092 | 14,427 | 9,336 | 87.35% |
| Pooled 360K | Rill | 4,320,000 | 179,939 | 15,648 | 9,768 | 87.62% |
| Pooled 360K | Tokio | 4,320,000 | 282,342 | 24,312 | 14,288 | 87.97% |
| Pooled 360K | C++ epoll | 4,320,000 | 280,594 | 15,299 | 9,509 | 91.88% |

At 360K/s, the median Rill trial had a 154 µs dispatch-to-parser p99 and a 96 µs parser-to-verification p99. Scheduled p99 was **15.63 ms**. Pooling reduced Rill's total late replies at 315K/s from 376,478 to 187,855 but did not consistently improve p99. The late updates clustered in different runs. The next place to measure is the wait for the sender's previous group to drain.

## Scope and reproduction

These are diagnostic measurements. Each server performs an extra clock read and shared write, and the client reads each record after timing the reply. This affects the next request. The test used the [inlining candidate](context.md) at [f868b68](https://github.com/davidfowl/rill/commit/f868b68123429a429cbc2e6736fde0f075844396). The normal library and clients omit the timestamp code. Use the [ordinary TCP comparison](context.md#what-happened-over-tcp) for transport performance.

Start with the [matched Linux build](native.md) and Nettle. The [driver](../scripts/compare-stamps.sh) builds a private copy of the shared library and the instrumented sender under `artifacts`. Each of four senders shares a CPU with its worker. Each group contains up to 16 updates. The client keeps every original deadline, checks four idle expirations and verifies every active connection.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
bash scripts/compare-stamps.sh check
bash scripts/compare-stamps.sh
node scripts/stamp-report.mjs benchmarks/results/stamps/epyc
```
