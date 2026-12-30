using Rill;
using Rill.Async;

namespace Lab;

// The same parsers, buffers and idle timeout as the inline protocols. Only the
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
            "ping" => Ping,
            "hop" => Hop,
            "hop-source" => HopSource,
            "delay" => Delay,
            "task" => TaskHop,
            _ => throw new ArgumentException("Unknown protocol")
        };
        return new(options, () => AsyncState.Create(handler, options.MaxResponseBytes));
    }

    // async passes no token. async-token passes one that never fires, which shows the
    // cost of registering. async-timed also restarts the idle timeout at each request.
    static CancellationTokenSource? NewTimeout() =>
        Environment.GetEnvironmentVariable("RILL_API") is "async-timed" or "async-token" ? new() : null;

    static void Reset(CancellationTokenSource? timeout)
    {
        if (ProtocolDriver.Timed) timeout?.CancelAfter(Idle);
    }

    internal static Task Ping(AsyncConnection c) => Ping(c, NewTimeout(), ProtocolDriver.Timed);

    // AsyncCostLab chooses the timeout itself, so all three cases run in one process.
    internal static async Task Ping(AsyncConnection c, CancellationTokenSource? source, bool restart)
    {
        using var timeout = source;
        var token = timeout?.Token ?? default;
        var reply = new byte[PingProtocol.Bytes];
        if (restart) timeout?.CancelAfter(Idle);
        while (await c.ReadAsync(token))
        {
            if (!Take(c, reply, null)) continue;
            if (restart) timeout?.CancelAfter(Idle);
            await c.WriteAsync(reply, token);
        }
    }

    static bool Take(AsyncConnection c, byte[] reply, CancellationTokenSource? timeout)
    {
        if (c.Input.Length < reply.Length) return false;
        c.Input[..reply.Length].CopyTo(reply);
        c.Consume(reply.Length);
        Reset(timeout);
        return true;
    }

    // Wait for work that finishes on the thread pool, without allocating for it.
    static async Task Hop(AsyncConnection c)
    {
        using var timeout = NewTimeout();
        var token = timeout?.Token ?? default;
        var reply = new byte[PingProtocol.Bytes];
        var hop = new PoolHop();
        Reset(timeout);
        while (await c.ReadAsync(token))
        {
            if (!Take(c, reply, timeout)) continue;
            await hop.Run();
            await c.WriteAsync(reply, token);
        }
    }

    // The same wait on a source that posts without allocating.
    static async Task HopSource(AsyncConnection c)
    {
        using var timeout = NewTimeout();
        var token = timeout?.Token ?? default;
        var reply = new byte[PingProtocol.Bytes];
        var hop = new PoolSource();
        Reset(timeout);
        while (await c.ReadAsync(token))
        {
            if (!Take(c, reply, timeout)) continue;
            await hop.Run();
            await c.WriteAsync(reply, token);
        }
    }

    // A pause long enough that a pipelining client always sends during it.
    static async Task Delay(AsyncConnection c)
    {
        using var timeout = NewTimeout();
        var token = timeout?.Token ?? default;
        var reply = new byte[PingProtocol.Bytes];
        Reset(timeout);
        while (await c.ReadAsync(token))
        {
            if (!Take(c, reply, timeout)) continue;
            await c.DelayAsync(DelayProtocol.Wait, token);
            await c.WriteAsync(reply, token);
        }
    }

    // The same wait written the way an application would.
    static async Task TaskHop(AsyncConnection c)
    {
        using var timeout = NewTimeout();
        var token = timeout?.Token ?? default;
        var reply = new byte[PingProtocol.Bytes];
        Reset(timeout);
        while (await c.ReadAsync(token))
        {
            if (!Take(c, reply, timeout)) continue;
            await Task.Run(static () => { });
            await c.WriteAsync(reply, token);
        }
    }

    static async Task Http(AsyncConnection c)
    {
        using var timeout = NewTimeout();
        var token = timeout?.Token ?? default;
        var state = new HttpState();
        Reset(timeout);
        while (await c.ReadAsync(token))
        {
            var reply = state.Parse(c.Input);
            if (reply.Consumed == 0) continue;
            c.Consume(reply.Consumed);
            Reset(timeout);
            await c.WriteAsync(reply.Output, token);
            if (reply.Close) return;
        }
    }

    static async Task Redis(AsyncConnection c)
    {
        using var timeout = NewTimeout();
        var token = timeout?.Token ?? default;
        var output = new byte[Cache.Batch * Cache.ResponseSize];
        Reset(timeout);
        while (await c.ReadAsync(token))
        {
            int used = Cache.Fill(c.Input, output, out int written);
            if (used < 0) { c.Abort(); return; }
            if (used == 0) continue;
            c.Consume(used);
            Reset(timeout);
            await c.WriteAsync(output.AsMemory(0, written), token);
        }
    }

    static async Task WebSocket(AsyncConnection c)
    {
        using var timeout = NewTimeout();
        var token = timeout?.Token ?? default;
        var state = new RealtimeState();
        Reset(timeout);
        try
        {
            while (await c.ReadAsync(token))
            {
                var reply = state.Read(c.Input);
                if (reply.Consumed == 0) continue;
                c.Consume(reply.Consumed);
                Reset(timeout);
                if (reply.Length != 0)
                {
                    await c.WriteAsync(state.Buffer.AsMemory(0, reply.Length), token);
                    state.Written();
                }
                if (reply.Close) return;
            }
        }
        finally { state.Close(); }
    }
}
