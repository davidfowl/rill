using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text.Unicode;
using System.Threading.Channels;

namespace Rill.Samples;

internal readonly struct ChannelState(ChannelMessageSocket socket) { internal readonly ChannelMessageSocket Socket = socket; }

internal readonly struct ChannelProtocol : IProtocol<ChannelState>
{
    public static void OnOpen(ref ConnectionContext c, ref ChannelState s) => s.Socket.OnOpen(ref c);
    public static void OnRead(ref ConnectionContext c, ref ChannelState s, ReadOnlySpan<byte> input) => s.Socket.OnRead(ref c, input);
    public static void OnWritable(ref ConnectionContext c, ref ChannelState s) => s.Socket.OnWritable(ref c);
    public static void OnWake(ref ConnectionContext c, ref ChannelState s) => s.Socket.OnWake(ref c);
    public static void OnClose(ref ConnectionContext c, ref ChannelState s) => s.Socket.OnClose();
}

// callback -> WebSocket -> channel -> async. OnRead puts each message on a channel, which the
// app reads on the thread pool. Replies come back on a second channel, and a wake tells the
// worker to send whatever is on it.
internal sealed class ChannelMessageSocket(Func<IMessageSocket, Task> handler) : IMessageSocket
{
    // Each item owns a pooled array, and passes it on with the item.
    readonly record struct Item(Opcode Type, byte[] Array, int Length)
    {
        // What it holds in memory. An empty message counts too, or a client could queue any number.
        internal int Cost => 64 + Array.Length;
    }
    static readonly UnboundedChannelOptions anyPending = new() { SingleReader = true, SingleWriter = true };
    static readonly BoundedChannelOptions fewPending = new(8) { SingleReader = true, SingleWriter = true };

    readonly Channel<Item> incoming = Channel.CreateUnbounded<Item>(anyPending); // Limited by queued.
    readonly Channel<FrameBuffer> outgoing = Channel.CreateBounded<FrameBuffer>(fewPending);
    int queued, stalled, flushing;
    volatile bool aborted;
    ConnectionWaker waker;
    byte[]? closeReply; // Written before incoming completes.
    Exception? fault; // Written before outgoing completes.

    // The app's side.
    Item reading;
    FrameBuffer output;
    // The worker's side.
    FrameBuffer sending, control, fragments;
    Opcode type;
    bool open, fragmented, ended, writing;

    public byte[]? PeerClose { get; private set; }
    public bool CloseWritten { get; set; }

    // ---- on the thread pool

