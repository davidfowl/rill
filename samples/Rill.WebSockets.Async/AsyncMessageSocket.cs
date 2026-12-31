using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text.Unicode;
using System.Threading.Channels;
using Rill.Async;

namespace Rill.Samples;

// callback -> async -> WebSocket. Ordinary async code on Rill.Async. A Rill.Async connection
// can only be used on its own worker, and the application runs on the thread pool, so a read
// loop and a write loop stay with the connection and two channels join them to the app.
internal sealed class AsyncMessageSocket(AsyncConnection c) : IMessageSocket
{
    const int Prefix = sizeof(int) + 1; // Length and type before each message in a batch.
    static readonly BoundedChannelOptions onePending = new(1) { SingleReader = true, SingleWriter = true };
    static readonly BoundedChannelOptions fewPending = new(8) { SingleReader = true };

    // Each item owns a pooled array, and passes it on with the item.
    readonly Channel<FrameBuffer> incoming = Channel.CreateBounded<FrameBuffer>(onePending);
    readonly Channel<FrameBuffer> outgoing = Channel.CreateBounded<FrameBuffer>(fewPending);
    readonly CancellationTokenSource stopReading = new(), abort = new();

    // The app's side.
    FrameBuffer reading, output;
    // The connection's side.
    FrameBuffer fragments;
    Opcode type;
    bool fragmented;
    byte[]? closeReply;

    public byte[]? PeerClose { get; private set; }
    public bool CloseWritten { get; set; }

    internal static async Task Run(AsyncConnection c, Func<IMessageSocket, Task> handler)
    {
        if (!await Upgrade(c)) return;
        var socket = new AsyncMessageSocket(c);
        // Both loops run on the connection's worker. A read and a write can overlap.
        var writes = socket.WriteLoop();
        var reads = socket.ReadLoop();
        try
        {
            await Task.Run(() => socket.RunApp(handler)).WaitAsync(socket.abort.Token);
            await reads;
            await writes;
        }
        catch (OperationCanceledException) when (socket.abort.IsCancellationRequested) { c.Abort(); }
        finally { socket.outgoing.Writer.TryComplete(); }
    }

    static async Task<bool> Upgrade(AsyncConnection c)
    {
        while (await c.ReadAsync())
        {
            int used = WebSocketWire.Upgrade(c.Input, out var reply, out bool open);
            if (used == 0) continue;
            c.Consume(used);
            await c.WriteAsync(reply);
            return open;
        }
        return false;
    }

    // ---- on the thread pool

    async Task RunApp(Func<IMessageSocket, Task> handler)
    {
        try
        {
            await handler(this);
            if (!CloseWritten)
            {
                if (closeReply != null) closeReply.CopyTo(output.Append(closeReply.Length));
                else output.AppendClose(1000);
            }
            await FlushAsync();
        }
        catch (WebSocketClosedException) { }
        finally
        {
            outgoing.Writer.TryComplete();
            stopReading.Cancel();
            reading.Release();
            output.Release();
        }
    }

    public ValueTask<WebSocketMessage> ReceiveAsync()
    {
        if (TryRead(out var message)) return new(message);
        reading.Release();
        if (!incoming.Reader.TryRead(out reading)) return Wait();
        TryRead(out message);
        return new(message);
    }

    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
    async ValueTask<WebSocketMessage> Wait()
    {
        WebSocketMessage message = default;
        if (await incoming.Reader.WaitToReadAsync() && incoming.Reader.TryRead(out reading)) TryRead(out message);
        return message;
    }

    bool TryRead(out WebSocketMessage message)
    {
        message = default;
        if (reading.Length == 0) return false;
        int length = BinaryPrimitives.ReadInt32LittleEndian(reading.Data);
        message = new((Opcode)reading.Data[sizeof(int)], reading.Memory.Slice(Prefix, length));
        reading.Start += Prefix + length;
        return true;
    }

    public void Write(Opcode kind, ReadOnlySpan<byte> data, bool final = true) => output.AppendFrame(kind, data, final: final);

    public ValueTask FlushAsync()
    {
        if (output.Length == 0) return default;
        var frames = output;
        output = default;
        return outgoing.Writer.TryWrite(frames) ? default : WaitToWrite(frames);
    }

    async ValueTask WaitToWrite(FrameBuffer frames)
    {
        try { await outgoing.Writer.WriteAsync(frames); }
        catch (ChannelClosedException)
        {
            frames.Release();
            throw new WebSocketClosedException();
        }
    }

