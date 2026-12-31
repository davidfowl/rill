using System.Buffers.Binary;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text;
using Rill.Async;

namespace Rill.Samples;

/// <summary>What runs underneath. An app behaves the same on all of them.</summary>
public enum WebSocketLayers
{
    /// <summary>callback -> WebSocket -> async, with a hand-written handoff. The fastest.</summary>
    Callbacks,
    /// <summary>callback -> WebSocket -> channel -> async.</summary>
    Channels,
    /// <summary>callback -> async -> WebSocket, on Rill.Async.</summary>
    RillAsync
}

/// <summary>Runs one handler for each client on the thread pool. The handler gets an ordinary
/// System.Net.WebSockets.WebSocket. When it returns, the connection closes. An exception
/// closes the connection and counts in Stats.Faults, except when the client left.</summary>
public sealed class WebSocketServer : IDisposable
{
    readonly IServer server;

    public WebSocketServer(Func<WebSocket, Task> handler, Options? options = null, WebSocketLayers layers = WebSocketLayers.Callbacks)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Func<IMessageSocket, Task> run = inner => Run(handler, inner);
        server = layers switch
        {
            WebSocketLayers.Callbacks => new OnCallbacks<MessageProtocol, MessageState>(new(options, () => new(new(run, HandlerThread.Pool)))),
            WebSocketLayers.Channels => new OnCallbacks<ChannelProtocol, ChannelState>(new(options, () => new(new(run)))),
            WebSocketLayers.RillAsync => new OnRillAsync(new(c => AsyncMessageSocket.Run(c, run), options)),
            _ => throw new ArgumentOutOfRangeException(nameof(layers))
        };
    }

    interface IServer : IDisposable { int Port { get; } Statistics Stats { get; } }
    sealed class OnCallbacks<TProtocol, TState>(Server<TProtocol, TState> server) : IServer
        where TProtocol : struct, IProtocol<TState> where TState : struct
    {
        public int Port => server.Port;
        public Statistics Stats => server.Stats;
        public void Dispose() => server.Dispose();
    }
    sealed class OnRillAsync(AsyncServer server) : IServer
    {
        public int Port => server.Port;
        public Statistics Stats => server.Stats;
        public void Dispose() => server.Dispose();
    }

    public int Port => server.Port;
    public Statistics Stats => server.Stats;
    public void Dispose() => server.Dispose();

    static async Task Run(Func<WebSocket, Task> handler, IMessageSocket inner)
    {
        var socket = new RillWebSocket(inner);
        try { await handler(socket); }
        catch (Exception ex) when (socket.State == WebSocketState.Aborted && ex is (WebSocketException or OperationCanceledException)) { }
    }
}

// The standard WebSocket contract on top of either layer below. As in .NET's own
// implementation, cancelling an operation that is waiting aborts the connection, and
// overlapping sends take turns.
internal sealed class RillWebSocket(IMessageSocket socket) : WebSocket
{
    readonly SemaphoreSlim sending = new(1, 1);
    WebSocketMessage message;
    int read;
    bool partial, continuing;
    volatile bool received, sent, aborted, disposed;
    WebSocketCloseStatus? closeStatus;
    string? closeDescription;

    public override WebSocketCloseStatus? CloseStatus => closeStatus;
    public override string? CloseStatusDescription => closeDescription;
    public override string? SubProtocol => null;
    public override WebSocketState State => aborted ? WebSocketState.Aborted
        : received && sent ? WebSocketState.Closed
        : received ? WebSocketState.CloseReceived
        : sent ? WebSocketState.CloseSent : WebSocketState.Open;

    // ---- receive