    async Task RunApp()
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
        catch (Exception ex) { fault = ex; }
        output.Release();
        Return(ref reading);
        while (incoming.Reader.TryRead(out var unread)) Return(ref unread);
        outgoing.Writer.TryComplete();
        waker.Wake();
    }

    static void Return(ref Item item)
    {
        if (item.Array != null) ArrayPool<byte>.Shared.Return(item.Array);
        item = default;
    }

    public ValueTask<WebSocketMessage> ReceiveAsync()
    {
        Return(ref reading);
        return incoming.Reader.TryRead(out var next) ? new(Take(next)) : Wait();
    }

    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
    async ValueTask<WebSocketMessage> Wait() =>
        await incoming.Reader.WaitToReadAsync() && incoming.Reader.TryRead(out var next) ? Take(next) : default;

    WebSocketMessage Take(in Item item)
    {
        reading = item;
        // The worker stopped reading because too much was queued. Let it go on.
        if (Interlocked.Add(ref queued, -item.Cost) <= WebSocketWire.Window / 2 && Volatile.Read(ref stalled) != 0 &&
            Interlocked.Exchange(ref stalled, 0) != 0) waker.Wake();
        return new(item.Type, item.Array.AsMemory(0, item.Length));
    }

    public void Write(Opcode kind, ReadOnlySpan<byte> data, bool final = true) => output.AppendFrame(kind, data, final: final);

    public ValueTask FlushAsync()
    {
        if (output.Length == 0) return default;
        var frames = output;
        output = default;
        if (!outgoing.Writer.TryWrite(frames)) return WaitToWrite(frames);
        RequestFlush();
        return default;
    }

    async ValueTask WaitToWrite(FrameBuffer frames)
    {
        try { await outgoing.Writer.WriteAsync(frames); }
        catch (ChannelClosedException)
        {
            frames.Release();
            throw new WebSocketClosedException();
        }
        RequestFlush();
    }

    // One wake covers every flush until the worker gets to it.
    void RequestFlush()
    {
        if (Interlocked.Exchange(ref flushing, 1) == 0) waker.Wake();
    }

    public void Abort()
    {
        aborted = true;
        waker.Wake();
    }

    // ---- on the worker

    internal void OnOpen(ref ConnectionContext c) => waker = c.GetWaker();

    internal void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
    {
        if (ended) { c.Consume(input.Length); return; } // Nothing after a close matters.
        if (!open)
        {
            int used = WebSocketWire.Upgrade(input, out var reply, out open);
            if (used == 0) return;
            c.Consume(used);
            writing = true;
            c.Write(reply!, 0, reply!.Length);
            if (open) ThreadPool.UnsafeQueueUserWorkItem(static socket => _ = socket.RunApp(), this, preferLocal: false);
            else { ended = true; c.Close(); }
            return;
        }
        int at = 0;
        bool full = false;
        while (!ended && !full)
        {
            var rest = input[at..];
            int error = WebSocketFrame.Read(rest, false, out var frame);
            int end = frame.Header + frame.Length;
            if (error == 0 && (frame.Header == 0 || rest.Length < end)) break;
            if (error == 0)
            {
                at += end;
                error = Accept(frame, rest[frame.Header..end], out full);
            }
            if (error == 0) continue;
            var close = new FrameBuffer();
            close.AppendClose(error);
            End(ref close);
            at = input.Length;
        }
        // Rill rejects a write from OnRead that consumed nothing. A flush from the app also
        // asks for OnWake, so nothing is lost by leaving here.
        if (at == 0) return;
        c.Consume(at);
        if (full) c.PauseReads();
        Pump(ref c);
    }

    int Accept(in WebSocketFrame frame, ReadOnlySpan<byte> payload, out bool full)
    {
        full = false;
        if (frame.Code == Opcode.Ping) control.AppendFrame(Opcode.Pong, payload, frame.Mask);
        if (frame.Code == Opcode.Close)
        {
            // Goes out after the app has answered the messages before it.
            var close = new FrameBuffer();
            close.AppendFrame(Opcode.Close, payload, frame.Mask);
            PeerClose = close.Data[2..].ToArray();
            End(ref close);
        }
        if (frame.Code >= Opcode.Close) return 0;
        if ((frame.Code == Opcode.Continue) != fragmented) return 1002;
        if (!fragmented) type = frame.Code;
        if (fragments.Length + payload.Length > WebSocketWire.MaxMessage) return 1009;
        bool whole = frame.Final && !fragmented;
        if (!whole)
        {
            WebSocketFrame.Decode(payload, fragments.Append(payload.Length), frame.Mask);
            fragmented = !frame.Final;
            if (fragmented) return 0;
        }
        var item = new Item(type, ArrayPool<byte>.Shared.Rent(whole ? payload.Length : fragments.Length), whole ? payload.Length : fragments.Length);
        if (whole) WebSocketFrame.Decode(payload, item.Array, frame.Mask);
        else
        {
            fragments.Data.CopyTo(item.Array);
            fragments.Release();
        }
        if (type == Opcode.Text && !Utf8.IsValid(item.Array.AsSpan(0, item.Length)))
        {
            Return(ref item);
            return 1007;
        }
        full = Interlocked.Add(ref queued, item.Cost) > WebSocketWire.Window;
        incoming.Writer.TryWrite(item);
        if (!full) return 0;
        // The app may have caught up before it could see this, and then nobody would wake us.
        Interlocked.Exchange(ref stalled, 1);
        if (Volatile.Read(ref queued) <= WebSocketWire.Window / 2 && Interlocked.Exchange(ref stalled, 0) != 0) full = false;
        return 0;
    }

    void End(ref FrameBuffer reply)
    {
        closeReply = reply.Data.ToArray();
        reply.Release();
        ended = true;
        incoming.Writer.TryComplete();
    }

    internal void OnWake(ref ConnectionContext c)
    {
        if (aborted) { c.Abort(); return; }
        Interlocked.Exchange(ref flushing, 0);
        if (Volatile.Read(ref stalled) == 0) c.ResumeReads();
        Pump(ref c);
    }

    internal void OnWritable(ref ConnectionContext c)
    {
        sending.Release();
        writing = false;
        Pump(ref c);
    }

    // Send everything that is waiting in one write.
    void Pump(ref ConnectionContext c)
    {
        if (writing) return;
        (sending, control) = (control, sending);
        while (sending.Length < WebSocketWire.Window && outgoing.Reader.TryRead(out var next))
        {
            if (sending.Length == 0) { sending.Release(); sending = next; continue; }
            next.Data.CopyTo(sending.Append(next.Length));
            next.Release();
        }
        if (sending.Length != 0)
        {
            writing = true;
            c.Write(sending.Array!, sending.Start, sending.Length);
        }
        else if (outgoing.Reader.Completion.IsCompleted)
        {
            if (fault != null) throw new InvalidOperationException("The WebSocket handler failed.", fault);
            c.Close();
        }
    }

    internal void OnClose()
    {
        ended = true;
        incoming.Writer.TryComplete();
        outgoing.Writer.TryComplete();
        while (outgoing.Reader.TryRead(out var unsent)) unsent.Release();
        sending.Release();
        control.Release();
        fragments.Release();
    }
}
