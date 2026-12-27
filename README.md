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

The [six-server study](docs/receive.md) runs the same compiled application protocol over loopback on one Linux x64 runner. The client and each server share four logical CPUs on two cores. Each cell is a median of three trials. The Rill row uses a **research build** with worker-local receive storage, Native AOT, Server GC, readiness batching, a timing wheel and reply reuse. A [separate comparison](benchmarks/results/receive/paired/summary.md) found no consistent gain from the receive change, so the library keeps its existing buffer ownership.

| Server | HTTP Gbit/s | Redis M GET/s | WebSocket k/s | Server µs/update | Send p99 µs | Idle RSS MiB |
|---|---:|---:|---:|---:|---:|---:|
| Rill candidate | 103.70 | 3.01 | 187.62 | 9.47 | 789 | 10.34 |
| Tokio | 102.05 | 2.78 | 169.17 | 9.77 | 1216 | 14.09 |
| C++ epoll | 106.08 | 3.11 | 190.69 | 9.05 | 894 | 11.49 |
| libuv | 104.46 | 2.99 | 187.35 | 9.82 | 831 | 12.45 |
| Netty | 101.23 | 2.86 | 152.53 | 11.41 | 946 | 138.89 |
| Kestrel | 58.76 | 2.24 | 128.13 | 16.91 | 1341 | 85.16 |

HTTP uses ordinary writes of 1 MiB objects. Redis pipelines 16 GETs. The WebSocket client checks every sequence and running total. Send p99 runs from dispatch through verification at saturation. At 300K scheduled arrivals/s the Rill candidate fell behind. Its p99 from intended arrival was **2.364 seconds**. The [CPU split](benchmarks/results/receive/split/summary.md) shows why this runner cannot establish generator headroom at 300K/s.

[Throughput, latency, CPU and fairness](benchmarks/results/receive/shared/summary.md) · [Raw data](benchmarks/results/receive/shared) · [Earlier two-worker results](benchmarks/results/footprint/speed/summary.md) · [Pinned clients](docs/network-placement.md) · [Epoll scheduling](docs/dispatch.md)

### Memory

Idle RSS includes the entire server process with 4,096 open WebSockets and one five-minute deadline each. The client runs separately. Kernel socket memory is outside process RSS. The Rill candidate used the least idle RSS in this study and missed the 7 MiB target. Its [idle measurements](benchmarks/results/receive/shared/resident.csv) ranged from 10.21 to 10.36 MiB.

Rill used [6.98 MiB on an earlier host](docs/single-process.md#startup-and-reply-buffer-reuse). Runtime versions, host memory mappings and workload settings matter. The [memory study](docs/footprint.md) separates idle, active and shared memory costs.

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
