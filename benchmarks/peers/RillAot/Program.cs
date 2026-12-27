using Lab;
using Rill;

// A small host for comparing the same public runtime and parsers under Native AOT.
ServerRuntime.Verify("RillAot");
var options = new Options
{
    Workers = int.Parse(args[1]),
    MaxConnections = int.Parse(Environment.GetEnvironmentVariable("RILL_LIMIT") ?? "4096"),
    ConnectionTimers = Enum.Parse<TimerIndex>(Environment.GetEnvironmentVariable("RILL_TIMERS") ?? "Heap")
};
switch (args[0])
{
    case "http": Serve<HttpProtocol, HttpState>(); break;
    case "redis": Serve<CacheProtocol, CacheState>(); break;
    case "ws": Serve<WebSocketProtocol, RealtimeState>(); break;
    default: throw new ArgumentException("Unknown workload");
}

void Serve<TProtocol, TState>() where TProtocol : struct, IProtocol<TState> where TState : struct
{
    using var server = new Server<TProtocol, TState>(options);
    Console.WriteLine(server.Port);
    Console.ReadLine();
    if (server.Failure is { } ex) throw ex;
    if (server.Stats.Faults != 0) throw new IOException("Protocol fault");
}