    public void Abort() => abort.Cancel();

    // ---- on the connection's worker

    async Task WriteLoop()
    {
        var frames = new FrameBuffer();
        try
        {
            while (await outgoing.Reader.WaitToReadAsync())
            {
                // Send everything that is waiting in one write.
                while (frames.Length < WebSocketWire.Window && outgoing.Reader.TryRead(out var next))
                {
                    if (frames.Length == 0) { frames.Release(); frames = next; continue; }
                    next.Data.CopyTo(frames.Append(next.Length));
                    next.Release();
                }
                await c.WriteAsync(frames.Memory, abort.Token);
                frames.Release();
            }
        }
        catch (Exception ex) when (ex is ConnectionClosedException or OperationCanceledException) { }
        finally
        {
            outgoing.Writer.TryComplete();
            while (outgoing.Reader.TryRead(out var unsent)) unsent.Release();
            frames.Release();
        }
    }

    async Task ReadLoop()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(stopReading.Token, abort.Token);
        try
        {
            while (closeReply == null && await c.ReadAsync(stop.Token))
            {
                FrameBuffer batch = default, replies = default;
                c.Consume(Parse(c.Input, ref batch, ref replies));
                // The input is gone after these waits. Rill.Async offers the rest again.
                if (replies.Length != 0) await outgoing.Writer.WriteAsync(replies, stop.Token);
                if (batch.Length != 0) await incoming.Writer.WriteAsync(batch, stop.Token);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ChannelClosedException) { }
        finally
        {
            fragments.Release();
            incoming.Writer.TryComplete();
        }
    }

    int Parse(ReadOnlySpan<byte> input, ref FrameBuffer batch, ref FrameBuffer replies)
    {
        int at = 0;
        while (closeReply == null && batch.Length < WebSocketWire.Window)
        {
            var rest = input[at..];
            int error = WebSocketFrame.Read(rest, false, out var frame);
            int end = frame.Header + frame.Length;
            if (error == 0 && (frame.Header == 0 || rest.Length < end)) return at;
            var payload = error == 0 ? rest[frame.Header..end] : default;
            at += end;
            if (error == 0) error = Accept(frame, payload, ref batch, ref replies);
            if (error == 0) continue;
            var close = new FrameBuffer();
            close.AppendClose(error);
            closeReply = close.Data.ToArray();
            close.Release();
            return input.Length;
        }
        return at;
    }

    int Accept(in WebSocketFrame frame, ReadOnlySpan<byte> payload, ref FrameBuffer batch, ref FrameBuffer replies)
    {
        if (frame.Code == Opcode.Ping) replies.AppendFrame(Opcode.Pong, payload, frame.Mask);
        if (frame.Code == Opcode.Close)
        {
            // Goes out after the app has answered the messages before it.
            var close = new FrameBuffer();
            close.AppendFrame(Opcode.Close, payload, frame.Mask);
            PeerClose = close.Data[2..].ToArray();
            closeReply = close.Data.ToArray();
            close.Release();
        }
        if (frame.Code >= Opcode.Close) return 0;
        if ((frame.Code == Opcode.Continue) != fragmented) return 1002;
        if (!fragmented) type = frame.Code;
        if (fragments.Length + payload.Length > WebSocketWire.MaxMessage) return 1009;
        if (fragmented || !frame.Final)
        {
            WebSocketFrame.Decode(payload, fragments.Append(payload.Length), frame.Mask);
            fragmented = !frame.Final;
            if (fragmented) return 0;
            var whole = Entry(ref batch, fragments.Length);
            fragments.Data.CopyTo(whole);
            fragments.Release();
            return Check(ref batch, whole);
        }
        var entry = Entry(ref batch, payload.Length);
        WebSocketFrame.Decode(payload, entry, frame.Mask);
        return Check(ref batch, entry);
    }

    Span<byte> Entry(ref FrameBuffer batch, int length)
    {
        var entry = batch.Append(Prefix + length);
        BinaryPrimitives.WriteInt32LittleEndian(entry, length);
        entry[sizeof(int)] = (byte)type;
        return entry[Prefix..];
    }

    int Check(ref FrameBuffer batch, ReadOnlySpan<byte> entry)
    {
        if (type != Opcode.Text || Utf8.IsValid(entry)) return 0;
        batch.End -= Prefix + entry.Length;
        return 1007;
    }
}
