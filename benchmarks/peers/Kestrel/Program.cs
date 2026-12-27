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
if (args.Length == 4) MatchedSession.Configure(args[0], args[2], int.Parse(args[3]));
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
        using var matched = MatchedSession.Enabled ? new MatchedSession(connection.Transport) : null;
        ISession parser = (ISession?)matched ?? Work switch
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
            if (read.IsCanceled || (matched == null && buffer.Length > 65536)) return;
            while (!buffer.IsEmpty)
            {
                Reply frame;
                var view = matched != null && buffer.Length > 512 ? buffer.Slice(0, 512) : buffer;
                if (view.IsSingleSegment) frame = parser.Receive(view.FirstSpan);
                else
                {
                    if (scratch == null || scratch.Length < view.Length)
                        scratch = new byte[matched != null ? 512 : Math.Max(4096, view.Length)];
                    view.CopyTo(scratch);
                    frame = parser.Receive(scratch.AsSpan(0, (int)view.Length));
                }
                if (frame.Consumed == 0)
                {
                    if (frame.Close || (matched != null && view.Length == 512)) return;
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
