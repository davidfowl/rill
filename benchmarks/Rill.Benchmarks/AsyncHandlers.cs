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
            "ping" => Ping,
            "hop" => Hop,
            "hop-source" => HopSource,
            "delay" => Delay,
            "task" => TaskHop,
            _ => throw new ArgumentException("Unknown protocol")
        };
        return new(options, () => AsyncState.Create(handler, options.MaxResponseBytes));
    }

    static void Reset(AsyncConnection c)
    {
        if (ProtocolDriver.Timed) c.SetDeadline(Idle);
    }

    internal static async Task Ping(AsyncConnection c)
    {
        var reply = new byte[PingProtocol.Bytes];
        Reset(c);
        while (await c.ReadAsync())
        {
            if (!Take(c, reply)) continue;
            await c.WriteAsync(reply);
        }
    }

    static bool Take(AsyncConnection c, byte[] reply)
    {
        if (c.Input.Length < reply.Length) return false;
        c.Input[..reply.Length].CopyTo(reply);
        c.Consume(reply.Length);
        Reset(c);
        return true;
    }

    // Wait for work that finishes on the thread pool, without allocating for it.
    static async Task Hop(AsyncConnection c)
    {
        var reply = new byte[PingProtocol.Bytes];
        var hop = new PoolHop();
        Reset(c);
        while (await c.ReadAsync())
        {
            if (!Take(c, reply)) continue;
            await hop.Run();
            await c.WriteAsync(reply);
        }
    }

    // The same wait on a source that posts without allocating.
    static async Task HopSource(AsyncConnection c)
    {
        var reply = new byte[PingProtocol.Bytes];
        var hop = new PoolSource();
        Reset(c);
        while (await c.ReadAsync())
        {
            if (!Take(c, reply)) continue;
            await hop.Run();
            await c.WriteAsync(reply);
        }
    }

    // A pause long enough that a pipelining client always sends during it.
    static async Task Delay(AsyncConnection c)
    {
        var reply = new byte[PingProtocol.Bytes];
        Reset(c);
        while (await c.ReadAsync())
        {
            if (!Take(c, reply)) continue;
            await c.DelayAsync(DelayProtocol.Wait);
            await c.WriteAsync(reply);
        }
    }

    // The same wait written the way an application would.
    static async Task TaskHop(AsyncConnection c)
    {
        var reply = new byte[PingProtocol.Bytes];
        Reset(c);
        while (await c.ReadAsync())
        {
            if (!Take(c, reply)) continue;
            await Task.Run(static () => { });
            await c.WriteAsync(reply);
        }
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
