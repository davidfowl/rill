# Where Rill still needs an address

One method in the C# tree declares `unsafe`. [RingMemory.View](../src/Rill/RingMemory.cs) constructs a bounded span from the address and length returned by the Linux mapping owner. A span describes a range. It cannot create a managed reference to an arbitrary address, keep a mapping alive or prevent another thread from unmapping it. Moving this conversion into a native helper would leave the same lifetime obligation.

Only [Rill.csproj](../src/Rill/Rill.csproj) enables unsafe blocks. The [event loop now reuses a bounded span](wait-storage.md), removing the compiler requirement for unsafe blocks on the epoll wait. The remaining calls to `Unsafe.SizeOf<T>()` measure managed layout, including structs containing references. They compile in ordinary safe code. Native functions still rely on their platform ABI and trust the lengths supplied to them.

To check the boundary, build the library with `dotnet build src/Rill -c Release -p:AllowUnsafeBlocks=false`. The .NET 11 compiler reports CS0227 on `RingMemory.View`. The mapped head and tail words must stay shared with the kernel for acquire and release operations. Copying them into an array would change that behavior.

## Fixed storage and borrowed spans

On .NET 11 the projects use C# 15 by default. A field of type `InlineArray3<uint>` embeds three words in the struct. Converting it to `Span<uint>` borrows those words in place. The [io_uring setup parameters](../src/Rill/RingMemory.cs) use this for Linux's reserved array. The [layout test](../tests/Rill.Tests/BatchTests.cs) writes through the span, observes the last word at byte 36 and checks the two following fields at bytes 40 and 80 in a 120-byte struct.

The [WebSocket mask](../samples/Rill.WebSockets/WebSocketFrame.cs) uses `InlineArray4<Vector<uint>>` to view four adjacent vectors in an existing payload. On Arm64 the loop consumes 64 bytes per iteration. The previous custom `[InlineArray(4)]` struct expressed the same layout. The library type removes the wrapper. The [worker probe](../benchmarks/peers/WorkerAllocations/WorkerMeter.cs) still derives its custom inline length from the number of diagnostic regions.

An ordinary connection struct can own inline storage across callbacks. A span field requires a `ref struct`, so it cannot persist in the heap-backed slot table. The [HTTP parser](../samples/Rill.Http/HttpRequest.cs) keeps borrowed method and path slices in a `readonly ref struct`. [ConnectionContext](../src/Rill/IProtocol.cs) borrows a connection by reference for one callback. Inline storage in every connection would make each slot larger even when idle. The [poll buffer](wait-storage.md) has one owner per loop and a capacity chosen at runtime.

### Does the built-in mask change generated code?

