using System.Security.Cryptography;
using System.Text;
using Rill;

namespace Lab;

// Compatibility adapters. All servers share the parsers in samples.
internal sealed class ObjectSession : ISession, IProtocol
{
    HttpState state;
    public void OnOpen(ref ConnectionContext c)
    {
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public void OnTimer(ref ConnectionContext c, int timerId) => c.Abort();
    public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => ProtocolDriver.Apply(ref c, state.Parse(input));
    public Reply Receive(ReadOnlySpan<byte> input) => state.Parse(input);
}

internal sealed class CacheSession : ISession, IProtocol
{
    readonly byte[] reply = new byte[Cache.Batch * Cache.ResponseSize];
    public void OnOpen(ref ConnectionContext c)
    {
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public void OnTimer(ref ConnectionContext c, int timerId) => c.Abort();
    public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => ProtocolDriver.Apply(ref c, Cache.Parse(input, reply));
    public Reply Receive(ReadOnlySpan<byte> input) => Cache.Parse(input, reply);
}

internal sealed class Realtime : ISession, IProtocol, IDisposable
{
    RealtimeState state = new();
    public static string Accept(string nonce) => Convert.ToBase64String(SHA1.HashData(
        Encoding.ASCII.GetBytes(nonce + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));

    public void OnOpen(ref ConnectionContext c)
    {
        if (ProtocolDriver.Timed) ProtocolDriver.Reset(ref c);
    }
    public void OnTimer(ref ConnectionContext c, int timerId) => c.Abort();
    public void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input) => ProtocolDriver.Apply(ref c, state.Parse(input));
    public Reply Receive(ReadOnlySpan<byte> input) => state.Parse(input);
    public void OnWritable(ref ConnectionContext c) => state.Written();
    public void Dispose() => state.Close();
}
