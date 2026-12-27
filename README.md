# Rill

Rill is an experimental .NET 10 TCP runtime for services that need direct control over scheduling, backpressure and connection lifetime. It uses native sockets through P/Invoke and a fixed set of event-loop threads. No external runtime packages are required.

Implement `IProtocol<TState>` with static callbacks. Each connection stores its own state struct inline. Network I/O is nonblocking. A worker calls the protocol synchronously and has exclusive access to that connection for the duration of the turn.

[![Rill TCP architecture](docs/architecture.svg)](docs/architecture.md)

[Follow a connection through the worker loop](docs/architecture.md)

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

The input span belongs to the runtime. The application owns the outgoing memory and must keep it stable until `OnWritable` or `OnClose`. Each connection can have one pending write. A callback can pause reads, yield its turn or [borrow the native socket handle](docs/protocol.md#native-socket-access). The older object and session interfaces remain available as [compatibility adapters](src/Rill/Compatibility.cs).

The executable controls garbage collection. To use Server GC, set `<ServerGarbageCollection>true</ServerGarbageCollection>` in the host project's property group, as in [Rill.Echo](samples/Rill.Echo/Rill.Echo.csproj). The benchmark harness requests Server GC for .NET server processes by default and checks the actual mode. Set `RILL_GC=workstation` for a control run or on a single-processor host.

## Scheduling

Set `Workers`, `Policy` and `Quantum` per server. Balanced, the default, gives a connection up to 256 KiB of I/O per turn at low queue depth and 64 KiB at higher depths with the default quantum. A busy connection goes to the back of its queue. Other policies include fixed budgets, adaptive budgets and stealing. A blocking callback occupies a worker regardless of policy. [Compare worker counts and policies by workload](docs/benchmarks.md).

| Platform | Native I/O | Status |
|---|---|---|
| Linux x64, glibc | epoll, eventfd and high-resolution waits when supported | Tested locally |
| macOS | kqueue and EVFILT_USER | Experimental, needs native validation |
| Windows x64 | Winsock WSAPoll | Experimental, needs native validation |
| Linux x64, optional | io_uring POLL_ADD | ISession only, synthetic queue tests only |

This is an IPv4 research project. It binds to loopback by default. The sample protocols are deliberately limited. Keep them local. Rill does not provide TLS, authentication, graceful draining or protection against arbitrary application blocking.

## Test and measure

```sh
dotnet run --project tests/Rill.Tests -c Release --no-build
RILL_API=inline-timed node tests/interop.mjs
bash scripts/compare-inline.sh
```

The first command runs the native loopback tests. Node 24 provides independent HTTP and WebSocket clients and summarizes the benchmark data. The comparison script writes a self-contained interactive report and raw data to `artifacts/inline`.

- [Callback and timer contracts](docs/protocol.md)
- [Scheduler and native polling design](docs/polling.md)
- [Benchmark methodology and measured tradeoffs](docs/benchmarks.md)
- [Run the comparison with Tokio, Netty, libuv and Kestrel](benchmarks/peers/README.md)
- [Library source](src/Rill) and [workload implementations](benchmarks/Rill.Benchmarks/InlineProtocols.cs)
