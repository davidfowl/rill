# Comparing runtime implementations

For a [shared application protocol on all six transports](../../docs/receive.md), install the prerequisites below including JDK 21 and libuv development headers. Add the [C++ prerequisites](../../docs/native.md) and use the following commands on Linux x64 or Arm64. The shared layout lets the runtimes distribute work within the same CPU mask.

```sh
MATCH_SHARED=1 bash scripts/build-matched.sh
node tests/matched.mjs --shared
LAYOUT=shared bash scripts/receive-lab.sh
```

For separate client and server CPU masks, use `LAYOUT=isolated`. The [handshake memory study](../../docs/handshake.md) uses `MATCH_HANDSHAKE=nettle` when building the shared protocol. Install `nettle-dev` first. The default remains OpenSSL. The [build script](../../scripts/build-event-peers.sh) selects the pinned Netty native epoll jar for the machine architecture.

The earlier [three-server comparison](../../docs/matched.md) covers Rill, Tokio and C++ epoll. The independent implementations below are whole-server comparisons.

These are optional Linux x64 benchmark servers for a trusted loopback client. They implement only the messages sent by [Rill.Benchmarks](../Rill.Benchmarks/Program.cs). Use them locally. The library and the normal test suite have no Rust, Java or libuv dependencies.

See [native comparisons](../../docs/native.md) for the C++ epoll peer, Tokio idle deadlines and the optional Rill Native AOT host.

## Reproduce

Use the .NET 11 SDK, Node 24, Rust with Cargo, JDK 21, a C compiler, libuv and OpenSSL development headers, pkg-config, curl and Bash. Allow at least 4,200 file descriptors per process. The build downloads the Cargo dependencies in the lockfile and verifies the pinned Netty jars from Maven Central. All benchmark binaries and fixtures live under the ignored artifacts directory or build output directories.

```sh
bash scripts/build-peers.sh
SOAK_SECONDS=60 RUN_QUANTUM=1 bash scripts/compare-runtimes.sh
```

The script writes raw data, median tables and a standalone interactive report under `artifacts/runtimes`. If the directory already has trial data, it prints a new subdirectory. The default is three rounds. Use `ROUNDS`, `WORKERS`, `WARM_SECONDS`, `SECONDS_PER_RUN`, `WS_SECONDS` and `RESULTS` to override the defaults. Omit `SOAK_SECONDS` to skip the extra minute per server. Each case starts a new process. The runtime order rotates by two positions per round. Use five rounds for every runtime to occupy every position. The matrix runs sequentially and fails on any response mismatch or missing trial.

The test host used Rust 1.90, Tokio 1.48.0, OpenJDK 21.0.13, Netty 4.1.127.Final, libuv 1.51.0 and .NET 10.0.16. To use an existing libuv source tree with a static archive, set `UV_SOURCE` to the directory containing `include/` and `libuv.a`. Set `ECJ_JAR` to an Eclipse Java compiler jar to use that compiler instead of javac. We used ECJ 3.42.0.

## GC controls

The benchmark launcher sets `DOTNET_gcServer` on Rill and Kestrel children and checks `GCSettings.IsServerGC` inside each child. Server GC is the default. It requires at least two processors visible to .NET. The parent load generator retains the same GC settings in both runs. Run the following from the repository root for a workstation control followed by a .NET-only rerun.

```sh
RILL_GC=workstation RESULTS=artifacts/control SOAK_SECONDS=60 bash scripts/compare-runtimes.sh
RILL_GC=server PRIOR_NATIVE=artifacts/control RESULTS=artifacts/server-gc SOAK_SECONDS=60 RUN_QUANTUM=1 bash scripts/compare-runtimes.sh
```

`PRIOR_NATIVE` imports the earlier Tokio, Netty and libuv measurements and labels them in the report. Use the same host, worker count, trial count, durations and fixtures. The rerun alternates which .NET server runs first. Omit this option to collect every runtime again. `RUN_QUANTUM=1` adds a separate paired experiment with two Rill workers. The GC modes are measured in separate groups of trials, so changes in host load may affect comparisons.

## What runs

| Server | Path under test |
|---|---|
| Rill | [Sample protocols](../../samples/README.md), Balanced, level-triggered epoll, inline state and no idle timer |
| [Tokio](tokio/src/main.rs) | Release Rust build, multithreaded Tokio runtime, one asynchronous task per stream and write_all |
| [Netty](netty/NettyPeer.java) | Native epoll transport, one acceptor, pooled direct output buffers and a ByteToMessageDecoder per stream |
| [libuv](libuv/peer.c) | C implementation, one POSIX acceptor dispatching round robin to uv_tcp_t handles on independent loops, uv_try_write with uv_write on partial sends |
| [Kestrel](Kestrel/Program.cs) | Kestrel socket transport, ConnectionHandler and System.IO.Pipelines, with the same C# parsers as Rill |

Kestrel's worker parameter controls socket I/O queues. The .NET thread pool also executes application work. Java and .NET use additional JIT and GC threads. Worker counts are configuration inputs. Compare total CPU across every thread in a server process. The server CPU time and memory readings come from the same [parent-side sampler](../Rill.Benchmarks/RuntimePeer.cs). Linux process CPU accounting is coarse for lightly loaded short runs.

The native clients verify all bytes in the same 1 MiB HTTP object and each 16-command RESP2 pipeline. The .NET driver exports the response bytes and a table of 1,000 encoded records. All servers parse the requests, look up the supplied keys and assemble the replies. All WebSocket servers compute the accept key, unmask each binary frame, validate the sequence, accumulate signed deltas and answer close frames. Clients recheck all 1,024 sessions after timing, including 896 dormant connections. See [workload design](../../docs/benchmarks.md).

Idle memory is a separate experiment with 1, 1,024 and 4,096 open WebSockets. The client checks the state of every connection before and after measurement. It allows 500 ms to settle at each step. Process RSS includes runtime costs, application data, JIT activity and retained buffers. The client does not force collections or issue a control-plane RPC to the server. This differs from the managed-heap sweep in the Rill-only report.

These are measurements of these specific servers. The protocol subsets, buffering strategies, memory allocators and runtime behavior differ. This experiment cannot attribute a throughput difference entirely to scheduling. There is no external data store, TLS, general HTTP server middleware, remote network or multi-host load generator. The client shares the host CPU quota and validates every reply.
