using Rill;
using Rill.Samples;

using var server = new Server<WebSocketProtocol, RealtimeState>(new Options
{
    Port = args.Length > 0 ? int.Parse(args[0]) : 8081,
    Policy = args.Length > 1 ? Enum.Parse<Scheduling>(args[1], true) : Scheduling.Balanced,
    Workers = args.Length > 2 ? int.Parse(args[2]) : 2,
    ConnectionTimers = TimerIndex.HierarchicalWheel
});

Console.WriteLine($"Listening on 127.0.0.1:{server.Port}. Press Enter to stop.");
Console.ReadLine();
if (server.Failure is { } failure) throw failure;
if (server.Stats.Faults != 0) throw new IOException($"Connection faults {server.Stats.Faults}");
