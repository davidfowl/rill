# Rill

Rill is an experimental .NET 10 TCP runtime for services that need direct control over scheduling, backpressure and connection lifetime. It uses native sockets through P/Invoke and a fixed set of event-loop threads. No external runtime packages are required.

An application can implement `ISession` for request/response traffic or `IProtocol` to send a greeting, react to write completion, pause input and set per-connection deadlines. The runtime serializes callbacks for each connection. Network I/O is nonblocking. Application callbacks run synchronously on a worker.

## Try it

With the .NET 10 SDK installed, build the solution and run the [line echo sample](samples/Rill.Echo/Program.cs).

```sh
dotnet build Rill.slnx -c Release
dotnet run --project samples/Rill.Echo -c Release --no-build
```

Connect with `nc 127.0.0.1 8080`. The server greets the client, echoes complete lines and closes idle connections after 30 seconds. Press Enter in the server terminal to stop.

## A connection protocol

This server replies to each complete line. A new line replaces the previous idle deadline. The same timer ID on a different connection is independent.

```csharp
using Rill;

using var server = Server.StartProtocol(static () => new LineProtocol(),
    new Options { Port = 8080, Workers = 2, MaxInputBytes = 4096 });
Console.ReadLine();

sealed class LineProtocol : IProtocol
{
    const int Idle = 1;
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    static readonly byte[] Ok = "ok\n"u8.ToArray();

    public void OnOpen(ref ConnectionContext c) => c.ScheduleAfter(Timeout, Idle);

    public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
    {
        int end = input.IndexOf((byte)'\n');
        if (end < 0) return;
        c.Consume(end + 1);
        c.Write(Ok);
        c.ScheduleAfter(Timeout, Idle);
    }

    public void OnTimer(ref ConnectionContext c, int timerId) => c.Abort();
}
```

The input span belongs to the runtime. The application owns the outgoing memory and must keep it stable until `OnWritable` or `OnClose`. Each connection can have one pending write. For a request/response handler the existing `new Server(static () => new MySession(), options)` constructor and `Reply` struct are unchanged.

## Scheduling

Balanced, the default, gives a worker up to 256 KiB of I/O per turn at low queue depth and 64 KiB at higher depths with the default quantum. A busy connection goes to the back of its queue. Other policies include fixed budgets, adaptive budgets and stealing. A blocking callback occupies a worker regardless of policy.

| Platform | Native I/O | Status |
|---|---|---|
| Linux x64, glibc | epoll, eventfd and high-resolution waits when supported | Tested locally with both APIs |
| macOS | kqueue and EVFILT_USER | Experimental, needs native validation |
| Windows x64 | Winsock WSAPoll | Experimental, needs native validation |
| Linux x64, optional | io_uring POLL_ADD | ISession only, synthetic queue tests only |

This is an IPv4 research project. It binds to loopback by default. The sample protocols are deliberately limited. Keep them local. Rill does not provide TLS, authentication, graceful draining or protection against arbitrary application blocking.

## Test and measure

```sh
dotnet run --project tests/Rill.Tests -c Release --no-build
node tests/interop.mjs
bash scripts/benchmark.sh
```

The first command runs the native loopback tests. Node 24 provides independent HTTP and WebSocket clients and summarizes the benchmark data. The comparison script writes its output to `artifacts/comparison`.

- [Callback and timer contracts](docs/protocol.md)
- [Scheduler and native polling design](docs/polling.md)
- [Benchmark methodology and measured tradeoffs](docs/benchmarks.md)
- [Library source](src/Rill) and [workload implementations](benchmarks/Rill.Benchmarks/Protocols.cs)
