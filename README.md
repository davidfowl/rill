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

[Follow a connection through the scheduler](docs/architecture.md) or [inspect the worker loop](src/Rill/Scheduler.cs).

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

## Benchmarks

The [.NET 11 WebSocket study](docs/counter-bursts.md) measures the C# counter when clients send updates individually or in bursts. With seven updates already buffered per connection, the sample sent seven separate replies in one write. On the local EPYC, throughput rose from **491K to 759K updates/s** and server CPU fell from **2.57 to 0.94 µs/update**. The one-outstanding-update workload saw mixed results and still missed the scheduled latency target.

### Earlier cross-runtime measurements on .NET 10

The [latest six-stack comparison](docs/isolated315.md) gives the client and server two logical CPUs each. Rill delivered **100.72 Gbit/s on EPYC and 102.62 Gbit/s on Neoverse N2**, with the lowest idle WebSocket RSS on both machines. Tokio led saturated WebSocket throughput on both. No stack reached 4M GETs/s or sustained the 315K/s WebSocket schedule in these runs. See the [Linux syscall and idle measurements](docs/syscalls.md) for the cost of accepting and maintaining connections.

In a [paired WebSocket comparison](docs/tokio-cpu.md), changing when the sender refilled a 16-request window reversed the ranking. Tokio led with continuous refills and Rill led with full-group refills. The study includes CPU profiles for both processes, generated assembly and Linux syscall counts. The [shared epoll experiment](docs/paired-poll.md) measures the cost of handing readiness to another worker. A separate [io_uring client study](docs/ring-client.md) tests whether lower sender CPU translates into more verified replies.

The [Arm64 study](docs/arm64.md) runs six TCP servers with the same compiled application protocol and verified loopback clients. Each table shows the median of three trials on one machine. The machines have different CPUs, so compare rows **within** a table. These early results describe specific workloads and builds.

HTTP uses ordinary writes of 1 MiB bodies. Redis pipelines 16 GETs. WebSocket clients check sequence numbers and running totals across 4,096 stateful sessions. Four silent sessions must expire. WebSocket throughput, server CPU and send p99 come from saturation tests. The idle column comes from a separate test with five-minute deadlines.

### Neoverse V3 with separate client and server CPUs

Two cores run the client and two run the server. Rill had the highest median HTTP and Redis throughput in this [rotation](benchmarks/results/arm64/isolated/summary.md). The Redis ranges overlap. C++ epoll led on WebSocket throughput and CPU per update.

| Server | HTTP Gbit/s | Redis M GET/s | WebSocket k/s | Server µs/update | Send p99 µs | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| Rill | 160.46 | 5.60 | 444.52 | 4.27 | 107 | 5.24 |
| Tokio | 155.12 | 5.18 | 375.56 | 4.88 | 112 | 9.19 |
| C++ epoll | 129.85 | 5.55 | 472.22 | 4.03 | 100 | 6.75 |
| libuv | 158.10 | 5.58 | 441.08 | 4.31 | 108 | 7.59 |
| Netty | 156.62 | 5.26 | 357.68 | 5.24 | 135 | 96.25 |
| Kestrel | 58.08 | 2.97 | 226.31 | 8.81 | 222 | 80.44 |

All three Rill saturation trials cleared 300K updates/s at under 4.5 µs server CPU/update and under 500 µs send p99. **Scheduled latency remains a gap.** With 300K arrivals/s, p99 measured from the intended arrival was 885 µs. The client was already 781 µs late at dispatch at p99.

### Neoverse N2 with four shared CPUs

The client and server compete for the same four cores. In this [rotation](benchmarks/results/arm64/shared/summary.md) Rill missed both the Redis and WebSocket throughput targets. No server sustained 300K verified updates/s.

| Server | HTTP Gbit/s | Redis M GET/s | WebSocket k/s | Server µs/update | Send p99 µs | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| Rill | 96.87 | 2.83 | 197.63 | 8.64 | 660 | 5.40 |
| Tokio | 92.38 | 2.53 | 198.02 | 7.82 | 997 | 9.22 |
| C++ epoll | 97.43 | 2.94 | 195.05 | 8.55 | 585 | 6.78 |
| libuv | 97.77 | 2.90 | 182.46 | 8.59 | 650 | 7.82 |
| Netty | 92.72 | 2.43 | 138.60 | 13.15 | 1040 | 114.78 |
| Kestrel | 57.61 | 1.85 | 117.14 | 19.53 | 1229 | 81.17 |

