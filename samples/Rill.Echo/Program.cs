using Rill;

int port = args.Length == 0 ? 8080 : int.Parse(args[0]);
using var server = new Server<LineEcho, LineState>(new Options
{
    Port = port,
    MaxInputBytes = 4096
});

Console.WriteLine($"Listening on 127.0.0.1:{server.Port}. Press Enter to stop.");
Console.ReadLine();
if (server.Failure is { } failure) throw failure;

struct LineState
{
    public byte[]? Reply;
}

readonly struct LineEcho : IProtocol<LineState>
{
    const int Idle = 1;
    static readonly byte[] Greeting = "ready\n"u8.ToArray();
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public static void OnOpen(ref ConnectionContext c, ref LineState state)
    {
        c.Write(Greeting);
        c.ScheduleAfter(Timeout, Idle);
    }

    public static void OnRead(ref ConnectionContext c, ref LineState state, ReadOnlySpan<byte> input)
    {
        int length = input.IndexOf((byte)'\n') + 1;
        if (length == 0) return;

        // Input is borrowed. Reuse application storage until a longer line arrives.
        if (state.Reply == null || state.Reply.Length < length) state.Reply = new byte[length];
        input[..length].CopyTo(state.Reply);
        c.Consume(length);
        c.Write(state.Reply.AsMemory(0, length));
        c.ScheduleAfter(Timeout, Idle);
    }

    public static void OnTimer(ref ConnectionContext c, ref LineState state, int timerId)
    {
        if (timerId == Idle) c.Abort();
    }
}
