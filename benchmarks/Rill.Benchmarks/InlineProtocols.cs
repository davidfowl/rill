using Rill;

namespace Lab;

// Same parsers and buffers as the object callbacks. The worker owns state in
// the connection slot, including any references to managed output buffers.
internal struct HttpState { }

internal readonly record struct SharedHttpState(SharedPayload Response);

internal readonly struct SharedHttpProtocol : IProtocol<SharedHttpState>
{
    public static void OnRead(ref ConnectionContext c, ref SharedHttpState state, ReadOnlySpan<byte> input)
    {
        var frame = Objects.Parse(input);
        if (!frame.Output.Equals(Objects.Response.AsMemory()))
        {
            ProtocolDriver.Apply(ref c, frame);
            return;
        }
        c.Consume(frame.Consumed);
        c.WriteShared(state.Response, 0, state.Response.Length);
        if (frame.Close) c.Close();
    }
}

internal readonly struct HttpProtocol : IProtocol<HttpState>
{
    public static void OnOpen(ref ConnectionContext c, ref HttpState state)
    {
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }

    public static void OnRead(ref ConnectionContext c, ref HttpState state, ReadOnlySpan<byte> input) =>
        ProtocolDriver.Apply(ref c, Objects.Parse(input));

    public static void OnTimer(ref ConnectionContext c, ref HttpState state, int id) => c.Abort();
}

internal struct CacheState
{
    public byte[] Reply;
}

internal readonly struct CacheProtocol : IProtocol<CacheState>
{
    public static void OnOpen(ref ConnectionContext c, ref CacheState state)
    {
        state.Reply = new byte[Cache.Batch * Cache.ResponseSize];
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }

    public static void OnRead(ref ConnectionContext c, ref CacheState state, ReadOnlySpan<byte> input) =>
        ProtocolDriver.Apply(ref c, Cache.Parse(input, state.Reply));

    public static void OnTimer(ref ConnectionContext c, ref CacheState state, int id) => c.Abort();
}

internal readonly struct WebSocketProtocol : IProtocol<RealtimeState>
{
    public static void OnOpen(ref ConnectionContext c, ref RealtimeState state)
    {
        state = new RealtimeState();
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }

    public static void OnRead(ref ConnectionContext c, ref RealtimeState state, ReadOnlySpan<byte> input) =>
        ProtocolDriver.Apply(ref c, state.Parse(input));

    public static void OnTimer(ref ConnectionContext c, ref RealtimeState state, int id) => c.Abort();
}

// The control above uses the common Reply adapter. This experiment keeps
// the exact parser but returns offsets directly into the borrowed context.
internal readonly struct DirectCacheProtocol : IProtocol<CacheState>
{
    public static void OnOpen(ref ConnectionContext c, ref CacheState state) =>
        state.Reply = new byte[Cache.Batch * Cache.ResponseSize];

    public static void OnRead(ref ConnectionContext c, ref CacheState state, ReadOnlySpan<byte> input)
    {
        int used = Cache.Fill(input, state.Reply, out int written);
        if (used < 0) c.Abort();
        else if (used > 0)
        {
            c.Consume(used);
            c.Write(state.Reply.AsMemory(0, written));
        }
    }
}