Rill used speed-optimized Native AOT, Server GC, a timing wheel, ready batch completion and reply reuse. Both rotations preceded the [relative timer optimization](docs/deadlines.md#relative-deadlines-on-the-connection-api). The [before-and-after TCP comparison](docs/arm64.md#measuring-the-timer-change-over-tcp) found no clear throughput change.

[Raw V3 trials](benchmarks/results/arm64/isolated) · [Raw N2 trials](benchmarks/results/arm64/shared) · [Earlier x64 study](docs/receive.md) · [Client CPU budgets](docs/arm64.md#does-the-client-have-headroom) · [All measurements](benchmarks/results/README.md)

### Scheduled WebSocket latency

In a [four-worker Neoverse V3 rotation](docs/context.md#baseline-on-neoverse-v3), Rill verified **314,992 updates/s** at 2.87 µs of server CPU per update and **138 µs p99** from scheduled arrival. Each worker shared a CPU with one client sender. At saturation Rill reached 662.7K updates/s, ahead of Tokio at 649.6K and behind C++ epoll at 687.5K.

Placement matters. In the [three-host sender study](docs/reserve.md), Rill met the rate, CPU and scheduled latency targets in all 15 paired Xeon trials. It missed the combination on EPYC and Neoverse N2. None of the six stacks met all three with separate client and server CPU pairs in that study.

### Memory

Idle RSS counts the entire server process, including shared libraries. The client and kernel socket memory are outside that total. Both Arm64 rotations used Nettle in the shared WebSocket handshake. In a [separate x64 comparison](docs/handshake.md), Rill used **5.97 MiB** with Nettle and **10.23 MiB** with OpenSSL. Both measurements include 4,096 live WebSockets. The Rill library itself has no dependency on either provider.

The [Native AOT allocation probe](docs/footprint.md#native-aot-worker-allocations) measured zero managed bytes on both warmed workers across 36 intervals on x64 and Arm64. It covers both the C# samples and the matched application with eight clients. Setup, native memory and behavior under heavier backpressure require separate measurements.

### C# sample measurements

The [WebSocket sample](samples/Rill.WebSockets/WebSocketProtocol.cs) uses a C# parser and streams messages through bounded buffers. An [earlier .NET 10 TCP comparison](docs/ws-cost.md) measured **27–33% higher throughput for 4 KiB text echo** and **47–72% higher throughput for compressed ASCII echo** on one Linux EPYC host with two CPU placements. Ping, binary echo and stateful counter throughput showed no consistent gain in that comparison.

Across three Linux hosts the server recorded **zero managed bytes allocated during 19.4 million timed counter updates**. Admission averaged **189 managed bytes per session**. At 4,096 idle connections the process used **7.33–10.70 MiB RSS**. Compression has a separate [memory cost under churn](docs/ws-cost.md#why-memory-needs-a-churn-test). The [Autobahn run](docs/websocket.md#conformance) checked 517 cases with 514 passes, three informational cases and zero failures.

[Reproduce the comparison](docs/footprint.md#reproduce-on-linux) · [Sample results](benchmarks/results/footprint/outputs/summary.md) · [Scheduler experiments](docs/matched.md) · [Four-server WebSocket comparison](docs/locality.md#optimized-comparison-with-sixteen-slots-per-sender) · [Earlier five-runtime study](docs/benchmarks.md#runtime-comparison) · [Heap and timing wheel](docs/deadlines.md) · [All measurements](benchmarks/results/README.md)

## Correctness

A timer can expire while another worker owns a connection. Rill records the wakeup and gives the connection another turn when the owner finishes. The [TLA+ model](model/README.md) checks this handoff, cancellation and slot reuse under bounded concurrency. The native tests exercise the implementation.

After building the solution, run the test suite and the independent HTTP and WebSocket clients. The clients require Node.js 24.

```sh
dotnet run --project tests/Rill.Tests -c Release --no-build
RILL_API=inline-timed node tests/interop.mjs
```

## Platform status

| Platform | Native I/O | Validation |
|---|---|---|
| Linux x64 and Arm64, glibc | epoll, eventfd, high-resolution waits when supported | Tested on both architectures |
| macOS | kqueue and EVFILT_USER | Experimental |
| Windows x64 | Winsock WSAPoll | Experimental |
| Linux x64, optional | io_uring POLL_ADD | Legacy ISession only, synthetic queue tests |

See [native polling behavior](docs/polling.md) and the [cross-platform study of native waits and wakeups](docs/native-pollers.md). Rill is experimental, IPv4 only and bound to loopback by default. The benchmark protocols implement a narrow subset of their wire formats. Keep them local. Rill does not provide TLS, authentication, graceful draining or preemption of application code.
