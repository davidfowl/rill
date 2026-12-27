using Rill;
using Rill.Samples;

using var server = new Server<BulkProtocol, BulkState>(new Options
{
    Port = args.Length > 0 ? int.Parse(args[0]) : 6380,
    Policy = args.Length > 1 ? Enum.Parse<Scheduling>(args[1], true) : Scheduling.Balanced,
    Workers = args.Length > 2 ? int.Parse(args[2]) : 2,
    MaxInputBytes = 256,
    MaxResponseBytes = 10
});

Console.WriteLine($"Listening on 127.0.0.1:{server.Port}. Press Enter to stop.");
Console.ReadLine();
if (server.Failure is { } failure) throw failure;
if (server.Stats.Faults != 0) throw new IOException($"Connection faults {server.Stats.Faults}");
