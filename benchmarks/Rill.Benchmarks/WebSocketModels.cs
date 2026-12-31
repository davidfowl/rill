using System.Diagnostics;
using Rill;
using Rill.Async;
using Rill.Samples;

namespace Lab;

// The same WebSocket echo with the layers stacked in different orders. Each stack has its
// own read loop, buffers and scheduling, tuned for that order. They share only the leaf
// functions below and in the sample: read a header, unmask, write a frame, upgrade.
// See docs/websocket-models.md.
internal static class WebSocketModels
{
    internal static readonly string[] Names =
        ["ws-callback", "ws-over-async", "ws-over-async-helper", "ws-over-async-pool", "async-over-ws", "async-over-ws-pool", "async-over-ws-direct",
            "ws-over-async-app", "async-over-ws-channel", "async-over-ws-channel-worker", "async-over-ws-app", "async-over-ws-app-direct"];

    internal static IServerControl Start(string model, Options options) => model switch
    {
        "ws-callback" => new Server<CallbackEcho, CallbackEchoState>(options),
        "ws-over-async" => OverAsync(options, StreamWebSocket.Echo),
        "ws-over-async-helper" => OverAsync(options, StreamWebSocket.HelperEcho),
        "ws-over-async-pool" => OverAsync(options, StreamWebSocket.PoolEcho),
        "ws-over-async-app" => OverAsync(options, c => AsyncMessageSocket.Run(c, AppEcho)),
        "async-over-ws-channel" => new Server<ChannelProtocol, ChannelState>(options, () => new(new(AppEcho))),
        // The same, with every send going through the worker.
        "async-over-ws-channel-worker" => new Server<ChannelProtocol, ChannelState>(options, () => new(new(AppEcho, sendFromCaller: false))),
        "async-over-ws" => AsyncOver(options, HandlerThread.Worker, Echo),
        "async-over-ws-pool" => AsyncOver(options, HandlerThread.Pool, Echo),
        "async-over-ws-direct" => AsyncOver(options, HandlerThread.Pool, Echo, Native.Write),
        "async-over-ws-app" => AsyncOver(options, HandlerThread.Pool, AppEcho),
        "async-over-ws-app-direct" => AsyncOver(options, HandlerThread.Pool, AppEcho, Native.Write),
        _ => throw new ArgumentException("Unknown WebSocket model")
    };

    static Server<AsyncProtocol, AsyncState> OverAsync(Options options, Func<AsyncConnection, Task> handler) =>
        new(options, () => AsyncState.Create(handler, options.MaxResponseBytes));
    static Server<MessageProtocol, MessageState> AsyncOver(Options options, HandlerThread thread, Func<MessageWebSocket, Task> handler, DirectSend? send = null) =>
        new(options, () => new(new(handler, thread, send)));

    static async Task Echo(MessageWebSocket socket)
    {
        while (true)
        {
            var message = await socket.ReceiveAsync();
            if (message.Closed) return;
            AppWork.Run();
            socket.Write(message.Type, message.Data.Span);
            await socket.FlushWhenIdleAsync();
        }
    }

    // What an application does with a System.Net.WebSockets.WebSocket: receive into its own
    // buffer, then await one send for each message.
    static async Task AppEcho(IMessageSocket socket)
    {
        var buffer = new byte[4096];
        while (true)
        {
            var message = await socket.ReceiveAsync();
            if (message.Closed) return;
            if (message.Data.Length > buffer.Length) buffer = new byte[message.Data.Length];
            message.Data.CopyTo(buffer);
            AppWork.Run();
            socket.Write(message.Type, buffer.AsSpan(0, message.Data.Length));
            await socket.FlushAsync();
        }
    }
}

// Work the application does for each message. RILL_WS_SPIN burns that many microseconds.
// RILL_WS_STALL blocks the thread for 5 ms on every Nth message, like a slow lock or file.
internal static class AppWork
{
    static readonly long spin = Setting("RILL_WS_SPIN") * Stopwatch.Frequency / 1_000_000;
    static readonly int stall = Setting("RILL_WS_STALL");
    static int messages;
    static int Setting(string name) => int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : 0;

    internal static void Run()
    {
        if (spin != 0)
        {
            long end = Stopwatch.GetTimestamp() + spin;
            while (Stopwatch.GetTimestamp() < end) { }
        }
        if (stall != 0 && Interlocked.Increment(ref messages) % stall == 0) Thread.Sleep(5);
    }
}
