# The cost of a WebSocket message

**The largest gain came from validating text in bulk.** In the final local TCP trials, 4 KiB ASCII echo throughput increased 27–33%, mixed Unicode increased 32–33% and compressed ASCII increased 47–72%. Ping and binary echo changed direction when the CPU pairs were reversed. The stateful counter showed no consistent network gain. It remains an open performance problem.

This compares the C# sample at [5cf9f68](https://github.com/davidfowl/rill/commit/5cf9f68d1d0342c801b9b59cc03084a6fb881e32) with [7f0ba4a](https://github.com/davidfowl/rill/commit/7f0ba4a18fbf94bbb3b41f3cb0fd7184b81f89aa). Both use Rill's native transport, Server GC, speed-optimized NativeAOT and the hierarchical wheel. The [multi-runtime comparison](comparison.md) uses a different, shared native parser. These results establish no ranking against another WebSocket implementation.

## TCP echo on EPYC 9V74

One worker, one sender, 16 persistent sockets. Each cell shows baseline → candidate. The second placement swaps the two CPU pairs without changing either server or client binary. Throughput is verified messages per second in thousands. Server CPU is process microseconds per verified message, including kernel work.

| Message | k/s | CPU µs | p99 µs | Swapped k/s | Swapped CPU µs | Swapped p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| Ping 16 B | 189.96 → 192.29 | 4.18 → 4.26 | 112.5 → 116 | 218.04 → 215.81 | 3.67 → 3.61 | 106 → 109 |
| Binary 4 KiB | 104.23 → 105.98 | 8.32 → 8.28 | 226.5 → 204 | 109.52 → 104.95 | 7.78 → 8.08 | 209.5 → 219.5 |
| ASCII 4 KiB | 79.62 → 101.21 | 11.22 → 8.62 | 294 → 214 | 81.20 → 107.63 | 10.63 → 7.73 | 293 → 211 |
| Mixed Unicode 4 KiB | 67.70 → 89.33 | 13.51 → 9.89 | 316 → 256 | 67.67 → 90.30 | 12.93 → 9.58 | 369 → 263 |
| Compressed ASCII 4 KiB | 84.18 → 124.03 | 10.70 → 6.84 | 229.5 → 159 | 81.61 → 140.08 | 10.85 → 5.84 | 263 → 155.5 |

Each of the three text workloads won eight of eight paired throughput trials. The compressed workload sends 43 payload bytes representing 4,096 repeated ASCII bytes. Compression changes both the wire size and the amount of CPU work. Compare each row with its own baseline.

In the candidate's text runs, median client CPU ranged from 0.55 to 0.72 cores and median server CPU from 0.82 to 0.89. Both processes have time waiting for their peer. The batch barrier and FIFO verification can limit throughput even with spare client CPU. These are loopback measurements of the complete exchange with this client. The [callback measurements](#callback-cost) isolate work inside the process.

