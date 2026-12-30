using Rill;
using Rill.Async;

namespace Lab;

// The same parsers, buffers and idle deadline as the inline protocols. Only the
// application model differs, so a paired run measures the async layer.
internal static class AsyncHandlers
{
    static readonly TimeSpan Idle = int.TryParse(Environment.GetEnvironmentVariable("RILL_IDLE_MS"), out int ms) && ms > 0
        ? TimeSpan.FromMilliseconds(ms) : TimeSpan.FromMinutes(5);

    internal static Server<AsyncProtocol, AsyncState> Start(string work, Options options)
    {
        Func<AsyncConnection, Task> handler = work switch
        {
            "http" => Http,
            "redis" => Redis,
            "ws" => WebSocket,
            _ => throw new ArgumentException("Unknown protocol")
        };
        return new(options, () => AsyncState.Create(handler, options.MaxResponseBytes));
    }

    static void Reset(AsyncConnection c)
    {
        if (ProtocolDriver.Timed) c.SetDeadline(Idle);
    }

    static async Task Http(AsyncConnection c)
    {
        var state = new HttpState();
        Reset(c);
        while (await c.ReadAsync())
        {
            var reply = state.Parse(c.Input);
            if (reply.Consumed == 0) continue;
            c.Consume(reply.Consumed);
            Reset(c);
            await c.WriteAsync(reply.Output);
            if (reply.Close) return;
        }
    }

    static async Task Redis(AsyncConnection c)
    {
        var output = new byte[Cache.Batch * Cache.ResponseSize];
        Reset(c);
        while (await c.ReadAsync())
        {
            int used = Cache.Fill(c.Input, output, out int written);
            if (used < 0) { c.Abort(); return; }
            if (used == 0) continue;
            c.Consume(used);
            Reset(c);
            await c.WriteAsync(output.AsMemory(0, written));
        }
    }

    static async Task WebSocket(AsyncConnection c)
    {
        var state = new RealtimeState();
        Reset(c);
        try
        {
            while (await c.ReadAsync())
            {
                var reply = state.Read(c.Input);
                if (reply.Consumed == 0) continue;
                c.Consume(reply.Consumed);
                Reset(c);
                if (reply.Length != 0)
                {
                    await c.WriteAsync(state.Buffer.AsMemory(0, reply.Length));
                    state.Written();
                }
                if (reply.Close) return;
            }
        }
        finally { state.Close(); }
    }
}
