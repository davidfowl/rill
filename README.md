# Rill

**Rill is an experimental TCP runtime for .NET 10.** Build a server by writing a protocol and choosing how its connections share a fixed set of worker threads. Rill handles nonblocking socket I/O, buffering and timers on Linux, macOS and Windows.

[Try it](#try-it) · [Protocol API](docs/protocol.md) · [Architecture](docs/architecture.md) · [Benchmarks](#benchmarks) · [TLA+ model](model/README.md)

## Why build Rill?

A cache can answer a pipeline of requests in one write. A file server benefits from sending large chunks at once. A real-time service needs a quiet connection to wake up on time even when its neighbor is downloading a megabyte.

Rill lets you choose how long a busy connection keeps a worker. During a **turn**, one worker has exclusive access to the connection and its state. The default scheduler limits how many bytes and frames a connection can process per turn. The `Quantum` setting controls the byte budget. Your protocol can yield earlier, pause reads or set a deadline for the next callback.

[![Rill architecture showing native readiness, a worker queue and connection state](docs/architecture.svg)](docs/architecture.md)

- **Native I/O.** P/Invoke sockets, a dedicated acceptor and a fixed set of event loops. The library has no external package dependencies and uses no managed socket layer.
- **One owner at a time.** Nonblocking I/O, synchronous callbacks and optional work stealing between turns. A callback that blocks occupies a worker.
- **Backpressure.** Set connection, input and response limits. Each connection has one pending write. Short sends retain their place and suppress further reads until the write drains.
- **Connection timers.** Expiry makes the connection runnable. The owner checks that the deadline is still current before invoking the protocol. Close removes outstanding deadlines.

[Follow a connection through the scheduler](docs/architecture.md) or [inspect the worker loop](src/Rill/Transport.cs).

## Try it

From the repository root, use the .NET 10 SDK to build and run the [line echo sample](samples/Rill.Echo/Program.cs).

```sh
dotnet build Rill.slnx -c Release
dotnet run --project samples/Rill.Echo -c Release --no-build
```

Connect with `nc 127.0.0.1 8080`. The server greets the client, echoes complete lines and closes idle connections after 30 seconds. Press Enter in the server terminal to stop.

### Network samples

These [runnable servers](samples/README.md) use the same protocol structs as the benchmarks. Each accepts a port, scheduling policy and worker count.

| Sample | Try it | What it exercises |
|---|---|---|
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

These medians come from four TCP loopback trials per workload on Linux x64. Rill used two workers, the Balanced scheduler and Server GC. The client ran in a separate process and shared a four-CPU quota with the server.

| Workload | Throughput | p99 latency | Server CPU per operation | Server RSS |
|---|---:|---:|---:|---:|
| HTTP · 1 MiB downloads, default 64 KiB quantum | 51.65 Gbit/s | 3.03 ms | 321 µs/download | 33.51 MiB |
| HTTP · 1 MiB downloads, 512 KiB quantum | 73.03 Gbit/s | 2.83 ms | 227 µs/download | 34.20 MiB |
| RESP2 · pipelines of 16 GETs | 3.47M GET/s | 0.324 ms | 0.531 µs/GET | 35.64 MiB |
| WebSockets · 1,024 stateful connections | 2,560 updates/s | 5.08 ms | 8.79 µs/update | 42.07 MiB |

Cache latency covers a full pipeline. The WebSocket test sends updates to 128 active sessions at a fixed rate and verifies state on all 1,024 connections. Its p99 measures time from the scheduled update to the verified reply. RSS covers the server process at the end of each trial.

[Matched workload trials](docs/matched.md) · [Compare Rill and Tokio](benchmarks/results/paths/summary.md) · [Compare five runtimes](docs/benchmarks.md#runtime-comparison) · [Heap and timing wheel](docs/deadlines.md) · [Run the benchmarks](docs/benchmarks.md) · [Browse raw measurements](benchmarks/results/README.md)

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
