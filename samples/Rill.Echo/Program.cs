using Rill;

int port = args.Length == 0 ? 8080 : int.Parse(args[0]);
using var server = Server.StartProtocol(static () => new LineEcho(), new Options
{
    Port = port,
    MaxInputBytes = 4096
});

Console.WriteLine($"Listening on 127.0.0.1:{server.Port}. Press Enter to stop.");
Console.ReadLine();
if (server.Failure is { } failure) throw failure;

sealed class LineEcho : IProtocol
{
    const int Idle = 1;
    static readonly byte[] Greeting = "ready\n"u8.ToArray();
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    byte[] reply = [];

    public void OnOpen(ref ConnectionContext c)
    {
        c.Write(Greeting);
        c.ScheduleAfter(Timeout, Idle);
    }

    public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
    {
        int length = input.IndexOf((byte)'\n') + 1;
        if (length == 0) return;

        // The input span is borrowed. The reply must survive a partial send.
        if (reply.Length < length) reply = new byte[length];
        input[..length].CopyTo(reply);
        c.Consume(length);
        c.Write(reply.AsMemory(0, length));
        c.ScheduleAfter(Timeout, Idle);
    }

    public void OnTimer(ref ConnectionContext c, int timerId)
    {
        if (timerId == Idle) c.Abort();
    }
}
