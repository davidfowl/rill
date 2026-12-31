# Rill

**Rill is an experimental TCP runtime for .NET 11.** Build a server by writing a protocol and choosing how its connections share a fixed set of worker threads. Rill handles nonblocking socket I/O, buffering and timers on Linux, macOS and Windows.

[Try it](#try-it) · [Protocol API](docs/protocol.md) · [Architecture](docs/architecture.md) · [Benchmarks](#benchmarks) · [Memory](#memory) · [TLA+ model](model/README.md)

## Why build Rill?

A cache can answer a pipeline of requests in one write. A file server benefits from sending large chunks at once. A real-time service needs a quiet connection to wake up on time even when its neighbor is downloading a megabyte.

Rill lets you choose how long a busy connection keeps a worker. During a **turn**, one worker has exclusive access to the connection and its state. The default scheduler limits how many bytes and frames a connection can process per turn. The `Quantum` setting controls the byte budget. Your protocol can yield earlier, pause reads or set a deadline for the next callback.

[![Rill architecture showing native readiness, a worker queue and connection state](docs/architecture.svg)](docs/architecture.md)

- **Native I/O.** P/Invoke sockets, a dedicated acceptor and a fixed set of event loops. The library has no external package dependencies and uses no managed socket layer.
- **One owner at a time.** Nonblocking I/O, synchronous callbacks and optional work stealing between turns. A callback that blocks occupies a worker.
- **Backpressure.** Set connection, input and response limits. Each connection has one pending write. Short sends retain their place and suppress further reads until the write drains.
- **[Timers](docs/protocol.md#timers-and-cancellation).** Schedule a callback on a chosen worker or give a connection a deadline. Connection timers run in the same serialized turns as reads and writes. Closing the connection cancels its deadlines.

[Follow a connection through the scheduler](docs/architecture.md), [sample individual workers](docs/architecture.md#inspect-a-running-server) or [inspect the worker loop](src/Rill/Scheduler.cs).

## Try it

From the repository root, use the .NET 11 SDK to build and run the [line echo sample](samples/Rill.Echo/Program.cs).

```sh
dotnet build Rill.slnx -c Release
dotnet run --project samples/Rill.Echo -c Release --no-build
```

Connect with `nc 127.0.0.1 8080`. The server greets the client, echoes complete lines and closes idle connections after 30 seconds. Press Enter in the server terminal to stop.

### Network samples

Each [server below](samples/README.md) accepts a port, scheduling policy and worker count. The HTTP, Redis and WebSocket benchmarks use the same protocol structs as their samples.

| Sample | Try it | What it exercises |
|---|---|---|
| [Streaming RESP](samples/Rill.Bulk/BulkProtocol.cs) | `dotnet run --project samples/Rill.Bulk -c Release` | A three-state parser, split delimiters and a 1 MiB payload through a 256-byte input buffer |
| [HTTP/1.1](samples/Rill.Http/HttpProtocol.cs) | `dotnet run --project samples/Rill.Http -c Release` | A 1 MiB response, short writes and keep-alive |
| [Redis GET](samples/Rill.Redis/RedisProtocol.cs) | `dotnet run --project samples/Rill.Redis -c Release` | Incremental RESP parsing and pipelined replies |
| [WebSocket](samples/Rill.WebSockets/WebSocketProtocol.cs) | `dotnet run --project samples/Rill.WebSockets -c Release` | Stateful updates, streaming echo, fragmentation and idle timers |
| [WebSocket chat](samples/Rill.WebSockets.Async/Program.cs) | `dotnet run --project samples/Rill.WebSockets.Async -c Release` | An ordinary async app on .NET's `WebSocket` type, running on the thread pool |

Type `stats` in any of the first four server terminals to [inspect each worker](samples/README.md#inspect-a-running-sample) while requests are in flight.

## A connection protocol

Implement `IProtocol<TState>` with static callbacks. Each connection gets its own state struct. This example replies with `ok` for each complete line and closes the connection after 100 lines or 30 seconds without a complete line.

```csharp
using Rill;

using var server = new Server<LineProtocol, LineState>(new Options
{
    Port = 8080, Workers = 2, Policy = Scheduling.Balanced,
    Quantum = 64 * 1024, MaxInputBytes = 4096
});
Console.ReadLine();

struct LineState { public int Lines; }

readonly struct LineProtocol : IProtocol<LineState>
{
    const int Idle = 1;
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    static readonly byte[] Ok = "ok\n"u8.ToArray();

    public static void OnOpen(ref ConnectionContext c, ref LineState state) =>
        c.ScheduleAfter(Timeout, Idle);

    public static void OnRead(ref ConnectionContext c, ref LineState state, ReadOnlySpan<byte> input)
    {
        int end = input.IndexOf((byte)'\n');
        if (end < 0) return;
        c.Consume(end + 1);
        c.Write(Ok);
        if (++state.Lines == 100) c.Close();
        else c.ScheduleAfter(Timeout, Idle);
    }

    public static void OnTimer(ref ConnectionContext c, ref LineState state, int timerId) => c.Abort();
}
```

The runtime owns the input span. Keep outgoing memory unchanged through `OnWritable` or `OnClose`. Use `WriteShared` for an immutable snapshot reused across many writes. Create it off the event loop and dispose it after all borrowers finish.

The [protocol contract](docs/protocol.md) covers pause, resume, yield, close, abort, timer replacement and [borrowing the native handle](docs/protocol.md#native-socket-access).

### Prefer async and await?

[Rill.Async](src/Rill.Async/README.md) runs one `async` method per connection on top of the same protocol callbacks. Its [sample](samples/Rill.Async/Program.cs) is the line echo server as a single loop. Callbacks stay [leaner](src/Rill.Async/README.md#why-the-layer-below-is-leaner), the [async guide](docs/async.md) covers buffers, timeouts, errors and tradeoffs, and the [cost study](docs/async-cost.md) has the measurements. If you are building a message protocol, see [whether to put it below or above async](docs/websocket-models.md).

## Benchmarks

The [.NET 11 comparison](docs/net11.md) runs six TCP servers against the same verified Linux loopback clients. It covers ordinary 1 MiB HTTP writes, Redis pipelines of 16 GETs and 4,096 stateful WebSockets. Every server uses the [same application code](benchmarks/peers/matched/wire.c) with its own networking and scheduling. Rill uses speed-optimized Native AOT, Server GC and a hierarchical timing wheel. Each result is the median of three runs on one machine.

### Neoverse V3 with separate client and server CPUs

Two cores run the client and two run the server. Saturation refills a window after each verified reply. The scheduled run offers 315K updates/s, with one outstanding update per connection. It counts replies verified before cutoff and measures CPU and latency through the final drain.

| Server | HTTP Gbit/s | Redis M GET/s | Saturated WS k/s | Scheduled WS k/s | Scheduled CPU µs/update | Scheduled p99 ms | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Rill | 154.91 | 5.615 | 396.17 | 314.99 | 5.01 | 39.305 | 5.36 |
| Tokio | 153.44 | 5.119 | 334.91 | 258.36 | 6.07 | 895.000 | 9.19 |
| C++ epoll | 149.23 | 5.548 | 394.81 | 314.98 | 4.90 | 7.628 | 6.75 |
| libuv | 151.29 | 5.620 | 397.67 | 298.18 | 5.36 | 239.700 | 7.59 |
| Netty | 153.84 | 5.184 | 317.68 | 262.67 | 6.31 | 820.800 | 97.21 |
| Kestrel | 58.77 | 3.246 | 201.75 | 156.41 | 11.13 | 4036.000 | 87.97 |

Rill cleared 80 Gbit/s and 4M GETs/s in all three runs on this host. The Redis and saturated WebSocket ranges overlap with libuv. **Scheduled latency remains a gap.** Rill's p99 was 84 µs after dispatch and 39.305 ms from intended arrival. The [sender study](docs/capacity.md) measures the effect of scheduling and added client CPU work.

**The rate alone can hide a queue.** Two runs of this Rill build verified 314,992 updates/s each. One had 424,239 more replies at least 500 µs late. The [blinded repeatability check](docs/repeatability.md) measures variation between identical binaries before assessing an optimization.

On two [EPYC guests](docs/net11.md#results), Rill reached **71.04 and 81.03 Gbit/s** and missed 4M GETs/s on both. Tokio led Rill on Redis on both guests. These [270 trials](benchmarks/results/net11) show how placement and CPU topology affect results. Loopback rates describe the local TCP path.

### Memory

Across all nine idle trials, Rill used less than 7 MiB of process RSS at 4,096 WebSockets. Host medians ranged from **4.52 to 5.95 MiB**, the lowest in each comparison. This includes shared libraries and excludes kernel buffers and the client. The benchmark uses Nettle for the opening handshake. [Handshake provider choice](docs/handshake.md) affects RSS.

The [.NET 11 Native AOT checks](docs/net11.md#separate-allocation-controls) measured zero managed bytes on both warmed workers across 360 diagnostic intervals on x64 and Arm64. They cover the C# samples and matched protocols at the workload connection counts. Separate [JIT checks](docs/footprint.md#jit-allocation-checks-on-net-11) recorded intermittent 40-byte readings. The counters exclude startup, native memory and allocations on other threads.

[Reproduce these measurements](docs/net11.md#reproduce) · [Earlier .NET 10 results](docs/isolated315.md) · [Arm64 placements](docs/arm64.md) · [CPU profiles and assembly](docs/tokio-cpu.md) · [Native socket calls](docs/socket-calls.md) · [Linux system calls](docs/syscalls.md) · [All records](benchmarks/results/README.md)

### C# WebSocket counter

The [.NET 11 counter study](docs/counter-bursts.md) measures the C# sample with individual updates and bursts. With seven updates already buffered per connection, the sample sent seven separate replies in one write. On the local EPYC, throughput rose from **491K to 759K updates/s** and server CPU fell from **2.57 to 0.94 µs/update**. This workload permits several outstanding updates on a connection.

### C# sample measurements

The [WebSocket sample](samples/Rill.WebSockets/WebSocketProtocol.cs) uses a C# parser and streams messages through bounded buffers. An [earlier .NET 10 TCP comparison](docs/ws-cost.md) measured **27–33% higher throughput for 4 KiB text echo** and **47–72% higher throughput for compressed ASCII echo** on one Linux EPYC host with two CPU placements. Ping, binary echo and stateful counter throughput showed no consistent gain in that comparison.

Across three Linux hosts the server recorded **zero managed bytes allocated during 19.4 million timed counter updates**. Admission averaged **189 managed bytes per session**. At 4,096 idle connections the process used **7.33–10.70 MiB RSS**. Compression has a separate [memory cost under churn](docs/ws-cost.md#why-memory-needs-a-churn-test). The [Autobahn run](docs/websocket.md#conformance) checked 517 cases with 514 passes, three informational cases and zero failures.

[Reproduce the comparison](docs/footprint.md#reproduce-on-linux) · [Sample results](benchmarks/results/footprint/outputs/summary.md) · [Scheduler experiments](docs/matched.md) · [Four-server WebSocket comparison](docs/locality.md#optimized-comparison-with-sixteen-slots-per-sender) · [Earlier five-runtime study](docs/benchmarks.md#runtime-comparison) · [Heap and timing wheel](docs/deadlines.md) · [All measurements](benchmarks/results/README.md)

## Correctness

A timer can expire while another worker owns a connection. Rill records the wakeup and gives the connection another turn when the owner finishes. The [TLA+ model](model/README.md) checks this handoff, cancellation and slot reuse under bounded concurrency. The native tests exercise the implementation, and CI also runs them under a [race and deadlock detector for .NET](tools/race/README.md) that lives in this repository and works on any program.

After building the solution, run the test suite and the independent HTTP and WebSocket clients. The clients require Node.js 24. The last command fuzzes the platform's default poller for 15 seconds. The [reliability study](docs/reliability.md#reproduce) lists the other backends and the fault injection runs.

```sh
dotnet run --project tests/Rill.Tests -c Release --no-build
RILL_API=inline-timed node tests/interop.mjs
dotnet tests/Rill.Tests/bin/Release/net11.0/Rill.Tests.dll chaos poll,Balanced,2,Heap 15 1
```

## Platform status

| Platform | Native I/O | Validation |
|---|---|---|
| Linux x64 and Arm64, glibc | epoll, eventfd, high-resolution waits when supported | Tested and fuzzed on both architectures |
| macOS | kqueue and EVFILT_USER | Experimental. Tested and fuzzed on Arm64 |
| Windows x64 | WSAPoll by default, opt-in [IOCP](docs/completions.md) and experimental [RIO](docs/windows-rio.md) | Tested and fuzzed. Compare both TCP endpoints, registered memory and three application workloads |
| Linux, optional | [io_uring](docs/completions.md) | Native receive, send, timers and shutdown tested and fuzzed on x64 and Arm64. Requires kernel support and permission |

See [native polling behavior](docs/polling.md) and the [cross-platform study of native waits and wakeups](docs/native-pollers.md). The [reliability study](docs/reliability.md) fuzzes every poller with randomized clients and injected system call failures and lists the limits that remain. Rill is experimental, IPv4 only and bound to loopback by default. The benchmark protocols implement a narrow subset of their wire formats. Keep them local. Rill does not provide TLS, authentication, graceful draining at shutdown or preemption of application code. A protocol `Close` is graceful for that one connection.
