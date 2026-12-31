using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using Rill;
using Rill.Samples;

// Hello world chat. Everything a client sends goes to everyone.
var people = new ConcurrentDictionary<WebSocket, string>();
int visitors = 0;

int port = args.Length > 0 ? int.Parse(args[0]) : 8082;
// Pass Channels or RillAsync to run the same app on different layers.
var layers = args.Length > 1 ? Enum.Parse<WebSocketLayers>(args[1], true) : WebSocketLayers.Callbacks;

using var server = new WebSocketServer(Chat, new Options { Port = port }, layers);
Console.WriteLine($"Listening on 127.0.0.1:{server.Port}. Open chat.html in two browser tabs. Press Enter to stop.");
Console.ReadLine();

// Runs once for each client. This is ordinary .NET code: the socket is the standard
// WebSocket type, and the handler can await, block or send from anywhere.
async Task Chat(WebSocket socket)
{
    string name = $"Guest {Interlocked.Increment(ref visitors)}";
    people[socket] = name;
    try
    {
        await Broadcast($"Hello, {name}!");
        var buffer = new byte[4096];
        while (true)
        {
            var message = await socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
            if (message.MessageType == WebSocketMessageType.Close) break;
            if (!message.EndOfMessage)
            {
                await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Keep it short", CancellationToken.None);
                break;
            }
            await Broadcast($"{name}: {Encoding.UTF8.GetString(buffer, 0, message.Count)}");
        }
    }
    finally
    {
        people.TryRemove(socket, out _);
        await Broadcast($"Goodbye, {name}!");
    }
}

async Task Broadcast(string text)
{
    byte[] bytes = Encoding.UTF8.GetBytes(text);
    // Anyone who takes longer than this to read is dropped, so they cannot hold up the chat.
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    await Task.WhenAll(people.Keys.Select(async person =>
    {
        try { await person.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, timeout.Token); }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { } // They left.
    }));
}
