# Rill

**Rill is an experimental TCP runtime for .NET 10.** Build a server by writing a protocol and choosing how its connections share a fixed set of worker threads. Rill handles nonblocking socket I/O, buffering and timers on Linux, macOS and Windows.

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

From the repository root, use the .NET 10 SDK to build and run the [line echo sample](samples/Rill.Echo/Program.cs).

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
| [WebSocket](samples/Rill.WebSockets/WebSocketProtocol.cs) | `dotnet run --project samples/Rill.WebSockets -c Release` | Session state, ordered updates and idle timers |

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

The [matched comparison](benchmarks/results/footprint/speed/summary.md) runs the **same compiled protocol code** on Rill, Tokio and C++ epoll. Each server uses two workers. A separate load generator verifies every reply. The throughput and latency figures are medians of four fresh-process runs per configuration on Linux x64 TCP loopback. Client and server share a four-CPU quota.

| Workload | Rill · Native AOT | Tokio | C++ epoll |
|---|---:|---:|---:|
| HTTP · 1 MiB downloads | 47.18 Gbit/s | 56.13 Gbit/s | 54.10 Gbit/s |
| Redis · pipelines of 16 GETs | 2.58M GET/s | 2.38M GET/s | 2.79M GET/s |
| WebSocket · 4,096 stateful connections | 217.0K updates/s | 273.9K updates/s | 204.3K updates/s |
| WebSocket · server CPU per update | 6.25 µs | 6.07 µs | 5.67 µs |
| WebSocket · p99 from send to verification | 893 µs | 546 µs | 984 µs |

Rill used Balanced scheduling and Server GC. HTTP used ordinary writes with a 2 MiB base quantum. The WebSocket workload kept up to 64 updates in flight and checked four idle expirations. The two client threads used nearly two cores, so these rates describe the client and server together.

With [four pinned workers and local clients](docs/network-placement.md), Rill delivered **81.59 Gbit/s for HTTP and 6.50M GET/s for Redis** under normal Linux scheduling. All six trials exceeded 80 Gbit/s or 4M GET/s respectively. C++ led HTTP under that policy. The three Redis medians were within 1% of one another. Linux batch scheduling increased Rill’s HTTP rate to 86.91 Gbit/s but the slowest client completed only 55.5% as many downloads as the fastest.

In a [six-round Linux saturation test](docs/dispatch.md), four workers with `FinishReadyBatch = true` and reply reuse delivered **378.2K verified WebSocket updates/s** at 4.23 µs server CPU per update. The default poll interval delivered 371.4K, Tokio 355.2K and C++ epoll 381.6K. The ranges overlap. The client and server shared CPUs under Linux batch scheduling. [Earlier rotations](docs/single-process.md) include a run where Rill trailed both peers.

Latency depends on where the clock starts. At 300K scheduled arrivals/s the [client experiment](docs/senders.md) measured 151 µs p99 from dispatch and 18.35 ms from scheduled arrival with a sleeping, grouped sender and the default poll interval. The [fixed arrival comparison](docs/dispatch.md#fixed-arrivals) checks both intervals for each server.

### Memory

Median server process RSS for the same three implementations, including shared libraries. The client runs separately. Kernel socket buffers are outside process RSS.

| Workload | Rill · Native AOT | Tokio | C++ epoll |
|---|---:|---:|---:|
| HTTP · 8 active connections | 6.02 MiB | 4.24 MiB | 4.55 MiB |
| Redis · 24 active connections | 5.08 MiB | 3.40 MiB | 3.66 MiB |
| WebSocket · 4,092 active after 4 expirations | 7.51 MiB | 10.64 MiB | 7.58 MiB |
| WebSocket · 4,096 idle, no timers | 7.11 MiB | 10.14 MiB | 7.57 MiB |
| WebSocket · 4,096 idle, one timer each | 7.51 MiB | 10.67 MiB | 7.57 MiB |

[Active RSS](benchmarks/results/footprint/speed/summary.md#server-memory-under-load) was sampled at the end of each of the four throughput trials. The [idle sweep](benchmarks/results/footprint/summary.md) used three fresh processes per setting, five-minute deadlines when enabled and no forced collection. The matched WebSocket application reserves a 160-byte output buffer per connection in each runtime.

The [four-worker host with reply reuse](docs/single-process.md#startup-and-reply-buffer-reuse) used **6.98 MiB** with 4,096 idle sessions and one deadline each. In a [separate Rill experiment](docs/footprint.md#reusing-output-in-the-shared-protocol), reusing drained buffers reduced RSS from **7.51 to 6.67 MiB** with 4,096 idle connections and a deadline on each. The table above keeps the same buffer policy across all three servers.

### C# sample measurements

The [WebSocket sample](samples/Rill.WebSockets/WebSocketProtocol.cs) uses its own C# parser and reuses a worker’s reply buffer after the write drains. With 4,096 idle sessions the standard Native AOT host used **6.46 MiB** of process RSS, or **6.86 MiB** with a five-minute timer on every connection. In [three local JIT trials with Server GC](docs/footprint.md#steady-state-allocations), the two workers recorded zero managed allocations during timed requests. One CI trial recorded 6,192 bytes per Redis worker and its unchanged retry recorded zero. The cause remains open. The counters exclude connection setup and client allocations.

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
| Linux x64, glibc | epoll, eventfd, high-resolution waits when supported | Tested locally |
| macOS | kqueue and EVFILT_USER | Experimental |
| Windows x64 | Winsock WSAPoll | Experimental |
| Linux x64, optional | io_uring POLL_ADD | Legacy ISession only, synthetic queue tests |

See [native polling behavior and limitations](docs/polling.md). Rill is experimental, IPv4 only and bound to loopback by default. The benchmark protocols implement a narrow subset of their wire formats. Keep them local. Rill does not provide TLS, authentication, graceful draining or preemption of application code.
