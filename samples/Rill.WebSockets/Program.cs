using Rill;
using Rill.Samples;

using var server = new Server<WebSocketProtocol, RealtimeState>(new Options
{
    Port = args.Length > 0 ? int.Parse(args[0]) : 8081,
    Policy = args.Length > 1 ? Enum.Parse<Scheduling>(args[1], true) : Scheduling.Balanced,
    Workers = args.Length > 2 ? int.Parse(args[2]) : 2,
    CaptureFaults = true,
    ConnectionTimers = TimerIndex.HierarchicalWheel
});

SampleConsole.Run(server);
