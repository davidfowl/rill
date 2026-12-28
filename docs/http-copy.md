# What does the HTTP source buffer cost?

[Measured source](https://github.com/davidfowl/rill/commit/c0409284c2365c6f49602ee2a8c21bdcd4a065ee) · [Hosted profiles](https://github.com/davidfowl/rill/actions/runs/52239868783) · [First offset experiment](receive.md#why-was-http-slower-in-the-paired-run)

In the [.NET 11 socket comparison](socket-calls.md#what-happens-under-traffic), Rill served 48.23 Gbit/s of HTTP bodies on an EPYC 7763 guest. C++ epoll and Tokio served 84.37 and 85.39 Gbit/s. Median server system CPU per response was 533.25 µs for Rill and 244.31 µs for Tokio. Changing how Rill bound the socket calls barely moved those numbers. The earlier [.NET 10 paired study](../benchmarks/results/receive/paired/summary.md) saw a similar gap.

## What changed

**The address of the first byte mattered on the EPYC 7763 guest.** Aligning the HTTP response raised median throughput from 48.12 to 85.48 Gbit/s. Server system CPU fell from 527.10 to 243.41 µs per response. All eight paired trials improved on both measures. Median p99 fell from 1,807 to 1,208 µs and median server RSS was 6.40 and 6.38 MiB respectively.

Median body throughput in Gbit/s, with eight runs per cell. Each machine links to its latency, memory, CPU and syscall results.

| Linux guest | Rill array | Rill aligned | C++ epoll | Tokio | Aligned trials over 80 Gbit/s |
|---|---:|---:|---:|---:|---:|
| [EPYC 7763](../benchmarks/results/http-copy/noble/summary.md) | 48.12 | 85.48 | 84.88 | 85.79 | 7/8 |
| [Xeon 8573C](../benchmarks/results/http-copy/latest/summary.md) | 69.28 | 69.30 | 69.48 | 69.23 | 0/8 |
| [Neoverse N2](../benchmarks/results/http-copy/arm64/summary.md) | 99.59 | 98.95 | 100.37 | 99.56 | 8/8 |
| [EPYC 9V74](../benchmarks/results/http-copy/local/summary.md) | 111.06 | 111.74 | 122.20 | 120.93 | 8/8 |

On the 7763, the array started 88 bytes into a page. A pinned buffer at the same offset still delivered 48.66 Gbit/s and used 527.12 µs of system CPU per response. The aligned buffer started at offset 128. The share of server CPU samples in the kernel's `_copy_from_iter` was 62.5% for the array, 62.6% for pinned offset 88 and 17.2% for the aligned slice. Tokio measured 17.9% and C++ 18.0%. In separate traces, all five sent the entire response in one call for each observed request.

Offsets 8, 16 and 32 were also fast on that guest. The profiles locate the extra work in the kernel copy path. They cannot identify the processor mechanism or establish an optimal alignment. On the 9V74, pinning at offset 88 initially improved both throughput and system CPU in seven of eight rounds. In [12 additional pairs](../benchmarks/results/http-copy/local/repeat/summary.md) it did so just four times. The median paired changes were −0.89% in rate and +3.80% in system CPU.

The [HTTP sample](../samples/Rill.Http/HttpProtocol.cs) and [matched server](../benchmarks/Rill.Benchmarks/MatchedProtocol.cs) now align the first header byte of the reusable 1 MiB reply to 64 bytes. One pinned allocation per variant and 63 spare bytes buy a stable boundary with no copy on each request. This choice applies only to the large shared response. The transport imposes no alignment requirement. The table measures the storage variants in the linked experimental build. The other three hosts saw little change from alignment and the local run still trails the native peers.

## What the experiment changes

Each server reads the same response from disk before accepting connections. The [application code](../benchmarks/peers/matched/wire.c) parses requests and selects that immutable response. A normal TCP write submits the full 84-byte header and 1 MiB body together, resuming on partial progress. The server retains the buffer until the transfer completes. No file transfer syscall or response compression participates.

The [Rill test build](../benchmarks/Rill.Benchmarks/MatchedProtocol.cs) provides six storage choices in one speed-optimized Native AOT executable with Server GC. The worker loop, parser, TCP options and write method stay fixed. The offset always refers to the start of the header.

* **Array** uses the existing byte array from `File.ReadAllBytes`. The reported offset is a startup observation. This array can move during a compacting GC.
* **64-byte alignment** allocates a pinned managed array with 63 extra bytes and reads the file directly into an aligned slice. Only the slice is transmitted.
* **Offsets 8, 16, 32 and 88** use the same pinned allocation with 4,095 bytes of padding. These four cases isolate the starting offset within a page. Compare 16 and 32 with the native peers' traced offsets. Comparing 88 with a regular array at 88 also changes the allocation method and amount of padding.
* **C++ epoll and Tokio** keep their native storage and scheduling. Their offsets come from the instrumented processes. The untraced native servers have no extra logging.

## Reading the measurements

Each machine runs eight fresh processes per source in a balanced rotation. Every source takes every position once. Every pair occurs once in each order as immediate neighbors within rounds. All servers use four workers, one per logical CPU. Each worker shares that CPU with two client threads under Linux SCHED_BATCH. The client checks every byte on all eight persistent connections after two seconds of warm-up. The four-second rate counts body bytes. Compare measurements within a host. Each median percentage change pairs results by round before aggregating.

Separate processes collect the diagnostics. The [tracer](../scripts/http-call-offsets.mjs) records the low 12 bits of the buffer address, lengths and outcomes from complete sendto records. The archive contains only aggregate counts and offsets. On hosted runners, perf samples on-CPU stacks in the server **and** client at 997 Hz for three seconds before the 0.8-second strace window. The tables show where the sampled instruction pointer landed. A kernel stack containing sendto can include TCP processing, wakeups and other work besides copying bytes. System CPU in the untraced runs is total process CPU less user CPU. The local run has syscall data and process counters only.

## Reproduce

Use the [manual workflow](../.github/workflows/http-copy.yml) or a Linux x64 or Arm64 checkout with 4 KiB pages and four available logical CPUs. Install the [matched peer dependencies](receive.md#reproduce-on-linux-x64), Nettle development headers and strace. The tracer needs permission to attach to the child server.

```sh
MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh
node tests/matched.mjs
bash scripts/http-copy-host.sh
bash scripts/compare-http-copy.sh
```

Set `FOUR_CPUS` to select the CPU list. Set `PROFILE_PERF` to an executable perf path to add stack samples where the OS permits process profiling. The driver prints its output directory and uses a fresh one on reruns. Regenerate the archived reports with

```sh
local_copy=benchmarks/results/http-copy/local
node scripts/http-copy-report.mjs "$local_copy" "$local_copy/repeat"
for host in latest noble arm64; do
  node scripts/http-copy-report.mjs "benchmarks/results/http-copy/$host"
done
```

Use `bash scripts/repeat-http-copy.sh artifacts/http-copy` to rerun the array and pinned offset 88 cases on the original host. Pass the first capture directory if the driver chose a different path. The script verifies the hashes from the first measurement before launching the repeat.

The local process started from [e25dc81](https://github.com/davidfowl/rill/commit/e25dc812fc2159ad497eec0cf0e178a96559aea8) with the experiment in the working tree. The hosted revision includes those files. Each manifest records the hashes of the protocol source, build and run scripts, fixture, wire library and executables.
