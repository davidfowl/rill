namespace Rill.Samples;

// What RillWebSocket needs from the layer below. Each order of the layers has its own
// implementation, so the application above cannot tell which one it is running on.
internal interface IMessageSocket
{
    /// <summary>The client's close payload. Null if the input ended in another way.</summary>
    byte[]? PeerClose { get; }
    /// <summary>Set by a handler that has written its own close frame.</summary>
    bool CloseWritten { get; set; }
    /// <summary>Wait for a message. The last one is no longer valid after this call.</summary>
    ValueTask<WebSocketMessage> ReceiveAsync();
    /// <summary>Add a frame to the output for the next flush. The data is copied.</summary>
    void Write(Opcode kind, ReadOnlySpan<byte> data, bool final = true);
    ValueTask FlushAsync();
    void Abort();
}
