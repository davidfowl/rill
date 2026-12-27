namespace Rill.Samples;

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

internal static class Cache
{
    public const int Batch = 16, ValueSize = 64, ResponseSize = 71;
    // Cache the encoded records contiguously. One copy per GET. Only the
    // pipeline assembly buffer is session-owned.
    static readonly byte[] Store = MakeStore();
    internal static ReadOnlySpan<byte> Records => Store;
    static byte[] MakeStore()
    {
        var store = new byte[1000 * ResponseSize];
        for (int k = 0; k < 1000; k++)
        {
            var record = store.AsSpan(k * ResponseSize, ResponseSize);
            "$64\r\n"u8.CopyTo(record);
            new Random(k + 1).NextBytes(record.Slice(5, ValueSize));
            "\r\n"u8.CopyTo(record[(5 + ValueSize)..]);
        }
        return store;
    }

    internal static Reply Parse(ReadOnlySpan<byte> input, byte[] reply)
    {
        int used = Fill(input, reply, out int written);
        return used < 0 ? Reply.Abort : used == 0 ? Reply.More : new(used, reply.AsMemory(0, written));
    }

    internal static int Fill(ReadOnlySpan<byte> input, byte[] reply, out int written)
    {
        ReadOnlySpan<byte> prefix = "*2\r\n$3\r\nGET\r\n$3\r\n"u8;
        int frame = prefix.Length + 5, used = 0;
        written = 0;
        while (input.Length >= frame && written < reply.Length)
        {
            var key = input.Slice(prefix.Length, 3);
            if (!input.StartsWith(prefix) || !input[(frame - 2)..].StartsWith("\r\n"u8) ||
                key.IndexOfAnyExceptInRange((byte)'0', (byte)'9') >= 0) return -1;
            int index = (key[0] - 48) * 100 + (key[1] - 48) * 10 + key[2] - 48;
            Store.AsSpan(index * ResponseSize, ResponseSize).CopyTo(reply.AsSpan(written));
            written += ResponseSize;
            used += frame;
            input = input[frame..];
        }
        return used;
    }
}
