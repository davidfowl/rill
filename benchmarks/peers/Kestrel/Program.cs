using System.Buffers;
using System.Net;
using Lab;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Rill;

ServerRuntime.Verify("kestrel");
var builder = WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.WebHost.UseSockets(options => options.IOQueueCount = int.Parse(args[1]));
builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0, endpoint =>
    endpoint.UseConnectionHandler<WireHandler>()));
WireHandler.Work = args[0];
await using var app = builder.Build();
await app.StartAsync();
Console.WriteLine(new Uri(app.Urls.Single()).Port);
Console.ReadLine();
await app.StopAsync();

sealed class WireHandler : ConnectionHandler
{
    internal static string Work = "";
    public override async Task OnConnectedAsync(Microsoft.AspNetCore.Connections.ConnectionContext connection)
    {
        ISession parser = Work switch
        {
            "http" => new ObjectSession(),
            "redis" => new CacheSession(),
            "ws" or "idle" => new Realtime(),
            _ => throw new InvalidOperationException()
        };
        var reader = connection.Transport.Input;
        var writer = connection.Transport.Output;
        byte[]? scratch = null;
        while (true)
        {
            var read = await reader.ReadAsync();
            var buffer = read.Buffer;
            if (read.IsCanceled || buffer.Length > 65536) return;
            while (!buffer.IsEmpty)
            {
                Reply frame;
                if (buffer.IsSingleSegment) frame = parser.Receive(buffer.FirstSpan);
                else
                {
                    if (scratch == null || scratch.Length < buffer.Length) scratch = new byte[Math.Max(4096, buffer.Length)];
                    buffer.CopyTo(scratch);
                    frame = parser.Receive(scratch.AsSpan(0, (int)buffer.Length));
                }
                if (frame.Consumed == 0)
                {
                    if (frame.Close) return;
                    break;
                }
                buffer = buffer.Slice(frame.Consumed);
                var flush = await writer.WriteAsync(frame.Output);
                if (frame.Close || flush.IsCompleted || flush.IsCanceled) return;
            }
            reader.AdvanceTo(buffer.Start, buffer.End);
            if (read.IsCompleted) return;
        }
    }
}