[Hosted comparison](https://github.com/davidfowl/rill/actions/runs/52268867648) · [Decoder revision](https://github.com/davidfowl/rill/commit/a0b0612639b2d72e0f37658f8f32aca117ff05bc)

| Linux host | Full JIT before → after | Native AOT before → after |
|---|---:|---:|
| [EPYC 7763](../benchmarks/results/inline-mask/x64) | 181 → 181 bytes | 178 → 178 bytes |
| [Neoverse N2](../benchmarks/results/inline-mask/arm64) | 556 → 556 bytes | 540 → 540 bytes |

The two AOT listings and the x64 JIT listing each match their baseline exactly. The Arm64 JIT changed two immediate values in the address of a throw helper. The four loads, XORs and stores match. This is a code generation check. It establishes no throughput benefit.

Run `bash scripts/compare-inline-mask.sh` to build [bfff884](https://github.com/davidfowl/rill/commit/bfff8846036f5526ff39a40273ec5fae7e1a66d9) twice, replacing only the candidate frame source with the working file. The script captures the speed-optimized Native AOT server and the JIT echo probe with tiering off. The echo probe verifies replies. Its instrumented times are discarded. Tests also cover unaligned buffers and sentinel bytes at lengths 63–65 and 127–129.

## How long is the address valid?

| Operation | Lifetime | How the code expresses it |
|---|---|---|
| [Receive and send](../src/Rill/Native.cs) | One synchronous native call | Borrow the first byte by reference and pass the same span’s byte count. Zero length never requires indexing an empty span. Retry interrupted calls. |
| [Shared payload](../src/Rill/SharedPayload.cs) | One write per call | Advance the remaining slice by the actual byte count. The safe file handle stays open through each call. |
| [Readiness](../src/Rill/Poller.cs) | One call borrows the loop's storage | Reuse stack spans for epoll and kqueue, and a worker-owned array for WSAPoll. Read only returned records. The Linux cookie is unaligned in the 12-byte x64 layout. Arm64 uses 16 bytes. |
| [Connection lookup](../src/Rill/Connections.cs) | One worker turn | Return an empty span for stale events or a one-slot slice after checking the generation. This preserves the single lookup. |
| [io_uring](../src/Rill/UringPoll.cs) | Until the driver stops and releases its mappings | Bound each view to the mapped bytes. Read and publish the actual head and tail words with acquire and release semantics. A new borrow after disposal fails. Existing borrows must finish before disposal. |
| [RIO probe](../benchmarks/Rill.Benchmarks/WindowsRioLab.cs) | Through asynchronous completion | Bind the extension table to typed delegates once. Pin the page, range and OVERLAPPED independently. On an outstanding failed request the isolated process retains them until exit. |
| [Arrival probe](../benchmarks/Rill.Benchmarks/ArrivalRecords.cs) | Until the final reply is checked | Read a naturally aligned sequence through the mapped accessor after verification. A fence keeps the timestamp read after the sequence check. Only then may the client reuse the socket. |

The RIO and arrival probes are diagnostics. Their setup and instrumentation differ from their earlier versions. Windows defaults to WSAPoll and also offers [IOCP](completions.md) and experimental [RIO](windows-rio.md). The HTTP fixture’s extra pin handle exists only while calculating alignment at startup. Its permanently pinned array preserves the chosen offset.

[Linux ring tests](../tests/Rill.Tests/BatchTests.cs) exercise a live wake, short receives from zero through 18 bytes and ownership after disposal. The synthetic checks also cover wrap, out-of-range offsets, and updates through the original reference. The [Windows run](https://github.com/davidfowl/rill/actions/runs/52260360093/job/161612445888) checked 4,096 echo exchanges and 8,192 completions.

## What the generated code costs

The [Linux x64 JIT probe](../benchmarks/results/span-interop/local/summary.md) compiled the managed Write wrapper to 74 bytes with spans and 125 bytes with explicit pointers. The new listing has one call site for send and a backward retry branch. The pointer version kept a pinned local and a second call site for the retry. The interop stub still has to keep the reference stable during the native call.

Across eight alternating pairs the verified exchange median went from 3.81 to 3.47 µs, with each version winning four pairs. All 64 measured intervals recorded zero managed bytes on the caller. These single-threaded timings cover both endpoints.

[Hosted Xeon 6973P-C](../benchmarks/results/span-interop/x64/summary.md) · [Hosted Neoverse V3](../benchmarks/results/span-interop/arm64/summary.md) · [Workflow run](https://github.com/davidfowl/rill/actions/runs/52259733263)

Native AOT made a different tradeoff. The following sizes in bytes come from the symbols in the linked binaries. In this revision the epoll wait still had extra checks for the stack allocation and event slices. The x64 listing probes the stack without zeroing the full batch.

| Symbol | Xeon pointer | Xeon span | V3 pointer | V3 span |
|---|---:|---:|---:|---:|
| Native.Write | 179 | 159 | 220 | 204 |
| send stub | 256 | 273 | 316 | 324 |
| Epoll.Wait | 244 | 310 | 328 | 420 |
| Epoll.WaitNative | 475 | 423 | 540 | 476 |

## Whole servers

The [pointer revision](https://github.com/davidfowl/rill/commit/2f97073cd6f8190096075e3c3e3565e3fc821874) and [span revision](https://github.com/davidfowl/rill/commit/6962618410d2b26e16087746eb3775ddc1f2d7cc) ran in four alternating pairs per workload per machine. These 128 trials include the validation and slot changes as well as the native signatures. The same client drove both servers. Later diagnostic changes to Windows RIO and arrival timestamps are outside these measurements.

Both builds used .NET 11 Native AOT optimized for speed, Server GC, ready batch completion, reply reuse, the hierarchical wheel and the same compiled application protocol. Each trial warmed up for two seconds and measured four seconds on Linux loopback. Compare medians within a machine. HTTP verifies each byte of an ordinary 1 MiB write. Redis verifies every GET in a pipeline of 16. The WebSocket columns count verified replies by cutoff at 315K/s with a 39,375-update primer. Scheduled p99 measures intended arrival through verification. All 4,092 active sessions progressed and four idle deadlines fired.

| Host | Server | HTTP Gbit/s | Redis M GET/s | WS k/s | Server µs/update | Scheduled p99 µs |
|---|---|---:|---:|---:|---:|---:|
| Xeon | Pointer | 84.37 | 7.122 | 314.988 | 3.31 | 298 |
| Xeon | Span | 83.59 | 7.073 | 314.988 | 3.23 | 201 |
| V3 | Pointer | 138.90 | 8.997 | 314.988 | 3.16 | 170 |
| V3 | Span | 139.42 | 9.031 | 314.988 | 3.19 | 172 |

Four workers each shared a logical CPU with the corresponding client under SCHED_BATCH. All eight span trials cleared the combined WebSocket goal here. The HTTP and Redis medians changed by less than 1% on each host. Xeon HTTP server CPU increased in all four pairs. The separate JIT controls using the C# samples recorded zero bytes on both workers for each workload and 4,120 bytes for each deliberate allocation.

**The separate CPU configuration still missed all eight WebSocket trials.** With two server CPUs and two client CPUs under SCHED_OTHER, the Xeon span server verified 272.23K/s at 6.15 µs per update. The V3 span server verified 314.99K/s at 4.65 µs and 3,491 µs scheduled p99. CPU placement and sender wakeups still matter. These comparisons establish no ranking against other stacks or idle memory result.

## Repeat

Use a full checkout with the pointer revision available. The [manual workflow](../.github/workflows/event-order.yml) has a `span-interop` option with Linux dependencies and shared fixtures. After its build step run the following commands from the repository root. Each script prints the output directory if a previous run exists.

```bash
bash scripts/compare-event-order.sh span-interop
node scripts/event-order-report.mjs artifacts/span-interop
bash scripts/compare-span-calls.sh
node scripts/span-calls-report.mjs artifacts/span-calls
```
