using System.Buffers;
using Rill;
using Rill.Async;

int port = args.Length == 0 ? 8080 : int.Parse(args[0]);
var idle = TimeSpan.FromSeconds(30);
using var server = new AsyncServer(LineEcho, new Options { Port = port, MaxInputBytes = 4096 });

Console.WriteLine($"Listening on 127.0.0.1:{server.Port}. Press Enter to stop.");
Console.ReadLine();
if (server.Failure is { } failure) throw failure;

// The line echo sample as one method. A line starting with "slow" waits on work that
// finishes on another thread. The worker keeps serving other connections meanwhile.
async Task LineEcho(AsyncConnection c)
{
    // Restarted for each line. If it runs out, the wait throws and the connection ends.
    using var timeout = new CancellationTokenSource(idle);
    await c.WriteAsync("ready\n"u8.ToArray(), timeout.Token);
    while (await c.ReadAsync(timeout.Token))
    {
        int length = c.Input.IndexOf((byte)'\n') + 1;
        if (length == 0) continue; // Wait for the rest of the line.
        // Rent after the read, so a connection waiting for input holds no buffer.
        byte[] reply = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            c.Input[..length].CopyTo(reply);
            c.Consume(length);
            timeout.CancelAfter(idle);
            if (reply.AsSpan(0, length).StartsWith("slow"u8)) await Task.Delay(1000, timeout.Token);
            await c.WriteAsync(reply.AsMemory(0, length), timeout.Token);
        }
        finally { ArrayPool<byte>.Shared.Return(reply); }
    }
}
