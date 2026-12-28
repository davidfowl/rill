using Lab;
using Rill;

// A small host for comparing the same public runtime and parsers under Native AOT.
ServerRuntime.Verify("RillAot");
#if RILL_POLL_PAIR
if (Environment.GetEnvironmentVariable("RILL_GC_REPORT") == "1")
    Console.Error.WriteLine($"RillAot poll={Environment.GetEnvironmentVariable("RILL_POLL_TRIAL") ?? "default"}");
#endif
#if RILL_RING_SUBMIT
var io = Environment.GetEnvironmentVariable("RILL_AOT_IO") ?? "epoll";
if (io is not ("epoll" or "ring" or "batch")) throw new ArgumentException("Unknown I/O mode");
Console.Error.WriteLine($"RillAot io={io}");
#endif
var options = new Options
{
#if RILL_RING_SUBMIT
    UseIoUring = io != "epoll",
    BatchRingReceives = io == "batch",
#endif
    FinishReadyBatch = Environment.GetEnvironmentVariable("RILL_AOT_FINISH_BATCH") == "1",
    Workers = int.Parse(args[1]),
    MaxConnections = int.Parse(Environment.GetEnvironmentVariable("RILL_LIMIT") ?? "4096"),
    ConnectionTimers = Enum.Parse<TimerIndex>(Environment.GetEnvironmentVariable("RILL_TIMERS") ?? "Heap")
};
if (Environment.GetEnvironmentVariable("RILL_GC_REPORT") == "1")
    Console.Error.WriteLine($"RillAot finish={options.FinishReadyBatch} timers={options.ConnectionTimers}");
if (Environment.GetEnvironmentVariable("RILL_API") == "matched")
{
    using var peer = MatchedProtocol.Start(args[0], options);
    ThreadPlacement.Workers(peer.ScheduleAt, options.Workers, args[0]);
    Wait(peer);
#if RILL_DELAY_REPLY
    MatchedProtocol.ReportDelays();
#endif
    return;
}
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
    ThreadPlacement.Workers(server.ScheduleAt, options.Workers, args[0]);
    Wait(server);
}

void Wait<TProtocol, TState>(Server<TProtocol, TState> server)
    where TProtocol : struct, IProtocol<TState> where TState : struct
{
    Console.WriteLine(server.Port);
    if (Environment.GetEnvironmentVariable("RILL_WS_GC") == "1")
    {
#if RILL_POLL_PAIR
        GcProbe.Listen(server.PollSnapshot);
#else
        GcProbe.Listen();
#endif
    }
    else Console.ReadLine();
    if (server.Failure is { } ex) throw ex;
    if (server.Stats.Faults != 0) throw new IOException("Protocol fault");
}
