using Rill;
using Rill.Samples;

using var server = new Server<BulkProtocol, BulkState>(new Options
{
    Port = args.Length > 0 ? int.Parse(args[0]) : 6380,
    Policy = args.Length > 1 ? Enum.Parse<Scheduling>(args[1], true) : Scheduling.Balanced,
    Workers = args.Length > 2 ? int.Parse(args[2]) : 2,
    CaptureFaults = true,
    MaxInputBytes = 256,
    MaxResponseBytes = 10
});

SampleConsole.Run(server);
