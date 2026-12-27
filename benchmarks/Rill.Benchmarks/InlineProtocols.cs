using Rill;

namespace Lab;

internal struct SharedHttpState(SharedPayload response)
{
    internal readonly SharedPayload Response = response;
    internal HttpState Request;
}

internal readonly struct SharedHttpProtocol : IProtocol<SharedHttpState>
{
    public static void OnRead(ref ConnectionContext c, ref SharedHttpState state, ReadOnlySpan<byte> input)
    {
        var frame = state.Request.Parse(input);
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

// The cache sample uses the common Reply adapter. This experiment keeps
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
