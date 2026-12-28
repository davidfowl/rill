# One native event buffer per loop

[Before](https://github.com/davidfowl/rill/commit/178e12b8ef8758a33ced38c0eb619f138e5354bc) · [After](https://github.com/davidfowl/rill/commit/bfff8846036f5526ff39a40273ec5fae7e1a66d9) · [Hosted runs](https://github.com/davidfowl/rill/actions/runs/52265306987) · [Span lifetimes](span-interop.md)

## Ownership and bounds

The measurements below describe the first loop-owned implementation. [The current version](ready-prefix.md) uses constant-size stack allocations. It reserves the tag space for 64 events even when a smaller poll limit is selected. The listener reserves one tag and up to 32 bytes of scratch. Only the active tag slice reaches the poller.

The [worker](../src/Rill/Scheduler.cs) and [listener](../src/Rill/Server.cs) each allocate a byte span on their own stack before entering the event loop. [Poller](../src/Rill/Poller.cs) specifies how many bytes it needs for the configured capacity. Before entering the kernel it checks that the supplied span covers that many records. After the call it decodes only the returned count. A shorter return can leave old cookies in the same storage. A wake event consumes a native record but produces no application cookie.

| Backend | Native bytes for 64 events | Layout |
|---|---:|---|
| Linux x64 epoll | 768 | 12-byte records, 64-bit cookie at byte 4 |
| Linux Arm64 epoll | 1,024 | 16-byte records, cookie at byte 8 |
| macOS 64-bit kqueue | 2,048 | 32-byte records, cast to the native event struct |
| Windows WSAPoll and Linux ring | 0 additional | Backends own their storage |

The decoded tags occupy another 512 bytes for a full batch. A listener asks for one record. The previous Linux wait reserved 1,024 bytes for 64 events each time and used [SkipLocalsInit](waitbatch.md) to avoid clearing them. Loop-owned storage removes that compiler exception. The memory stays live during callbacks, increasing the stack occupied at that point. Both versions use the stack, so this change saves no per-call managed allocation. The optional ready-first benchmark client uses one array per sender. The FIFO comparisons below never take that path.

The [readiness tests](../tests/Rill.Tests/Tests.cs) reject a buffer one byte too small, check the high bits of the cookie, and verify sentinel bytes past the supplied range and unused decoded positions. The [poll probe](../benchmarks/peers/PollBatch.cs) also checks wake filtering, unique cookies and untouched slots. Only the [io_uring mapping](../src/Rill/RingMemory.cs) still declares an unsafe method.

## Generated code and wait cost

The [local AOT symbol sizes](../benchmarks/results/wait-storage/local/wait-symbols.txt) are hexadecimal byte counts from `nm -S`. The [x64 assembly](../benchmarks/results/wait-storage/local/wait-code.txt) shows the dynamic stack adjustment replaced by a checked stride multiplication and a span length comparison. For the matched server, `Epoll.Wait` shrank from 310 to 232 bytes, `WaitNative` stayed at 423, the worker loop grew from 1,652 to 1,758 and the listener loop from 802 to 913. These four methods grew by 139 bytes overall.

The probe pins one process to one CPU, uses a zero timeout and keeps the selected sockets readable. These are medians in ns per wait at capacity 64, before → after. Each of six process pairs alternates which build runs first. The links include the other capacities and paired wins.

| Host and build | Empty | 1 ready | 8 ready | 64 ready |
|---|---:|---:|---:|---:|
| [Local 9V74 JIT](../benchmarks/results/wait-storage/local/jit/wait.md) | 98.6 → 86.6 | 164.3 → 152.9 | 553.2 → 526.9 | 4253.7 → 4320.7 |
| [Local 9V74 AOT](../benchmarks/results/wait-storage/local/wait.md) | 101.2 → 93.5 | 163.0 → 180.4 | 554.8 → 565.8 | 4782.4 → 4665.9 |
| [Hosted 9V74 AOT](../benchmarks/results/wait-storage/x64/wait.md) | 303.4 → 302.8 | 492.8 → 491.8 | 1018.7 → 1018.1 | 5758.5 → 5757.6 |
| [Hosted N2 AOT](../benchmarks/results/wait-storage/arm64/wait.md) | 238.6 → 236.6 | 321.1 → 319.2 | 626.2 → 625.5 | 3502.8 → 3492.5 |

The [local JIT](../benchmarks/results/wait-storage/local/jit/wait-code.txt) with tiering disabled shrank the wait from 317 to 236 bytes. A single ready socket took 6.9% less time in that build and 10.6% more in local AOT. All hosted AOT changes at this capacity were below 1% in magnitude.

## Paired TCP workloads

Four sender and worker pairs share four logical CPUs under Linux SCHED_BATCH. Each stack runs four fresh trials with two seconds of warm-up and four measured seconds per timed workload. Rill uses speed-optimized .NET 11 Native AOT, Server GC, worker reply reuse, hierarchical timers and ready batch completion. The baseline and candidate use identical flags and load the same compiled protocol as Tokio and C++ epoll. At saturation each verified WebSocket reply frees one of 16 positions. At 315K/s each sender waits for a full group of 16 arrivals to become due and verifies them all before refilling.

Medians from the four rounds. WebSocket CPU and scheduled p99 refer to the 315K/s offer. The last column is total process RSS at 4,096 idle sessions.

| Host | Version | HTTP Gbit/s | Redis M GET/s | Saturated k/s | Scheduled k/s | Server µs | Scheduled p99 ms | Idle MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| [Local 9V74](../benchmarks/results/wait-storage/local/summary.md) | Per wait | 109.23 | 8.09 | 414.29 | 314.99 | 3.83 | 3.788 | 4.74 |
| [Local 9V74](../benchmarks/results/wait-storage/local/summary.md) | Loop | 108.73 | 8.28 | 401.74 | 314.98 | 3.77 | 7.364 | 4.75 |
| [Hosted 9V74](../benchmarks/results/wait-storage/x64/summary.md) | Per wait | 107.08 | 3.18 | 211.96 | 216.33 | 8.35 | 1835.950 | 6.15 |
| [Hosted 9V74](../benchmarks/results/wait-storage/x64/summary.md) | Loop | 106.24 | 3.15 | 211.13 | 216.56 | 8.33 | 1795.150 | 6.13 |
| [Hosted N2](../benchmarks/results/wait-storage/arm64/summary.md) | Per wait | 96.37 | 3.23 | 250.11 | 278.57 | 5.99 | 517.050 | 5.66 |
| [Hosted N2](../benchmarks/results/wait-storage/arm64/summary.md) | Loop | 96.70 | 3.16 | 256.92 | 276.58 | 5.91 | 559.300 | 5.66 |

Keep the loop-owned span for the simpler initialization and explicit lifetime. There is no consistent end-to-end gain. Saturated WebSocket throughput fell 3.0% locally, changed by less than 0.5% on the hosted 9V74 and rose 2.7% on the N2. Scheduled p99 varied substantially and missed 500 µs in all 24 Rill runs. The local 9V74 reported one thread per core and a four-CPU quota. The hosted 9V74 exposed two cores with two hardware threads each.

## Six servers

[Hosted x64](../benchmarks/results/isolated-overlap/x64/summary.md) · [Hosted Arm64](../benchmarks/results/isolated-overlap/arm64/summary.md)

The same hosted machines then ran three rounds with two CPUs for the client and two for the server, native worker placement under SCHED_OTHER and four seconds of warm-up. These are independent runs with a globally shuffled socket order. At 315K/s the [24-position FIFO](overlap.md) refills 16 positions while eight are still outstanding. Both paced studies use a 39,375-update primer, a shared arrival schedule and 1 ns sender timer slack. Every arrival keeps its intended time. At saturation the FIFO still holds 16 positions and refills one at a time.

Each server uses the same [compiled benchmark protocol](../benchmarks/peers/matched/wire.c). The client checks the ordinary 1 MiB HTTP body on eight connections, every Redis value in pipelines of 16 GETs on 24 connections and each WebSocket sequence and running total. Of 4,096 WebSockets, four silent connections must expire and the others must make progress. Idle RSS uses a separate trial with five-minute deadlines, a verified update on each side of a 500 ms settling period and Linux smaps. These are TCP loopback measurements. Host topology and kernel work on both sides affect the results.

Medians within each host. The two CPU columns use microseconds per scheduled update through drain. The p99 clock starts at the intended arrival. The x64 guest gave each side both threads of one core. The N2 gave each side two distinct cores.

| Host | Server | HTTP Gbit/s | Redis M GET/s | Saturated k/s | Scheduled k/s | Server µs | Client µs | Scheduled p99 ms | Idle MiB |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 9V74 | Rill | 67.76 | 2.95 | 182.67 | 196.02 | 9.25 | 10.16 | 2455.200 | 6.05 |
| 9V74 | Tokio | 69.16 | 2.99 | 188.17 | 192.66 | 9.79 | 9.92 | 2502.600 | 9.72 |
| 9V74 | C++ epoll | 66.89 | 2.93 | 181.76 | 190.65 | 8.92 | 10.11 | 2526.500 | 7.23 |
| 9V74 | libuv | 67.11 | 2.96 | 183.37 | 192.48 | 9.57 | 10.17 | 2480.300 | 7.97 |
| 9V74 | Netty | 66.71 | 2.81 | 172.38 | 172.89 | 10.94 | 10.38 | 3247.000 | 106.74 |
| 9V74 | Kestrel | 35.91 | 1.98 | 109.46 | 106.83 | 18.20 | 12.93 | 7634.100 | 86.96 |
| N2 | Rill | 93.61 | 3.03 | 189.70 | 225.50 | 7.27 | 8.72 | 1567.300 | 5.49 |
| N2 | Tokio | 93.48 | 3.15 | 213.37 | 212.55 | 8.21 | 8.85 | 1903.200 | 9.18 |
| N2 | C++ epoll | 89.80 | 3.02 | 185.52 | 228.15 | 6.93 | 8.64 | 1468.800 | 6.75 |
| N2 | libuv | 96.77 | 2.92 | 190.19 | 227.93 | 7.39 | 8.57 | 1445.800 | 7.59 |
| N2 | Netty | 83.90 | 2.71 | 157.52 | 147.75 | 12.61 | 9.93 | 4432.900 | 93.91 |
| N2 | Kestrel | 38.96 | 1.61 | 97.15 | 98.17 | 19.80 | 12.12 | 8762.600 | 88.18 |

Rill had the lowest median idle RSS on both machines. It led scheduled throughput on the 9V74. C++ led on the N2. Tokio led saturation and Redis on both hosts. Rill passed 80 Gbit/s in all three N2 runs and none of the 9V74 runs. It missed 4M GETs/s and the combined WebSocket target in every run. Three repetitions on virtual machines cannot resolve small differences reliably.

Rill's scheduled server CPU split into 0.83 µs user and 8.39 µs system on the 9V74, and 0.69 and 6.58 µs on the N2. Each value is a separate median. Even the system CPU component exceeded the entire 4.5 µs target. The client used 1.98 and 1.97 CPUs of its two-CPU budget respectively. Dispatch p99 reached 2,455.0 and 1,567.1 ms while p99 after dispatch stayed at 265 and 236 µs. Measuring only the second interval hides the main source of lateness. These results do not isolate a server scheduling limit.

## Allocation checks

The [local Native AOT diagnostic](../benchmarks/results/wait-storage/local/workers) ran both the matched protocol and the managed samples with Server GC. The two worker threads reported zero managed bytes across 180 intervals with eight HTTP clients, 24 Redis clients or 4,096 WebSockets, including empty checks. All 18,432 idle snapshots were zero. Every one of 180 deliberate allocations registered. No generation count increased during the measured workload intervals. This checks managed worker allocations, excluding setup and native allocations.

The five TCP rotations each finished with independent JIT checks on the C# samples using eight connections and two workers. The full runs and nine follow-up intervals per protocol recorded zero managed worker bytes and zero GC increments. Each worker registered a 4,120-byte positive control. These runs predate the [inline array substitution](span-interop.md#fixed-storage-and-borrowed-spans). The six-server application protocol does not call the sample mask decoder.

## Repeat

Use [Matched transport comparison](../.github/workflows/receive.yml) with `runner=both`, `handshake=nettle` and `layout=scratch-both` to run both studies sequentially on each host. The paired study pins both server revisions. The six-server study uses the current checkout. The archived measurements used [bfff884](https://github.com/davidfowl/rill/commit/bfff8846036f5526ff39a40273ec5fae7e1a66d9) for both candidate builds. Each directory records the CPU layout, compiler, library versions and binary hashes. Compare servers within the same study and host.

For the separate Linux JIT and allocation probes, use `bash scripts/compare-poll-batches.sh jit 0` on an allowed CPU and `MATCH_HANDSHAKE=nettle bash scripts/compare-allocations.sh workers`. To replay the checked-in results from the repository root, run

```bash
for host in local x64 arm64; do
  dir=benchmarks/results/wait-storage/$host
  node scripts/poll-batch-report.mjs "$dir"
  node scripts/receive-report.mjs "$dir"
done
node scripts/poll-batch-report.mjs benchmarks/results/wait-storage/local/jit
node scripts/worker-snapshots-report.mjs benchmarks/results/wait-storage/local/workers
for host in x64 arm64; do
  node scripts/receive-report.mjs "benchmarks/results/isolated-overlap/$host"
done
```
