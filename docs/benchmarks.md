# Reproducing the TCP benchmarks

The [receive storage study](receive-storage.md) gives clients and servers separate CPU pairs, checks client headroom and measures whether a worker can avoid transferring its buffer on a complete read.

The [Linux scheduling experiment](wake-policy.md) varies the sender and server scheduling policies independently, then changes only Rill’s network workers. It checks TCP progress, CPU costs and context switches across WebSockets, HTTP and Redis.

The [private epoll experiment](edge-prefix.md) compares four choices of trigger, queue and TCP drain policy with Tokio and C++. It records how much work was still waiting to be sent at the cutoff, both processes' CPU profiles and separate worker and GC counters.

The [Linux receive submission experiment](ring-submit.md) compares immediate and batched io_uring with epoll, Tokio and C++ using the same application protocol. A separate local trial checks CPU time slices on the client and server.

The [WebSocket reply experiment](reply-stamps.md) measures dispatch, parser, kernel receive and verification times. It includes separate uninstrumented trials and a blinded repeatability check.

Start with the [six-server comparison on x64 and Arm64](comparison.md), the [WebSocket rate sweep](rates.md) and [worker allocation measurements](footprint.md#native-aot-at-the-transport-connection-counts).

The [matched Linux trials](matched.md) use one shared protocol library to isolate transport, scheduling and timer costs. The earlier studies on this page compare complete applications.

See [heap and wheel trials](deadlines.md), [stress profiles and stack counts](load.md), [Tokio, C++ and Windows RIO](native.md) and the [zero-copy proposal](zero-copy.md).

Start with the [Rill 0.5 and Tokio investigation](profiling.md) for mixed traffic, shared responses and syscall profiles. This page keeps the earlier worker, protocol, memory and five-runtime studies. The [measurement archive](../benchmarks/results/README.md) includes the original trials.

Run from the repository root with .NET 11, Bash and Node 24. Allow TCP loopback and at least 4,200 descriptors per process for the largest memory sweep. CPU contention from unrelated work affects these measurements. Build before testing and avoid other work on the host during comparisons.

```sh
dotnet build Rill.slnx -c Release
dotnet run --project tests/Rill.Tests -c Release --no-build
RILL_API=inline-timed node tests/interop.mjs
RUN_QUANTUM=1 SOAK_SECONDS=60 bash scripts/compare-inline.sh
```

The current comparison runs four rounds with fresh processes in rotating order. The script produces `artifacts/inline/report.html`, summary tables and CSVs. The interactive report can hold the scheduling policy fixed while changing the protocol, or hold the protocol fixed while varying scheduling. Set `ROUNDS`, `SECONDS_PER_RUN`, `WS_SECONDS` or `RESULTS` to override defaults. Omit `SOAK_SECONDS` to skip the longer inline trial.

The launcher requests Server GC on .NET server children and checks their actual GC mode. This leaves the client process unchanged. Set `RILL_GC=workstation` to reproduce the earlier scheduling study, including when passing the root of a separately built 0.3 tree. That older launcher inherits the host GC default. For the standalone in-process heartbeat and dispatch tools, set `DOTNET_gcServer=1` before process start to select Server GC.

For a comparison with Tokio, Netty, libuv and Kestrel, see the [optional runtime benchmarks](../benchmarks/peers/README.md). Those measurements use the same client with an external CPU and RSS sampler for all five servers.

## Runtime comparison

We ran each server with two workers or, for Kestrel, two socket I/O queues. The client and server shared a four-core CPU quota on Linux x64. Trials used fresh server processes, three seconds of warm-up and either three seconds of saturation or six seconds of paced WebSocket traffic. Each cell is the median of three trials. The memory column is a separate sweep with no forced collection. All servers used the same client and response data. Rill and Kestrel used Server GC in a rerun after the initial five-runtime comparison. The other three rows come from the initial run.

| Server | HTTP Gbit/s | CPU µs/download | M GET/s | CPU µs/GET | Pipeline p99 ms | WS p99 ms | RSS at 4,096 idle WS, MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill 0.4, Balanced | 50.50 | 331.54 | 3.49 | 0.512 | 0.338 | 4.949 | 43.03 |
| Tokio 1.48 | 70.17 | 236.63 | 3.11 | 0.595 | 0.320 | 6.796 | 7.15 |
| Netty 4.1.127 | 65.24 | 258.75 | 2.80 | 0.699 | 0.360 | 4.641 | 124.32 |
| libuv 1.51 | 67.53 | 244.53 | 3.32 | 0.552 | 0.343 | 13.826 | 8.27 |
| Kestrel 10.0.16 | 39.70 | 522.39 | 1.82 | 1.409 | 0.873 | 14.403 | 82.21 |

The cache ranges for Rill (3.24–3.53 million GET/s), libuv (2.71–3.41) and Tokio (2.05–3.32) overlap. Rill had three cache pipelines at or above 50 ms. Throughput alone hides those stalls. Rill's median RSS growth between one and 4,096 idle clients was 6.45 MiB. The corresponding growth was 5.50 for Tokio, 4.74 for libuv, 55.10 for Netty and 27.75 for Kestrel. Growth includes runtime warm-up and buffer retention.

The workstation GC control measured 49.30 Gbit/s and 3.24 million GET/s on Rill, and 34.14 Gbit/s and 1.68 million GET/s on Kestrel. Idle RSS at 4,096 clients was 42.75 MiB and 82.51 MiB respectively. The two groups ran at different times. These comparisons cannot establish how much of the difference came from the GC mode.

Kestrel uses a custom `ConnectionHandler` over its socket transport with the same C# parsers as Rill. The other three servers use native implementations of the restricted wire formats. These measurements include thread scheduling, parsing, buffering, runtime services and network I/O. They do not isolate a scheduler or measure a full ASP.NET Core service. See the [server implementations and methodology](../benchmarks/peers/README.md).

### Longer WebSocket trials

Each server handled 153,600 scheduled updates over one minute. After timing, the client verified the sequence and accumulated value on every session. Rill and Kestrel used Server GC and Rill had no idle deadline. The other three rows come from the original comparison.

| Server | CPU seconds | p99 ms | p99.9 ms | Maximum ms | Updates ≥50 ms |
|---|---:|---:|---:|---:|---:|
| Rill | 1.15 | 4.496 | 10.388 | 13.256 | 0 |
| Tokio | 1.41 | 8.241 | 27.341 | 31.174 | 0 |
| Netty | 1.87 | 7.197 | 50.514 | 57.724 | 186 |
| libuv | 1.39 | 12.029 | 32.336 | 47.734 | 0 |
| Kestrel | 3.13 | 8.732 | 26.236 | 32.928 | 0 |

The workstation control for Rill had 34 late updates and 7.332 ms p99. Kestrel had zero and 7.992 ms p99. All short WebSocket runs met the deadline. A single trial per implementation and GC mode is insufficient to rank rare stalls. If a latency objective matters, record multiple longer trials at the expected burst size.

### How much does the byte budget matter?

The large HTTP gap motivated a separate experiment. We alternated the order of two configurations across four pairs of fresh processes. Each used two Balanced workers, eight clients and three seconds each of warm-up and measurement. The same 1 MiB downloads were checked in both configurations. The first experiment used workstation GC.

| Quantum | Low-depth turn budget | Turns/download | Gbit/s (range) | CPU µs/download | p99 ms | Slowest / fastest client |
|---|---:|---:|---:|---:|---:|---:|
| 64 KiB | 256 KiB | 5 | 49.29 (45.18–50.84) | 339.14 | 3.330 | 94.6% |
| 512 KiB | 2 MiB | 1 | 67.31 (63.88–70.07) | 245.40 | 3.238 | 87.8% |

The request and response headers push the exchange just over 1 MiB. The smaller budget needs one final turn to finish it. Neither configuration encountered a blocked send. A larger budget improved goodput by 37% and reduced CPU per download by 28%. The slowest client's completed request count fell relative to the fastest. That ratio also reflects client scheduling. This test supports trying a larger quantum on a dedicated bulk listener. Mixed traffic needs its own fairness and tail-latency measurements. The default remains 64 KiB.

We repeated the four pairs with Server GC. Goodput rose from 48.66 to 68.08 Gbit/s, CPU per download fell from 344.22 to 245.62 µs, and median p99 went from 3.060 to 2.812 ms. The slowest-to-fastest client ratio went from 95.3% to 85.1%. This second experiment also took five turns versus one per completed download. Neither configuration encountered a blocked send.

## Workload design

The Rill control uses two workers, the Balanced policy and one acceptor. Clients and servers run in separate processes using native loopback TCP, with TCP_NODELAY enabled. CPU seconds and memory refer to the server. The client validates every response. It competes for host CPU and influences measured throughput. The throughput cases in the Rill-only comparison warm up for about a second and run closed-loop. Setup is outside the timed interval.

| Workload | Client behavior | Measurement unit |
|---|---|---|
| HTTP/1.1 | Eight persistent clients fetch a shared, memory-resident 1 MiB object | Body goodput and latency per download |
| RESP2 | 24 clients send pipelines of 16 GETs for 64-byte values from a 1,000-key read-only cache | Throughput and CPU per GET, latency per pipeline |
| WebSocket | 1,024 upgraded sessions. Every 50 ms, 128 send masked sequence and delta updates. After timing all sessions are rechecked, including the 896 dormant ones. | Latency from scheduled group tick through reply verification, including client scheduling and ordered reads |

WebSocket load is paced at 2,560 updates/s. An observation at or beyond 50 ms counts as late. One stalled batch can affect 128 responses. The driver catches up when late. A fixed offered rate cannot establish maximum throughput.

The Rill paths use the same parsers and response data. Session returns the parser's `Reply`. Protocol and inline apply the same result with `Consume` and `Write`. Inline stores state directly in the slot. The direct cache variant bypasses the intermediate `Reply` while using the same parser. Timed variants add one five-minute timeout at open and refresh it on each completed exchange, including the WebSocket upgrade. One full RESP pipeline is normally handled in one call. This measures timer maintenance. The separate heartbeat benchmark measures expiry.

## Individual experiments

```sh
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
RILL_API=inline dotnet "$app" bench 3 3 6 2 all Balanced
RILL_API=inline-timed dotnet "$app" bench 1 1 60 2 ws Balanced
RILL_API=inline-timed dotnet "$app" memory
dotnet "$app" dispatch
dotnet "$app" quantum
dotnet "$app" heartbeats
dotnet "$app" timers
```

`bench` takes repetition count, saturation seconds, WebSocket seconds, worker count, workload and scheduling policy. The available workload names are `http`, `redis`, `ws` and `all`. Use `RILL_EPOLL=Level`, `Edge` or `OneShot` to change the Linux Balanced poller for experiments. Leave `RILL_RING` unset for this comparison.

The memory experiment warms a server, then forces collections at increasing connection counts up to 4,096. It verifies state before closing and samples again. It repeats three times with fresh processes. Managed heap is included in process RSS. Neither includes the kernel's socket buffers. Allocations in timed trials include control snapshots. Small values per operation may reflect instrumentation.

The heartbeat experiment uses one worker. It schedules the same initial deadline across 128 clients, then sends 100 pushes per client at 50 Hz. The driver validates every ID and sequence. Lateness is timestamped on entry to the server timer callback, before sending. It includes scheduling delay caused by earlier callbacks in the same burst. A delayed session catches up using its previous due time.

## Scheduling and protocol costs in 0.4

On a shared Linux x64 host with a four-core quota we ran 124 network trials with workstation GC before changing the launcher default. Each cell below is the median of four trials with the inline protocol and no idle deadline. HTTP and cache trials ran for two measured seconds. Each WebSocket trial ran for three seconds. The clients shared the server's CPU quota.

| Policy and workers | HTTP Gbit/s | HTTP p99 ms | M GET/s | CPU µs/GET | Pipeline p99 ms | WS CPU µs/update | WS p99 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| Balanced ×1 | 23.86 | 7.300 | 1.59 | 0.636 | 0.538 | 11.235 | 5.681 |
| Balanced ×2 | 46.63 | 4.442 | 3.35 | 0.541 | 0.334 | 18.960 | 8.437 |
| Balanced ×4 | 68.05 | 8.459 | 3.33 | 0.636 | 0.625 | 18.160 | 12.340 |
| Rearm ×2 | 48.03 | 3.594 | 3.03 | 0.609 | 0.633 | 13.376 | 5.707 |
| Steal ×2 | 43.63 | 4.223 | 2.98 | 0.634 | 0.554 | 20.646 | 7.792 |

Four workers increased bulk goodput at a cost in tail latency. For the cache, two Balanced workers achieved similar throughput to four with less CPU per operation. A single worker served the fixed WebSocket rate at the lowest measured CPU cost. All short WebSocket trials met the 50 ms target. A separate 60-second inline trial with two workers and idle timers on every connection verified all 153,600 updates and every dormant session. It used 1.71 server CPU seconds, peaked at 48.72 MiB RSS and recorded 8.598 ms p99, 61.291 ms maximum and 80 late responses. A single delayed group can generate many misses.

Stealing was more expensive than Balanced in these evenly assigned saturation tests. It also changes the poll mode and the budget policy. A skewed test verifies that work can migrate between workers. It does not measure throughput under sustained skew. For production tuning, vary the number of active connections, request cost distribution and offered load while measuring the application's own latency target.

### How much does callback dispatch cost?

With two Balanced workers, the object protocol measured 48.86 Gbit/s and 3.27 million GET/s. Inline measured 46.63 Gbit/s and 3.35 million GET/s. The original 0.3 object server reached 49.09 Gbit/s and 3.13 million GET/s. Observed ranges overlap. Skipping the cache benchmark's intermediate `Reply` measured 3.27 million GET/s. There is no clear end-to-end win from removing that value.

The [dispatch experiment](../benchmarks/Rill.Benchmarks/DispatchLab.cs) cycles through 64 warmed connection slots without sockets. It runs four warm-up passes and twelve measured passes in rotating order. A minimal echo exchange with equally sized slots took 9.79 ns with object callbacks and 3.66 ns inline. The cache parser and encoder took 230.21 ns per 16-GET exchange with object callbacks, 93.84 ns inline and 91.75 ns direct. No allocations were recorded on the measuring thread during any measured pass. These times include the benchmark loop and connection bookkeeping. They cannot be subtracted directly from TCP latency.

To inspect the worker code, set `DOTNET_JitDisasm='*Shard*:Service'` and `DOTNET_JitStdOutFile=service.txt` when running the Redis case. Use different output files for each variant. With tiering disabled, x64 code for inline called the parser directly. Under normal tiering the optimized object path contained guarded calls with interface fallbacks. The inline worker contained no interface callback calls. Code size and inlining depend on the runtime and profile.

### Memory and deadlines

At 4,096 idle WebSockets, median managed heap growth per connection in three fresh processes fell from 161.9 bytes for the object protocol to 137.5 inline. With one deadline it fell from 213.8 to 189.5 bytes. RSS growth was 7.47 versus 7.39 MiB without timers and 7.80 versus 7.95 MiB with timers. Timer capacity persists after the connections close. Inline state saves a managed object per connection in these handlers. Large state structs can increase slot size and cache pressure.

The inline heartbeat protocol verified 38,400 pushes across three runs. The p99 callback lateness values were 14.080, 5.208 and 8.764 ms. None missed a full 20 ms period in these runs.

The inline memory sweep repeated with Server GC measured 137.5 managed bytes per connection without deadlines and 189.5 with deadlines. These figures measure heap growth after collection. Total RSS for the separate external 4,096-client sweep is reported above.

## Historical 0.2 and 0.3 Linux comparison

To repeat the older matrix, run `bash scripts/benchmark.sh` in the 0.3 tree. It uses eight rounds of `session`, `protocol` and `timed`. Pass a separately built 0.2 source tree to include that baseline.

```sh
ROUNDS=8 SECONDS_PER_RUN=2 WS_SECONDS=4 bash scripts/benchmark.sh ../Rill-0.2.0
```

This script writes its data to `artifacts/comparison`. Recreate the summaries with `node scripts/summarize.mjs artifacts/comparison`.

These are results from a shared Linux x64 host with a four-core quota, kernel 6.18.64, .NET SDK 10.0.405 and Node 24.22.3. They describe this loopback experiment. They are unsuitable for sizing a production service.

We compared the original 0.2 release, the current session path and two configurations of the protocol path. Each variant ran in each position twice across eight rounds. We added the last three rounds after observing considerable variation in the first five. Each HTTP and cache trial ran for two measured seconds after warm-up. Each WebSocket trial ran for four seconds. The table reports medians across trials. The last column sums all misses over 81,920 scheduled responses per variant.

| Variant | HTTP Gbit/s | CPU µs/download | M GET/s | CPU µs/GET | WebSocket p99 ms | ≥50 ms |
|---|---:|---:|---:|---:|---:|---:|
| 0.2 session | 45.41 | 368.8 | 3.17 | 0.583 | 9.27 | 128 |
| 0.3 session | 46.03 | 364.2 | 3.17 | 0.578 | 11.33 | 247 |
| Protocol | 44.78 | 373.8 | 2.97 | 0.618 | 9.14 | 0 |
| Protocol with idle deadline | 42.52 | 391.7 | 3.04 | 0.608 | 6.39 | 126 |

**Request/response.** The existing session interface remains a good choice for fixed request/response handlers. The new callback API bought scheduling control at a measurable cost in the median cache trial. The 0.2 cache range was 2.50–3.34 million GET/s and the protocol range was 2.44–3.35 million GET/s. The timed variant's slightly higher median than the untimed protocol run does not demonstrate a timer speedup. HTTP varied considerably too, including an 18.37 Gbit/s protocol trial retained in the results.

**Stateful traffic.** All variants sustained the paced load. A separate 60-second trial each for 0.2 and the timed protocol verified 153,600 responses and preserved all 1,024 sessions. The timed run recorded 2.32 server CPU seconds, 10.662 ms p99 and no deadline misses. The 0.2 run recorded 1.91 CPU seconds, 10.924 ms p99 and 359 misses. One run each provides limited evidence about rare stalls.

**Idle memory.** At 4,096 idle WebSockets the median retained managed growth per connection was 160.4 bytes on 0.2, 161.9 bytes on both current paths without deadlines and 213.8 bytes with a live deadline. The connection slot itself remained 64 bytes. The timer heap retains capacity. Managed growth after closing all connections was 218 KiB in the timed case.

**Simultaneous deadlines.** Across three trials the client verified 38,400 pushes. Median callback lateness across the three trial medians was 559 µs. Per-trial p99 values were 3.855, 9.472 and 4.740 ms. In one run 38 callbacks were late by at least a whole 20 ms period. The runtime offers no hard real-time guarantee.
