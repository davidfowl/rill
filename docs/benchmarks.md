# Reproducing the TCP benchmarks

Run from the repository root with .NET 10, Bash and Node 24. Allow TCP loopback and at least 4,200 descriptors per process for the largest memory sweep. CPU contention from unrelated work affects these measurements. Build before testing and avoid other work on the host during comparisons.

```sh
dotnet build Rill.slnx -c Release
dotnet run --project tests/Rill.Tests -c Release --no-build
RILL_API=timed node tests/interop.mjs
bash scripts/benchmark.sh
```

The script uses fresh server processes and rotates variant order. The default comparison runs eight rounds each of `session`, `protocol` and `timed`. To add the original 0.2 driver and library, pass the root of a separately built 0.2 source tree. Its lab DLL should be at `lab/bin/Release/net10.0/Rill.Lab.dll` within that directory.

```sh
ROUNDS=8 SECONDS_PER_RUN=2 WS_SECONDS=4 bash scripts/benchmark.sh ../Rill-0.2.0
```

Use `RESULTS` for a different output directory. Set `SOAK_SECONDS=60` or more to add a stateful trial per variant. The script writes CSV, Markdown and a self-contained HTML report under `artifacts/comparison` by default. If trials are already present it creates a fresh subdirectory and prints its path. Recreate the summaries with `node scripts/summarize.mjs artifacts/comparison`. The script verifies the comparison matrix, byte counts, latency ordering, memory samples and any long-run checkpoints.

## Workload design

All cases use two workers, the Balanced policy and one acceptor. Clients and servers run in separate processes using native loopback TCP, with TCP_NODELAY enabled. CPU seconds and memory refer to the server. The client validates every response. It competes for host CPU and influences measured throughput. The throughput cases warm up for about a second and run closed-loop. Setup is outside the timed interval.

| Workload | Client behavior | Measurement unit |
|---|---|---|
| HTTP/1.1 | Eight persistent clients fetch a shared, memory-resident 1 MiB object | Body goodput and latency per download |
| RESP2 | 24 clients send pipelines of 16 GETs for 64-byte values from a 1,000-key read-only cache | Throughput and CPU per GET, latency per pipeline |
| WebSocket | 1,024 upgraded sessions. Every 50 ms, 128 send masked sequence and delta updates. After timing all sessions are rechecked, including the 896 dormant ones. | Latency from scheduled group tick through reply verification, including client scheduling and ordered reads |

WebSocket load is paced at 2,560 updates/s. An observation at or beyond 50 ms counts as late. One stalled batch can affect 128 responses. The driver catches up when late. A fixed offered rate cannot establish maximum throughput.

Both current APIs use the same parser, response data and protocol state. Session returns the parser's `Reply`. Protocol applies the same result with `Consume` and `Write`. Timed adds one five-minute timeout at open and refreshes it on each completed exchange, including the WebSocket upgrade. One full RESP pipeline is normally handled in one call. This measures timer maintenance. The separate heartbeat benchmark measures expiry.

## Individual experiments

```sh
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
RILL_API=protocol dotnet "$app" bench 3 3 6 2 all Balanced
RILL_API=timed dotnet "$app" bench 1 1 60 2 ws Balanced
RILL_API=timed dotnet "$app" memory
dotnet "$app" heartbeats
dotnet "$app" timers
```

`bench` takes repetition count, saturation seconds, WebSocket seconds, worker count, workload and scheduling policy. The available workload names are `http`, `redis`, `ws` and `all`. Use `RILL_EPOLL=Level`, `Edge` or `OneShot` to change the Linux Balanced poller for experiments. Leave `RILL_RING` unset for this comparison.

The memory experiment warms a server, then forces collections at increasing connection counts up to 4,096. It verifies state before closing and samples again. It repeats three times with fresh processes. Managed heap is included in process RSS. Neither includes the kernel's socket buffers. Allocations in timed trials include control snapshots. Small values per operation may reflect instrumentation.

The heartbeat experiment uses one worker. It schedules the same initial deadline across 128 clients, then sends 100 pushes per client at 50 Hz. The driver validates every ID and sequence. Lateness is timestamped on entry to the server timer callback, before sending. It includes scheduling delay caused by earlier callbacks in the same burst. A delayed session catches up using its previous due time.

## Initial Linux comparison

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
