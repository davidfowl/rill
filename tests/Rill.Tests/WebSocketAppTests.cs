using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using Rill;
using Rill.Samples;

// Ordinary application code on the WebSocket sample server, driven by .NET's own client.
static class WebSocketAppTests
{
    static void Check(bool value, string reason)
    {
        if (!value) throw new Exception("WebSocket apps: " + reason);
    }

    static WebSocketServer Serve(Func<WebSocket, Task> handler) => new(handler, new Options { Workers = 2 }, layers);
    static WebSocketLayers layers;

    static async Task<ClientWebSocket> Connect(WebSocketServer server)
    {
        var client = new ClientWebSocket();
        client.Options.Proxy = null;
        await client.ConnectAsync(new Uri($"ws://127.0.0.1:{server.Port}/"), default);
        return client;
    }

    static ValueTask Send(WebSocket socket, string text, bool end = true) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text).AsMemory(), WebSocketMessageType.Text, end, default);

    static async Task<string?> Receive(WebSocket socket, int size = 4096)
    {
        var bytes = new List<byte>();
        var buffer = new byte[size];
        while (true)
        {
            var part = await socket.ReceiveAsync(buffer.AsMemory(), default).ConfigureAwait(false);
            if (part.MessageType == WebSocketMessageType.Close) return null;
            bytes.AddRange(buffer.AsSpan(0, part.Count));
            if (part.EndOfMessage) return Encoding.UTF8.GetString(bytes.ToArray());
        }
    }

    static async Task Ended(WebSocketServer server, int faults = 0)
    {
        for (int i = 0; i < 500 && (server.Stats.Active != 0 || server.Stats.Faults != faults); i++) await Task.Delay(10);
        Check(server.Stats.Active == 0 && server.Stats.Faults == faults, $"left {server.Stats}");
    }

    internal static void Run()
    {
        foreach (var kind in Enum.GetValues<WebSocketLayers>())
        {
            layers = kind;
            if (!Task.WhenAll(Careless(), Broadcasts(), Closes(), Cancels(), Faults(), Floods()).Wait(30_000)) throw new TimeoutException("WebSocket apps");
        }
        Console.WriteLine("WebSocket apps: blocking, concurrent sends, partial messages, closes, cancellation, faults and floods passed");
    }

    // A handler that blocks, leaves the context and reads in tiny pieces.
    static async Task Careless()
    {
        using var server = Serve(async socket =>
        {
            while (await Receive(socket, 7) is { } text)
            {
                Thread.Sleep(1);
                await Send(socket, text[..(text.Length / 2)], false).ConfigureAwait(false);
                await Task.Run(() => Send(socket, text[(text.Length / 2)..]).AsTask()).ConfigureAwait(false);
            }
        });
        await Task.WhenAll(Enumerable.Range(0, 20).Select(async id =>
        {
            using var client = await Connect(server);
            for (int i = 0; i < 10; i++)
            {
                string text = $"{id} {i} " + new string('é', i * 700);
                await Send(client, text);
                Check(await Receive(client) == text, "echo in pieces");
            }
            await client.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", default);
        }));
        await Ended(server);
    }

    // Handlers send to each other's sockets at the same time.
    static async Task Broadcasts()
    {
        const int Clients = 12, Messages = 200;
        var members = new ConcurrentDictionary<WebSocket, bool>();
        using var server = Serve(async socket =>
        {
            members[socket] = true;
            await Send(socket, "ready");
            while (await Receive(socket) is { } text) await Task.WhenAll(members.Keys.Select(m => Send(m, text).AsTask()));
        });
        var clients = await Task.WhenAll(Enumerable.Range(0, Clients).Select(_ => Connect(server)));
        foreach (var client in clients) Check(await Receive(client) == "ready", "greeting");
        await Task.WhenAll(clients.Select(async (client, id) =>
        {
            var reader = Task.Run(async () =>
            {
                var next = new int[Clients];
                for (int i = 0; i < Clients * Messages; i++)
                {
                    var parts = (await Receive(client))!.Split(' ');
                    Check(next[int.Parse(parts[0])]++ == int.Parse(parts[1]), "broadcast order");
                }
            });
            for (int i = 0; i < Messages; i++) await Send(client, $"{id} {i}");
            await reader;
        }));
        foreach (var client in clients) await client.CloseAsync(WebSocketCloseStatus.NormalClosure, null, default);
        await Ended(server);
    }

    static async Task Closes()
    {
        var seen = new TaskCompletionSource<(WebSocketCloseStatus?, string?, WebSocketState)>();
        using (var server = Serve(async socket =>
        {
            Check(await Receive(socket) == null, "no message");
            seen.SetResult((socket.CloseStatus, socket.CloseStatusDescription, socket.State));
        }))
        {
            using var client = await Connect(server);
            await client.CloseAsync(WebSocketCloseStatus.EndpointUnavailable, "later", default);
            Check(await seen.Task == (WebSocketCloseStatus.EndpointUnavailable, "later", WebSocketState.CloseReceived), "close from the client");
            Check(client.State == WebSocketState.Closed, "client state");
            await Ended(server);
        }
        using (var server = Serve(async socket =>
        {
            await socket.CloseAsync(WebSocketCloseStatus.PolicyViolation, "no", default);
            Check(socket.State == WebSocketState.Closed, "server state");
        }))
        {
            using var client = await Connect(server);
            Check(await Receive(client) == null && client.CloseStatus == WebSocketCloseStatus.PolicyViolation && client.CloseStatusDescription == "no", "close from the server");
            await client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, default);
            await Ended(server);
        }
        // Returning is enough.
        using (var server = Serve(socket => Send(socket, "done").AsTask()))
        {
            using var client = await Connect(server);
            Check(await Receive(client) == "done" && await Receive(client) == null && client.CloseStatus == WebSocketCloseStatus.NormalClosure, "return");
            client.Abort();
            await Ended(server);
        }
    }

    static async Task Cancels()
    {
        int canceled = 0, lost = 0;
        using var server = Serve(async socket =>
        {
            string? mode = await Receive(socket);
            using var timeout = new CancellationTokenSource(mode == "wait" ? 5000 : 50);
            try
            {
                // A client that stops reading fills the socket, and then a send waits.
                if (mode == "send") while (true) await socket.SendAsync(new byte[60_000].AsMemory(), WebSocketMessageType.Binary, true, timeout.Token);
                await socket.ReceiveAsync(new byte[1].AsMemory(), timeout.Token);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref canceled);
                // A token that is already cancelled when the call starts leaves the socket open.
                Check(mode == "send" || socket.State == WebSocketState.Aborted, "state after a cancel");
                // Then a polite close would wait for the client that stopped reading.
                if (mode == "send") socket.Abort();
            }
            catch (WebSocketException) { Interlocked.Increment(ref lost); throw; }
        });
        using var receiver = await Connect(server);
        using var sender = await Connect(server);
        var leaver = await Connect(server);
        await Send(receiver, "receive");
        await Send(sender, "send");
        await Send(leaver, "wait");
        await Task.Delay(20);
        leaver.Abort();
        await Ended(server);
        for (int i = 0; i < 500 && canceled + lost < 3; i++) await Task.Delay(10);
        Check(canceled == 2 && lost == 1, $"canceled {canceled} lost {lost}");
    }

    static async Task Faults()
    {
        using var server = Serve(async socket => { await Receive(socket); throw new FormatException(); });
        using var client = await Connect(server);
        await Send(client, "x");
        try { await Receive(client); throw new Exception("WebSocket apps: a fault closed politely"); }
        catch (WebSocketException) { }
        await Ended(server, faults: 1);
    }

    // Empty messages still take memory, so they must stop the reads too.
    static async Task Floods()
    {
        const int Messages = 2_000_000;
        var release = new TaskCompletionSource();
        var received = new TaskCompletionSource<int>();
        using var server = Serve(async socket =>
        {
            await release.Task;
            int count = 0;
            while ((await socket.ReceiveAsync(Memory<byte>.Empty, default)).MessageType != WebSocketMessageType.Close) count++;
            received.SetResult(count);
        });
        using var client = new Socket(SocketType.Stream, ProtocolType.Tcp) { SendBufferSize = 64 * 1024 };
        await client.ConnectAsync(IPAddress.Loopback, server.Port);
        await client.SendAsync(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: x\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
            "Sec-WebSocket-Version: 13\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n"));
        Check(await client.ReceiveAsync(new byte[1024]) > 0, "upgrade");
        var frames = new byte[6 * (Messages + 1)];
        for (int i = 0; i < Messages; i++) (frames[i * 6], frames[i * 6 + 1]) = (0x82, 0x80);
        (frames[^6], frames[^5]) = (0x88, 0x80);
        var sending = Task.Run(async () =>
        {
            // In pieces: Windows takes a single send of any size without waiting.
            for (int at = 0; at < frames.Length;) at += await client.SendAsync(frames.AsMemory(at, Math.Min(16 * 1024, frames.Length - at)));
        });
        Check(await Task.WhenAny(sending, Task.Delay(1500)) != sending, "an app that is not reading did not slow the client down");
        release.SetResult();
        await sending;
        Check(await received.Task == Messages, "messages after a flood");
    }
}
