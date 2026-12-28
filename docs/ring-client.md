# Can the generator issue more WebSocket updates with fewer syscalls?

**The grouped client reduced CPU per update on Arm64 but did not increase the verified rate.** The Xeon showed little change in CPU cost. The ordinary client remains the default. This experiment changes the benchmark client only. All three servers still use their own epoll loops.

[Revision](https://github.com/davidfowl/rill/commit/69190f69ec7752fb1e9e8ebe44c1c8e60a626a0b) · [Hosted jobs](https://github.com/davidfowl/rill/actions/runs/52217756348) · [Xeon 8370C](../benchmarks/results/ring-client/x64/summary.md) · [Neoverse N2](../benchmarks/results/ring-client/arm64/summary.md)

## Each send still goes to a different TCP connection

Two pinned senders claim groups of at most 16 arrivals from a shared clock. They wait until the last member is due and then encode fresh masked frames. Each sender cycles through its own globally shuffled partition. One sequence number and one signed delta make up the 16-byte payload. Neither sender reuses a socket before verifying the reply. Four of the 4,096 sessions must expire. All 4,092 others must advance and pass a final state check.

| `RILL_WS_DRIVER` | Submission | Verification |
|---|---|---|
| direct | Encode and send each update immediately | Blocking FIFO |
| staged | Prepare all frames, then call send on each socket | Blocking FIFO |
| send | Submit all sends together through io_uring | Blocking FIFO |
| duplex | Submit sends and a nonblocking receive for each socket together | Finish any missing bytes in FIFO order |

The [client](../benchmarks/Rill.Benchmarks/RingBatch.cs) uses one 64-entry ring per issuing thread, SINGLE_ISSUER and DEFER_TASKRUN. Each group uses separate request and reply regions in pinned memory. Completions can arrive out of order. The client checks generation, index and uniqueness before reusing memory. A partial send is finished before waiting for replies. A speculative read must never wait on the unsent suffix. The [tests](../tests/Rill.Tests/BatchTests.cs) cover reordered completions, errors, queue wrap, full groups and short tails.

## What the client saved

Medians of three fresh trials at 315K scheduled arrivals/s. The cutoff counts replies verified within four seconds. CPU and latency include the final drain. Timing begins at the target arrival for scheduled p99 and just before encoding for the shorter latency measurement. In grouped modes the latter includes waiting for the rest of the frames to be encoded. Each Rill trial used speed-optimized Native AOT, Server GC, the timing wheel, ready batch completion and reusable replies.

| Host | Driver with Rill | Verified k/s | Client µs/update | Server µs/update | From encode p99 µs | Scheduled p99 ms |
|---|---|---:|---:|---:|---:|---:|
| Xeon | direct | 162.43 | 11.68 | 9.13 | 180 | 3,664.5 |
| Xeon | staged | 168.50 | 11.20 | 8.78 | 204 | 3,382.6 |
| Xeon | send | 162.29 | 11.66 | 9.25 | 211 | 3,697.8 |
| Xeon | duplex | 160.99 | 11.64 | 9.29 | 217 | 3,763.6 |
| N2 | direct | 238.40 | 7.75 | 6.63 | 117 | 1,287.2 |
| N2 | staged | 230.42 | 7.39 | 6.70 | 158 | 1,445.7 |
| N2 | send | 235.06 | 6.87 | 6.60 | 159 | 1,356.5 |
| N2 | duplex | 234.27 | 6.73 | 6.56 | 160 | 1,341.2 |

At this rate duplex needed about 63 io_uring_enter calls per thousand updates on both machines. Full replies were already available for 92.1% of speculative reads on Xeon and 69.9% on N2. The Xeon assigned the client and server different logical CPUs on the same two physical cores. The N2 exposed four separate cores. Client process time can omit asynchronous kernel work.

The same direct client verified 241.66K/s with C++ and 193.68K/s with Tokio on N2. On Xeon those rates were 162.51K/s and 161.19K/s. The 360K/s Rill reserve runs topped out below 300K/s with every client. Even at 120K/s pacing can consume otherwise idle sender CPU while spinning. These tests leave independent generator headroom unproven.

## Check the wire separately

Each [Xeon trace](../benchmarks/results/ring-client/x64/strace.txt) and [N2 trace](../benchmarks/results/ring-client/arm64/strace.txt) used 1,024 sockets, a seven-position FIFO, a 2,500-update primer and 80,012 measured updates. TCP_INFO reported 1,760,264 bytes sent and 1,440,216 received during measurement. The tracer followed the client across its entire lifetime and detached on server exec. On N2 duplex used 4,095 sendto, 39,206 recvfrom and 20,970 io_uring_enter calls versus 109,539 sendto and 109,540 recvfrom for direct. Warm-up work varies. Compare the untraced trials for CPU and throughput.

Run the [Linux WebSocket driver workflow](../.github/workflows/ring-client.yml) on a host that allows io_uring. After building the matched peers and the speed AOT host with Nettle the command is `bash scripts/compare-ring-client.sh`. An unsupported kernel fails the ring run explicitly. To validate an archive run `node scripts/ring-client-report.mjs benchmarks/results/ring-client/arm64`.