The candidate verified **10,189,440** timed messages across the two placements with zero measured managed allocations, collections or pause ticks during the timed intervals. Inflaters, input storage and reply buffers had already been initialized. See [all observations](../benchmarks/results/ws-cost/local/summary.md#tcp-echo), [first placement](../benchmarks/results/ws-cost/local/echo.csv) and [reversed placement](../benchmarks/results/ws-cost/local/reverse.csv).

## Why memory needs a churn test

The warmed allocation results leave out the most expensive part of compression. Each negotiated connection creates a private inflater on its first compressed message. It can retain both managed storage and native state. The [decoder](../samples/Rill.WebSockets/WebSocketDeflate.cs) now reuses only the 1,028-byte input staging area on the executing thread. It resolves the thread-local buffer inside a synchronous read, so moving a partially decoded connection to a different worker leaves its dictionary intact. No application callback runs inside that read.

In the four-cycle test, the server admitted 4,096 connections, verified one 4 KiB text echo on each, and checked close and EOF before starting the next cohort. Allocation per lifetime went from 173.9 to 166.0 bytes for plain ASCII and from 9,660.0 to 8,500.1 bytes with compression. On all three machines the first compressed cohort used about 4.6 MiB less RSS. **After four cohorts the candidate used more RSS on all three.** For example the local process ended at 166.43 MiB versus 120.83 MiB with the baseline. Fewer allocated bytes do not guarantee lower resident memory at a particular time.

The [extended test](https://github.com/davidfowl/rill/actions/runs/52210124270) compares [per-stream staging](https://github.com/davidfowl/rill/commit/60f48c42814cb9cc72fc408484944de0bccfebe0) to [per-worker staging](https://github.com/davidfowl/rill/commit/5cf9f68d1d0342c801b9b59cc03084a6fb881e32) directly. Both builds include the same masking and validation code. Each trial opened and closed **65,536** compressed connections in 16 cohorts. The table shows medians from three alternating pairs per host. Memory is MiB, pauses are total milliseconds per process.

| Host | Live RSS at 4 | Live RSS at 16 | RSS after close | Peak working set | GC pauses ms |
|---|---:|---:|---:|---:|---:|
| [EPYC 9V74](../benchmarks/results/ws-cost/local/churn.csv) | 123.5 → 170.3 | 338.5 → 168.2 | 338.5 → 168.2 | 338.5 → 281.0 | 118.3 → 155.5 |
| [EPYC 9V45](../benchmarks/results/ws-cost/x64/churn.csv) | 107.3 → 156.9 | 275.8 → 134.0 | 227.0 → 85.2 | 275.8 → 236.8 | 64.1 → 63.3 |
| [Neoverse N2](../benchmarks/results/ws-cost/arm64/churn.csv) | 163.6 → 193.4 | 350.6 → 207.9 | 350.6 → 188.4 | 350.6 → 323.7 | 64.8 → 59.5 |

The hosted x64 churn trial ran on an EPYC 9V45. The shorter hosted x64 trial ran on a Xeon. The longer test changed the conclusion about retained memory. The two versions reached different collection counts and heap sizes at the checkpoints. On the hosted machines the median Gen 0/1/2 counts changed from 26/8/3 to 35/8/2. The local EPYC went from 26/8/3 to 42/11/4 and cumulative GC pauses increased by 37 ms. We kept the shared staging buffer for the lower allocation rate and lower peak working set in these longer trials. The higher mid-run RSS matters for capacity planning. Sampling after close does not determine how much memory is reachable. No test forces a collection or a native allocator trim.

## Stateful connections over TCP

For each host, the entries show the baseline followed by the candidate. Each column is a median over four alternating pairs. Throughput, CPU and send p99 come from saturation. Scheduled p99 includes the backlog at 315,000 arrivals/s. Idle RSS covers 4,096 sockets with five-minute deadlines.

| Server host | Updates k/s | CPU µs/update | Send p99 µs | Scheduled p99 µs | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|
| [EPYC 9V74](../benchmarks/results/ws-cost/local/summary.md) | 463.14 → 444.98 | 3.70 → 3.85 | 278 → 285 | 3,914 → 849 | 7.420 → 7.332 |
| [Xeon 6975P-C](../benchmarks/results/ws-cost/x64/summary.md) | 530.13 → 532.70 | 3.42 → 3.40 | 147 → 148.5 | 190 → 188 | 10.709 → 10.697 |
| [Neoverse N2](../benchmarks/results/ws-cost/arm64/summary.md) | 260.90 → 257.23 | 5.81 → 5.85 | 279.5 → 282 | 531,350 → 547,250 | 8.895 → 8.863 |

The candidate won two of four saturation pairs on each x64 host and lost all four on N2. N2 verified 276.52k/s by the paced cutoff. Only the Xeon met the 500 µs scheduled latency target. The server used about 0.47–0.67 µs of user CPU per saturated update across the three machines. System CPU accounted for most of the server cost. A difference of a few nanoseconds in a callback cannot close that gap on its own.

The protocol state shrank from 48 to 40 bytes and the full inline connection slot from 104 to 96. Admission, upgrade and first update went from **196.94 to 188.94 managed bytes per connection**, including the amortized cost of shared pages and timers. That saves exactly 32 KiB across 4,096 slots. The process RSS change includes executable pages, allocators, the GC and libraries. The upgrade uses the platform SHA-1 implementation.

In 12 separate process-wide diagnostics the candidate verified **19,419,377** timed updates. The baseline and candidate both recorded **zero additional managed bytes, zero collections and zero GC pause ticks** during those intervals. The blank intervals also measured zero and a 4,096-byte array registered 4,120 bytes. Setup, native allocations, client memory and connection churn require their own accounting.

## Callback cost

Median NativeAOT time per verified message, in nanoseconds. The control includes byte checks, deadline renewal and completion. No I/O or frame generation occurs in these loops. The linked host summaries also include all full-optimization JIT measurements, sizes and per-pair win counts.

| Work | EPYC 9V74 | Xeon 6975P-C | Neoverse N2 |
|---|---:|---:|---:|
| Counter | 50.5 → 56.1 | 46.8 → 45.0 | 65.7 → 63.7 |
| 16-byte ping | 53.6 → 59.1 | 51.25 → 50.87 | 68.4 → 66.2 |
| Binary 4 KiB | 359 → 297 | 309 → 253 | 325 → 306 |
| ASCII 4 KiB | 3,880 → 428 | 1,928 → 327 | 2,749 → 500 |
| Mixed Unicode 4 KiB | 5,038 → 2,005 | 4,934 → 1,963 | 4,560 → 2,412 |
| Compressed ASCII 4 KiB | 4,084 → 693 | 2,142 → 594 | 3,233 → 996 |

The local NativeAOT counter and ping medians regressed by about 11% and 10%. Both improved under the local JIT and the hosted NativeAOT runs. The [local raw callback observations](../benchmarks/results/ws-cost/local/callback.csv) include the slower trials. Every improvement and regression above compares two complete versions on the same host.

## From C# to machine instructions

```mermaid
flowchart TD
    A[OnRead borrows input] --> B{Complete 22 byte counter update?}
    B -->|Yes| C[Check sequence and sum]
    C --> D[Check one 18 byte output span]
    B -->|No| E[Upgrade, short header, or general parser]
    E --> F[Validate frame and message state]
    F --> G[Unmask into the reply buffer]
    G --> H{Compressed?}
    H -->|Yes| I[Worker scratch feeds connection inflater]
    I --> J[Check decoded length and UTF-8]
    H -->|No| J
    D --> K[Return 8 byte result]
    J --> K
    K --> L[Consume, lend output and refresh deadline]
    L --> M[OnWritable or OnClose releases the borrow]
```

The diagram follows successful data messages. The [state machine](websocket.md#what-the-low-level-api-has-to-do) also handles incomplete headers, continuations, control messages and failures.

**Keep the buffer in the slot.** [`RealtimeState.Read`](../samples/Rill.WebSockets/WebSocketProtocol.cs) returns a readonly primary-constructor struct with `int Consumed`, checked `ushort Length` and `bool Close`. The largest output is one 16 KiB chunk. `OnRead` already has the array and lends a checked range to the connection. A legacy test adapter can still construct a `Reply`. The hot path no longer returns a structure containing a managed reference. The one connection-specific reference holds either the echo stream or the counter's occasional fragment array. A connection cannot switch routes after upgrade.

**Give the compiler a single bound.** The counter calls `Output().AsSpan(0, 18)` before writing the fixed header and two big-endian 64-bit fields. In the [x64 JIT size report](../benchmarks/results/ws-cost/local/jit.txt) the writer shrank from 280 to 182 bytes. The original writer checked the output length five times for stores and once more to build the reply range. The new writer checks it once. The null check and the independent transport checks remain. The optimized x64 JIT emitted the following sequence after acquiring the array.

```asm
test     rax, rax
je       SHORT G_M000_IG07
cmp      dword ptr [rax+0x08], 18
jl       SHORT G_M000_IG07
add      rax, 16
mov      word ptr [rax], 0x1082
lea      rcx, bword ptr [rax+0x02]
movbe    rdx, qword ptr [rbx+0x10]
mov      qword ptr [rcx], rdx
add      rax, 10
movbe    rcx, qword ptr [rbx+0x18]
mov      qword ptr [rax], rcx
mov      rax, 0x1200000000
mov      ecx, r15d
or       rax, rcx
```

The final three instructions combine the length 18 with the consumed byte count in one return register. Linux x64 NativeAOT used two `bswap` instructions in place of the JIT's `movbe` loads. Its `Read` tail-jumps to either `Update` or `ReadFrame`. The uncommon error writer stays out of line.

**Keep the checks around the vector loop.** [`WebSocketFrame.Decode`](../samples/Rill.WebSockets/WebSocketFrame.cs) bounds the destination and uses `MemoryMarshal.Cast` to view full vectors, then words. It handles the last one to three bytes individually. The mask rotates by the actual bytes consumed before the next read. On the local x64 host the JIT emitted a 32-byte loop with no range-check branch inside it.

```asm
vpxor    ymm1, ymm0, ymmword ptr [rdi+r9]
vmovups  ymmword ptr [rdx+r9], ymm1
add      r9, 32
dec      r10d
jne      SHORT G_M000_IG04
```

The portable x64 NativeAOT build uses 16-byte `movups` and `pxor`. On Arm64, `AdvSimd.IsSupported` selects a checked `[InlineArray(4)]` of vectors for full blocks. The [Arm64 disassembly](https://github.com/davidfowl/rill/actions/runs/52208499879/job/161446533394) shows four `ldr q17`, `eor v17.16b`, `str q17` groups at offsets 0, 16, 32 and 48 and one loop branch per 64 bytes. There is no explicit `Unsafe` call in the sample masking code.

**Validate complete text in bulk.** Resolve pending continuation bytes before calling `Utf8.IsValid`. When a chunk ends with a non-ASCII byte, preserve the last possible scalar for the incremental validator. The same checks run on inflated text. The implementation accepts valid split scalars and rejects incomplete final scalars, overlong encodings, surrogate values and values above U+10FFFF.

Code size is a tradeoff. The local NativeAOT `Update` went from 278 to 181 bytes and `Control` from 569 to 371, with close validation in a separate method. Mask decoding grew from 258 to 302 bytes and text validation from 250 to 562. The [baseline](../benchmarks/results/ws-cost/local/baseline.calls) and [candidate](../benchmarks/results/ws-cost/local/candidate.calls) files list static direct calls, jumps and symbol sizes. They do not measure dynamic call frequency. The benchmark also saves full JIT and NativeAOT assembly in its artifact directory.

## How to reproduce it

On Linux use a full clone, .NET 11 with NativeAOT prerequisites, binutils, Python 3, Node 24, four CPUs and a file descriptor limit of at least 8,400. Use the [manual workflow](../.github/workflows/ws-cost.yml) on both architectures or run locally.

```sh
# Run the archived candidate with all counter, callback, echo and churn trials
WS_REVISION=5cf9f68d1d0342c801b9b59cc03084a6fb881e32 WS_ECHO=1 bash scripts/compare-ws-cost.sh

# Compare input staging with the two recorded builds over 16 cycles
bash scripts/compare-echo-churn.sh

# Compare HEAD with the same baseline using just the counter and callback trials
bash scripts/compare-ws-cost.sh
```

Set `FOUR_CPUS=0,1,2,3` to select a specific placement. The [driver](../scripts/compare-ws-cost.sh) stages both servers from the same revision. The baseline replaces only `WebSocketProtocol.cs`, `WebSocketFrame.cs` and `WebSocketDeflate.cs` with their [7f0ba4a](https://github.com/davidfowl/rill/commit/7f0ba4a18fbf94bbb3b41f3cb0fd7184b81f89aa) counterparts. This keeps the host, client, GC probe and thread placement identical. It prints both paths, records CPU topology and binary hashes, captures disassembly and writes raw CSVs and a [checked summary](../scripts/ws-cost-report.mjs). The [16-cycle control](../scripts/compare-echo-churn.sh) writes its own manifest and CSV. Put those two files alongside the shorter run’s CSVs and rerun the summary script on that directory to include the additional table. `WS_LIFETIME=1` adds churn without the two echo rotations. The JIT listings use full optimizations with tiering off. They cannot predict the exact code tiered PGO will produce in an application.

| Experiment | Measurement boundary |
|---|---|
| [Callbacks](../benchmarks/peers/EchoProbe.cs) | Six alternating pairs for JIT and NativeAOT per host. Deterministic, prebuilt frames. Uses real slots, write completion, deadline renewal, and byte checks. The counter rotates over 4,096 slots. Each echo case reuses a single connection. Allocation is per calling thread. |
| [Counter over TCP](../benchmarks/Rill.Benchmarks/RefreshLab.cs) | Four alternating pairs with two seconds warm-up and four timed seconds. Four workers and four senders share four CPUs, paired by lane under Linux SCHED_BATCH. FIFO verification, one outstanding request per socket, 16 per sender. Four silent sessions must expire at three seconds. Saturation refills one at a time. The paced run refills 16 at 315,000 scheduled arrivals/s. |
| [Echo over TCP](../benchmarks/Rill.Benchmarks/EchoLoad.cs) | Four alternating pairs in each placement. One sender and one worker pinned to distinct CPUs with separate two-CPU process masks. A batch sends 16 fresh masked requests on 16 sockets, then verifies all echoes in order before reuse. One second of warm-up and two measured seconds. p99 includes encoding after mask generation, FIFO waiting and byte checks. |
| [Server memory](../benchmarks/peers/RillAot/GcProbe.cs) | Six acknowledged samples with formatting deferred until shutdown. Process-wide precise allocated bytes, Gen 0/1/2 counts, pause ticks and estimated managed heap. The client records RSS from Linux smaps_rollup and the OS peak working set. Blank checkpoints and a 4,096-byte array are controls. No forced collection. Sampling stays outside the timed interval. Counter speed trials disable the probe entirely. |
| [Idle memory](../benchmarks/Rill.Benchmarks/ResidentMemory.cs) | Separate process with a verified first update and five-minute deadlines. Sum smaps at 1, 1,024 and 4,096 sockets. RSS counts resident shared mappings in full. PSS apportions shared pages. Both exclude client memory and kernel socket buffers. |

Echo probes use 16-byte pings unless the name gives another size. The ASCII and binary data cases use 4,096 bytes unless marked 16 or 125. Mixed text repeats `abc 🙂` to 4,096 bytes. The fragmented case splits inside the emoji, at byte 2,046. The compression case sends precompressed repeated ASCII with a fresh mask on TCP. The server inflates and validates the text, then forwards the unmasked compressed bytes unchanged. This measures the negotiated echo behavior. It excludes recompressing edited application messages, TLS and WAN effects.

## Iterations and checks

Each row uses alternating before/after pairs on the listed machines. The hosted x64 machines changed between runs. Compare each build to its own baseline. Percentages across different machines cannot isolate one code change.

| Revision | What was tested | Records |
|---|---|---|
| [7137b00](https://github.com/davidfowl/rill/actions/runs/52207018488) | Compact state and return value, bulk UTF-8, checked vector masking. A 16-byte ping slowed on all three hosts. | [Local](../benchmarks/results/ws-cost/initial/local/summary.md) · [x64](../benchmarks/results/ws-cost/initial/x64/summary.md) · [Arm64](../benchmarks/results/ws-cost/initial/arm64/summary.md) |
| [5629b95](https://github.com/davidfowl/rill/actions/runs/52207534993) | Inline the common short header, isolate close validation and add more control sizes. NativeAOT ping recovered, but the Arm64 4 KiB binary callback lost all six pairs. | [Local and TCP echo](../benchmarks/results/ws-cost/short/local/summary.md) · [x64](../benchmarks/results/ws-cost/short/x64/summary.md) · [Arm64](../benchmarks/results/ws-cost/short/arm64/summary.md) |
| [60f48c4](https://github.com/davidfowl/rill/actions/runs/52208499879) | Four-vector block on Arm64. NativeAOT 4 KiB binary fell from 324.43 to 307.47 ns in this comparison. | [x64](../benchmarks/results/ws-cost/block/x64/summary.md) · [Arm64](../benchmarks/results/ws-cost/block/arm64/summary.md) |
| [5cf9f68](https://github.com/davidfowl/rill/actions/runs/52209195102) | Reuse the compressed input staging area on the executing thread. Check isolated dictionary ownership, churn and CPU. | [Local](../benchmarks/results/ws-cost/local/summary.md) · [x64](../benchmarks/results/ws-cost/x64/summary.md) · [Arm64](../benchmarks/results/ws-cost/arm64/summary.md) |

The first local script was edited while the shell was running and reported a syntax error after its last observation. The full set of 32 trials, all six checkpoints per diagnostic and all 216 callback measurements passed the same offline validator. The two hosted copies ran to completion. Later local comparisons used an unchanged script throughout.

One [Autobahn client](https://github.com/davidfowl/rill/actions/runs/52207535049) was killed during case 12.4.10 before reporting a result. The runner now partitions the pinned suite into 301 core, 90 group 12 and 126 group 13 cases. It checks exact ID membership against the original manifest. See [conformance](websocket.md#conformance) for the completed run.
