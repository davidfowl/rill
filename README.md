# Rill

**A low-level TCP runtime for .NET 10.** Rill gives a protocol control over how much work a connection can do, when it runs again and what memory it keeps while idle.

[Architecture](docs/architecture.md) · [Protocol API](docs/protocol.md) · [Measured results](benchmarks/results/README.md) · [TLA+ model](model/README.md) · [Run the sample](#try-it)

## Why build Rill?

A cache wants to answer a whole pipeline in one write. An object server wants to keep a socket full. A real-time service wants a quiet connection to wake up on time even when its neighbor is downloading a megabyte. These goals compete for the same CPU and the same queue.

Rill makes the scheduling decision visible. One worker owns a connection for a **turn**. A turn has a byte budget, a frame limit and explicit ways to stop early. The protocol can parse directly from a borrowed span, keep a small state struct in the connection slot, set a deadline or give the next connection a turn. The worker returns to the poller when it runs out of ready work.

[![Rill architecture showing native readiness, a worker queue and connection state](docs/architecture.svg)](docs/architecture.md)

- **Native I/O.** P/Invoke sockets, a dedicated acceptor and a fixed set of event loops. The library has no external package dependencies and uses no managed socket layer.
- **One owner at a time.** Nonblocking I/O, synchronous callbacks and optional work stealing between turns. A callback that blocks occupies a worker.
- **Explicit pressure limits.** Set connection, input and response limits. Each connection has one pending write. Short sends retain their place and suppress further reads until the write drains.
- **Connection timers.** Expiry makes the connection runnable. The owner checks that the deadline is still current before invoking the protocol. Close removes outstanding deadlines.

[Follow a connection through the scheduler](docs/architecture.md) or [inspect the worker loop](src/Rill/Transport.cs).

## What changed after profiling?

A 1 MiB response took **five sends** with the default budget. Counting the request and headers left just 125 bytes for the last turn. We tested a larger budget, then tested an immutable shared response backed by Linux `memfd` and `sendfile`. The best choice depended on the traffic sharing the worker.

| HTTP path | Downloads alone, Gbit/s ↑ | CPU µs/download ↓ | Mixed load, Gbit/s ↑ | Small request p99, ms ↓ |
|---|---:|---:|---:|---:|
| Rill · default | 51.65 | 321 | 52.26 | 6.43 |
| Rill · larger turns | **73.03** | **227** | 72.27 | 15.78 |
| Rill · shared, default turns | 68.61 | 243 | 71.96 | **3.83** |
| Rill · shared, larger turns | 62.98 | 264 | 67.44 | 7.52 |
| Tokio · buffer | 68.13 | 243 | **72.80** | 32.50 |
| Tokio · shared | 59.00 | 282 | 59.58 | 4.51 |

Larger turns raised Rill's median download throughput by **41%** and cut CPU time per download by **29%**. They also more than doubled small-request p99. For an object reused across connections, the shared path kept the smaller budget and achieved nearly the same mixed throughput. We kept the smaller default.

These are four-trial medians from two workers on Linux x64 loopback with Server GC for Rill. The mixed test adds 1,000 scheduled requests/s to eight downloads. Small-request latency includes load-generator wake-up and backlog. The client shares the host's four-CPU quota. Rill's larger-turn range of 66–82 Gbit/s overlaps Tokio's 58–77. Tokio used much less process memory, about 2.7 MiB versus 34 MiB for Rill on downloads. Shared file pages also cost memory outside RSS.

### Three workloads, three decisions

| Workload | What to vary | What to watch |
|---|---|---|
| [HTTP object delivery](docs/profiling.md) | Byte quantum and shared immutable responses | Server CPU per object and latency of a small request behind bulk traffic |
| [RESP2 cache](benchmarks/results/paths/summary.md#pipelines-of-16-gets) | Batch size, workers and time spent in a callback | Rill handled 3.47M GET/s vs Tokio's 3.35M. Tokio had lower pipeline p99. The [0.4 comparison](docs/profiling.md#did-the-extra-write-representation-slow-the-cache) reversed on repeat. |
| [Stateful WebSockets](benchmarks/results/paths/summary.md#1024-stateful-websockets) | Active fraction, timer cadence and per-connection memory | At 2,560 updates/s across 1,024 sessions, Rill p99 was 5.08 ms vs Tokio's 8.13 ms. Tokio used less CPU per update and less RSS. |

In a [60-second Rill 0.5 run](benchmarks/results/paths/soak.csv), all 153,600 scheduled updates completed with p99 of 5.68 ms and a maximum of 12.32 ms. The WebSocket client verifies sequence numbers and accumulated state, including dormant sessions. Its rate is fixed, so latency and missed deadlines matter more than throughput. The [earlier five-runtime study](docs/benchmarks.md#runtime-comparison) also covers Netty, libuv, Kestrel, minute-long sessions and 4,096 idle connections.

**Inspect the evidence** in the [JIT, EventPipe and syscall investigation](docs/profiling.md), [trial ranges and tail latencies](benchmarks/results/paths/summary.md) and [original CSVs](benchmarks/results/README.md).

## Try it

With the .NET 10 SDK installed, build the solution and run the [line echo sample](samples/Rill.Echo/Program.cs).

```sh
dotnet build Rill.slnx -c Release
dotnet run --project samples/Rill.Echo -c Release --no-build
```

Connect with `nc 127.0.0.1 8080`. The server greets the client, echoes complete lines and closes idle connections after 30 seconds. Press Enter in the server terminal to stop.

## A connection protocol

This server acknowledges each line, renews an idle deadline and closes after 100 lines. The limit and timer apply independently to each connection.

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

The [protocol contract](docs/protocol.md) covers pause, resume, yield, close, abort, timer replacement and [borrowing the native handle](docs/protocol.md#native-socket-access). New protocols use `Server<TProtocol, TState>`. The older object and session forms are [compatibility adapters](src/Rill/Compatibility.cs).

## Checking concurrency

A timer can expire while another worker owns the connection. Publishing the slot too soon could let two callbacks run at once. Dropping the wakeup could strand the timer. The home worker records a repeat request, and the current owner publishes the next turn.

The [TLA+ model and sequence diagram](model/README.md) cover this handoff, cancellation, stale events and slot reuse. TLC checked 1,057 distinct states with stealing and 629 with level-triggered readiness. Deleting the repeat transition produced a seven-state counterexample. These are bounded checks of the design. Native stress tests exercise the implementation.

## Test and measure

```sh
dotnet run --project tests/Rill.Tests -c Release --no-build
RILL_API=inline-timed node tests/interop.mjs
bash scripts/compare-inline.sh
```

Use Node 24 for independent HTTP and WebSocket clients and the interactive benchmark report. The executable selects GC mode. [Rill.Echo](samples/Rill.Echo/Rill.Echo.csproj) requests Server GC. The benchmark launcher requests and verifies Server GC on .NET servers by default. Set `RILL_GC=workstation` for a control or on a single-processor host.

- [Run the workload and memory sweeps](docs/benchmarks.md) or [compare all five servers](benchmarks/peers/README.md).
- [Reproduce the Tokio comparison](docs/profiling.md#repeat-the-experiment) and [inspect the protocol implementations](benchmarks/Rill.Benchmarks/InlineProtocols.cs).
- [Check both TLA+ configurations and the negative control](model/README.md#reproduce).

## Platform status

| Platform | Native I/O | Validation |
|---|---|---|
| Linux x64, glibc | epoll, eventfd, high-resolution waits when supported | Tested locally |
| macOS | kqueue and EVFILT_USER | Experimental |
| Windows x64 | Winsock WSAPoll | Experimental |
| Linux x64, optional | io_uring POLL_ADD | Legacy ISession only, synthetic queue tests |

See [native polling behavior and limitations](docs/polling.md). Rill is experimental, IPv4 only and bound to loopback by default. The benchmark protocols implement a narrow subset of their wire formats. Keep them local. Rill does not provide TLS, authentication, graceful draining or preemption of application code.
