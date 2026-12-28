# Sending buffered WebSocket counter replies together

[Local EPYC](../benchmarks/results/counter-bursts/local/summary.md) · [Hosted x64](../benchmarks/results/counter-bursts/x64/summary.md) · [Hosted Arm64](../benchmarks/results/counter-bursts/arm64/summary.md) · [Hosted comparison](https://github.com/davidfowl/rill/actions/runs/52227021786)

**With seven updates already buffered on a connection, the revised .NET 11 server delivered more updates per second, used less CPU per update and reduced p99 burst latency in all 12 pairs.** Clients waiting for one reply at a time saw mixed results. The burst rate cannot be substituted for the single-update latency target.

## .NET 11 results

These are medians of four alternating pairs for each depth. The same .NET 11.0.101 SDK built both servers on each machine. The original protocol and the revised protocol both used the current Rill transport. Arrows go from original to revised. Throughput is thousands of verified updates per second. CPU is process time, including kernel work, per update. The p99 is for the entire seven-update burst.

| Linux guest | Updates k/s | Server CPU µs | Sender CPU µs | Burst p99 µs | Active server RSS MiB |
|---|---:|---:|---:|---:|---:|
| EPYC 9V74 | 490.74 → 758.62 | 2.57 → 0.94 | 1.53 → 1.17 | 336 → 227 | 7.13 → 7.13 |
| EPYC 9V45 | 286.15 → 723.76 | 5.43 → 1.36 | 3.11 → 1.37 | 372 → 129.5 | 10.51 → 10.54 |
| Neoverse N2 | 426.35 → 518.97 | 3.26 → 1.30 | 2.28 → 1.93 | 214.5 → 160.5 | 8.69 → 8.69 |

The local EPYC has a four-CPU quota. The hosted EPYC runs both server threads on siblings of one physical core. The N2 reports separate cores. Compare the two values on each row. The 36 revised burst trials at depths one, four and seven verified **42,921,264 updates**, with zero additional measured managed bytes, collections or GC pause ticks in the server. Each positive control recorded 4,120 bytes. The figures exclude setup, native allocations and kernel memory. Active RSS cannot establish the idle memory target.

In a separate [local strace capture](../benchmarks/results/counter-bursts/local/trace.csv) both servers received 154-byte inputs. The original made 42,431 successful 18-byte sends. The revised server made 26,191 successful 126-byte sends. Each sample lasted 1.5 seconds. Normalized by response bytes that is **seven sends down to one** for seven replies. Tracing changes throughput. These runs are excluded from the rates above. TCP can split reads and writes, so the actual savings depend on which frames reach the parser together.

At depth four, server CPU also fell on every host, but N2 median throughput slipped from 289.35 to 287.39K/s. On the hosted EPYC, the depth-one rate fell from 129.94 to 129.02K/s and lost all four pairs. On the local EPYC, depth-one server CPU rose from 5.94 to 6.62 µs. Keep these costs visible when choosing a workload.

### Original one-update pressure test

| Linux guest | Continuous k/s | 315K/s verified by cutoff, k/s | Scheduled server CPU µs | Scheduled p99 ms |
|---|---:|---:|---:|---:|
| EPYC 9V74 | 275.70 → 282.85 | 227.38 → 236.47 | 6.29 → 6.30 | 1,518.95 → 1,412.05 |
| EPYC 9V45 | 207.18 → 205.66 | 193.58 → 195.30 | 8.14 → 8.12 | 2,453.20 → 2,398.10 |
| Neoverse N2 | 223.58 → 227.80 | 218.09 → 218.59 | 6.91 → 6.88 | 1,759.55 → 1,727.60 |

This test gives the protocol no opportunity to combine replies on the same connection. No scheduled run met the combined goal of over 300K verified updates/s, under 4.5 µs of server CPU per update and under 500 µs of schedule-to-verification p99. Dispatch-to-verification alone leaves out most of the delay at this offer. The test includes both sender and server limits.

## Why change the protocol?

The [Rill and Tokio profiles](tokio-cpu.md) put the largest share of server CPU in kernel send paths. [Sharing epoll](paired-poll.md) reduced polling in several tests but introduced handoffs. For a client with multiple ordered updates on the same connection, the application can reduce the actual number of sends while keeping each session on its owner.

The [C# counter](../samples/Rill.WebSockets/WebSocketProtocol.cs) already had a 129-byte reply buffer for the upgrade. Each uncompressed binary update arrives as a 22-byte masked frame. A reply needs two header bytes, an eight-byte sequence number and an eight-byte running total. Seven replies fit in 126 bytes. The optimization uses the existing buffer and adds no per-connection fields.

```mermaid
flowchart LR
  R[Read buffered input] --> A[Check mask, sequence and total]
  A -->|Valid| W[Encode one 18-byte frame]
  W --> B{Room and next complete update?}
  B -->|Yes| C{Sequence and sum valid?}
  C -->|Yes| W
  C -->|No| D[Submit valid prefix]
  B -->|No| D
  D --> P[Drain pending bytes]
  P --> T[Process remaining input]
```

There is no batching delay. A single update is written immediately. Only consecutive, complete, final, masked binary frames of exactly 16 payload bytes can join the batch. Each frame uses its own mask. The reply to each contains the total **at that sequence**, and the wire still carries a separate WebSocket message for each update.

A partial header, control frame, fragmented message or invalid update ends the batch. Sequence and overflow checks run before changing the state. An invalid suffix stays unread until the valid replies drain. The next callback handles the suffix, including a 1008 close for an invalid sequence or overflow. The protocol renews the idle timer once at the end of the callback. The transport retains the pending range through short writes. [Tests](../tests/Rill.Tests/WebSocketTests.cs) cover all 22 partial-tail lengths, the seven-frame cap, interleaved ping, duplicate sequence, overflow and a TCP pipeline crossing multiple batches.

## Keep one update cheap

On .NET 11 the [single-update callback medians](../benchmarks/results/counter-bursts/callbacks.md) were 45.48 ns originally, 47.49 ns in the first batched version and 45.99 ns with the revised decoder. The [original](../benchmarks/results/counter-bursts/local/baseline.asm) and [revised](../benchmarks/results/counter-bursts/local/candidate.asm) Native AOT listings show the same byte swaps. The revised path branches to WriteBatch at 44 bytes and otherwise decodes the fixed fields without separate checks for each load. It keeps the output bounds check.

### Prior .NET 10 controls

On .NET 10 the [first attempt](https://github.com/davidfowl/rill/commit/089cf41046731c496ff94429ef6143cce101f24f) combined buffered replies. It won all 12 seven-update pairs on the [local EPYC](../benchmarks/results/counter-bursts/net10/initial/local/summary.md), [hosted EPYC](../benchmarks/results/counter-bursts/net10/initial/x64/summary.md) and [Neoverse V3](../benchmarks/results/counter-bursts/net10/initial/arm64/summary.md). The [hosted tests](https://github.com/davidfowl/rill/actions/runs/52225717965) also exposed a reason to keep the one-update control. On V3, continuous throughput fell from 443.87K/s to 436.89K/s. One update never needs a batch.

The [initial x64 assembly](../benchmarks/results/counter-bursts/net10/initial/local/candidate.asm) called a separate 183-byte ApplyFrame helper after checking the header. That helper checked the lengths of the mask and each integer again. The [revised .NET 10 code](../benchmarks/results/counter-bursts/net10/local/candidate.asm) takes a checked 22-byte slice and inlines the decoder. The single-update path checks the frame length and header, branches away for a possible batch, then loads and byte-swaps the mask and fields directly. It still checks the sequence, sum overflow and output range. The batch loop also uses exact-size slices. No unsafe pointer operations are needed.

The [isolated callback test](../benchmarks/peers/ContextProbe.cs) measured one state transition, reply verification, write completion and timer renewal per message. Each of 12 rounds per version covered 2,097,152 updates across 4,096 connection slots on one pinned CPU. All six launch orders ran twice. On .NET 10 the three versions used **47.55 ns** (original), **49.30 ns** (first batch) and **47.51 ns** (revised) per update at the median. All reported zero measured thread allocations. The [observations](../benchmarks/results/counter-bursts/net10/callbacks.md) have overlapping ranges and include slower outliers. This isolates callback work. It cannot explain a whole TCP result measured in microseconds.

The [earlier .NET 10 run](https://github.com/davidfowl/rill/actions/runs/52226288979) exercised the same revised parser on [local x64](../benchmarks/results/counter-bursts/net10/local/summary.md), [hosted x64](../benchmarks/results/counter-bursts/net10/x64/summary.md) and [Arm64](../benchmarks/results/counter-bursts/net10/arm64/summary.md). All 12 seven-update pairs improved. Machines, scheduling and build times varied between studies. Use the contemporaneous baseline in each table to isolate the protocol change. These runs do not isolate the runtime upgrade.

## How the measurements work

The [harness](../scripts/compare-counter-bursts.sh) builds two copies of [952e902](https://github.com/davidfowl/rill/commit/952e9025c970fd597e0da891a2bde1656f98d7c3) with .NET 11. The baseline replaces just WebSocketProtocol.cs with [1f1a108](https://github.com/davidfowl/rill/commit/1f1a108ee40bd09e916ec3a1c13d30dc0bd7a2af). Both use speed-optimized Native AOT, server GC, two workers, full ready batches and the hierarchical wheel. Each pair alternates launch order across four rounds with fresh server processes. The measurements use the C# sample directly. The cross-language comparison continues to use its own shared wire implementation.

* The [burst driver](../benchmarks/Rill.Benchmarks/CounterBurst.cs) shuffles 4,096 upgraded loopback connections and rotates through groups of 16 sockets on a single sender CPU. Each socket gets one send containing one, four or seven masked updates. The sender checks every response header, sequence and signed total before reuse. It measures a full burst from encoding to final verification. The one-second warm-up and three-second measured phase preserve state across the boundary. GC and RSS samples bracket steady traffic. Setup and teardown are outside that interval.
* The existing [pressure driver](../benchmarks/Rill.Benchmarks/RefreshLab.cs) uses two sender CPUs, one outstanding update per active socket, four required idle expirations, two seconds of warm-up and four measured seconds. Rolling refills return a credit after each verification. The 315K/s schedule refills a group of 16 **different connections**. Scheduled throughput counts replies verified by the cutoff and CPU includes the final drain. This is the control for applications that wait for each reply before issuing another update.

## Reproduce

Use Linux with four available logical CPUs, .NET 11, the Native AOT prerequisites, Node.js and the baseline commit in local history. Set FOUR_CPUS to override the client and server CPU masks. WS_TRACE adds separate local strace samples and requires permission to attach to the child server. Omit it to run only timing and memory measurements.

```sh
WS_REVISION=952e9025c970fd597e0da891a2bde1656f98d7c3 WS_TRACE=1 bash scripts/compare-counter-bursts.sh
CPU=2 bash scripts/counter-callbacks.sh
node scripts/counter-burst-report.mjs benchmarks/results/counter-bursts/local
```

The script writes the builds, raw observations and summary to a fresh directory under artifacts. The [report](../scripts/counter-burst-report.mjs) validates each test matrix and regenerates tables from archived rows. To inspect the disassembly run `dotnet run --file scripts/Codegen.cs -- websocket "$out/candidate/artifacts/peers/aot/RillAot" candidate.asm` with the result directory in `out`. The archive keeps the counter methods from both server builds. The [callback script](../scripts/counter-callbacks.sh) needs both intermediate commits and produces a separate [manifest](../benchmarks/results/counter-bursts/callbacks.txt).