    public override ValueTask<ValueWebSocketReceiveResult> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (received || aborted || disposed) return ValueTask.FromException<ValueWebSocketReceiveResult>(Invalid());
        if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<ValueWebSocketReceiveResult>(cancellationToken);
        if (partial) return new(Copy(buffer.Span));
        var next = socket.ReceiveAsync();
        if (!next.IsCompletedSuccessfully) return Wait(next, buffer, cancellationToken);
        message = next.Result;
        return message.Closed ? Ended() : new(Copy(buffer.Span));
    }

    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
    async ValueTask<ValueWebSocketReceiveResult> Wait(ValueTask<WebSocketMessage> next, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        using (AbortOn(cancellationToken)) message = await next.ConfigureAwait(false);
        if (message.Closed && aborted) cancellationToken.ThrowIfCancellationRequested();
        return message.Closed ? await Ended().ConfigureAwait(false) : Copy(buffer.Span);
    }

    // A message larger than the buffer takes several receives.
    ValueWebSocketReceiveResult Copy(Span<byte> buffer)
    {
        var rest = message.Data.Span[read..];
        int count = Math.Min(rest.Length, buffer.Length);
        rest[..count].CopyTo(buffer);
        partial = count < rest.Length;
        read = partial ? read + count : 0;
        return new(count, message.Type == Opcode.Text ? WebSocketMessageType.Text : WebSocketMessageType.Binary, !partial);
    }

    ValueTask<ValueWebSocketReceiveResult> Ended()
    {
        if (socket.PeerClose is not { } payload)
        {
            aborted = true;
            return ValueTask.FromException<ValueWebSocketReceiveResult>(Lost());
        }
        closeStatus = payload.Length < 2 ? WebSocketCloseStatus.Empty : (WebSocketCloseStatus)BinaryPrimitives.ReadUInt16BigEndian(payload);
        closeDescription = payload.Length < 2 ? "" : Encoding.UTF8.GetString(payload.AsSpan(2));
        received = true;
        return new(new ValueWebSocketReceiveResult(0, WebSocketMessageType.Close, true));
    }

    // ---- send

    public override ValueTask SendAsync(ReadOnlyMemory<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
    {
        if (messageType is not (WebSocketMessageType.Text or WebSocketMessageType.Binary)) throw new ArgumentOutOfRangeException(nameof(messageType));
        if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
        if (!sending.Wait(0, CancellationToken.None)) return SendLater(buffer, messageType, endOfMessage, cancellationToken);
        if (sent || aborted || disposed)
        {
            sending.Release();
            return ValueTask.FromException(Invalid());
        }
        var flush = Send(buffer.Span, messageType, endOfMessage);
        if (!flush.IsCompletedSuccessfully) return Finish(flush, cancellationToken);
        flush.GetAwaiter().GetResult();
        sending.Release();
        return default;
    }

    async ValueTask SendLater(ReadOnlyMemory<byte> buffer, WebSocketMessageType type, bool end, CancellationToken cancellationToken)
    {
        await sending.WaitAsync(cancellationToken).ConfigureAwait(false);
        if (sent || aborted || disposed)
        {
            sending.Release();
            throw Invalid();
        }
        await Finish(Send(buffer.Span, type, end), cancellationToken).ConfigureAwait(false);
    }

    ValueTask Send(ReadOnlySpan<byte> data, WebSocketMessageType type, bool end)
    {
        var code = continuing ? Opcode.Continue : type == WebSocketMessageType.Text ? Opcode.Text : Opcode.Binary;
        continuing = !end;
        socket.Write(code, data, end);
        return socket.FlushAsync();
    }

    // Holds the send lock until the flush ends.
    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]
    async ValueTask Finish(ValueTask flush, CancellationToken cancellationToken)
    {
        try { using (AbortOn(cancellationToken)) await flush.ConfigureAwait(false); }
        catch (WebSocketClosedException)
        {
            if (aborted) cancellationToken.ThrowIfCancellationRequested();
            aborted = true;
            throw Lost();
        }
        finally { sending.Release(); }
    }

    // ---- close

    public override async Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
    {
        await sending.WaitAsync(cancellationToken).ConfigureAwait(false);
        if (sent || aborted || disposed)
        {
            sending.Release();
            throw Invalid();
        }
        byte[] text = Encoding.UTF8.GetBytes(statusDescription ?? "");
        if (text.Length > WebSocketFrame.MaxShortPayload - 2)
        {
            sending.Release();
            throw new ArgumentException("The description is too long.", nameof(statusDescription));
        }
        var payload = new byte[2 + text.Length];
        BinaryPrimitives.WriteUInt16BigEndian(payload, (ushort)closeStatus);
        text.CopyTo(payload, 2);
        sent = socket.CloseWritten = true;
        socket.Write(Opcode.Close, closeStatus == WebSocketCloseStatus.Empty ? default : payload);
        await Finish(socket.FlushAsync(), cancellationToken).ConfigureAwait(false);
    }

    public override async Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
    {
        if (!sent) await CloseOutputAsync(closeStatus, statusDescription, cancellationToken).ConfigureAwait(false);
        var rest = new byte[256];
        while (!received) await ReceiveAsync(rest.AsMemory(), cancellationToken).ConfigureAwait(false);
    }

    public override void Abort()
    {
        aborted = true;
        socket.Abort();
    }

    public override void Dispose()
    {
        if (disposed) return;
        if (State != WebSocketState.Closed) Abort();
        disposed = true;
    }

    CancellationTokenRegistration AbortOn(CancellationToken token) =>
        token.UnsafeRegister(static state => ((RillWebSocket)state!).Abort(), this);

    Exception Invalid() => disposed ? new ObjectDisposedException(nameof(WebSocket))
        : new WebSocketException(aborted ? WebSocketError.ConnectionClosedPrematurely : WebSocketError.InvalidState);
    static WebSocketException Lost() => new(WebSocketError.ConnectionClosedPrematurely);

    // ---- the older overloads

    public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
    {
        var result = await ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
        return result.MessageType == WebSocketMessageType.Close
            ? new(0, WebSocketMessageType.Close, true, closeStatus, closeDescription)
            : new(result.Count, result.MessageType, result.EndOfMessage);
    }

    public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken) =>
        SendAsync((ReadOnlyMemory<byte>)buffer, messageType, endOfMessage, cancellationToken).AsTask();
}
