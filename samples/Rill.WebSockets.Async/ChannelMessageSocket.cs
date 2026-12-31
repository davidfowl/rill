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
// app reads on the thread pool. Replies go out through Rill's ConnectionOutput, which any
// thread can use.
internal sealed class ChannelMessageSocket(Func<IMessageSocket, Task> handler, bool sendFromCaller = true) : IMessageSocket
{
    // Each item owns a pooled array, and passes it on with the item.
    readonly record struct Item(Opcode Type, byte[] Array, int Length)
    {
        // What it holds in memory. An empty message counts too, or a client could queue any number.
        internal int Cost => 64 + Array.Length;
    }
    static readonly UnboundedChannelOptions anyPending = new() { SingleReader = true, SingleWriter = true };

    readonly Channel<Item> incoming = Channel.CreateUnbounded<Item>(anyPending); // Limited by queued.
    int queued, stalled;
    ConnectionWaker waker;
    ConnectionOutput output = null!; // Set in OnOpen.
    byte[]? closeReply; // Written before incoming completes.
    volatile Exception? fault;

    // The app's side.
    Item reading;
    ValueTask<bool> sent = new(true);
    // The worker's side.
    FrameBuffer fragments;
    Opcode type;
    bool open, fragmented, ended;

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
                if (closeReply != null) _ = output.SendAsync(closeReply);
                else SendClose(1000);
            }
            output.Complete();
        }
        catch (WebSocketClosedException) { }
        catch (Exception ex)
        {
            fault = ex;
            waker.Wake();
        }
        Return(ref reading);
        while (incoming.Reader.TryRead(out var unread)) Return(ref unread);
    }

    void SendClose(int status)
    {
        var close = new FrameBuffer();
        close.AppendClose(status);
        _ = output.SendAsync(close.Data);
        close.Release();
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

    public void Write(Opcode kind, ReadOnlySpan<byte> data, bool final = true)
    {
        Span<byte> header = stackalloc byte[10];
        // If more messages are waiting, their replies can share a write with this one.
        sent = output.SendAsync(WebSocketWire.Header(header, kind, data.Length, final), data, more: !final || Volatile.Read(ref queued) > 0);
    }

    // Waits only while the client is more than the output's limit behind.
    public ValueTask FlushAsync()
    {
        if (!sent.IsCompletedSuccessfully) return Wait(sent);
        return sent.Result ? default : ValueTask.FromException(new WebSocketClosedException());

        static async ValueTask Wait(ValueTask<bool> sent)
        {
            if (!await sent) throw new WebSocketClosedException();
        }
    }

    public void Abort() => output.Abort();

    // ---- on the worker

    internal void OnOpen(ref ConnectionContext c)
    {
        waker = c.GetWaker();
        output = c.CreateOutput(WebSocketWire.Window, sendFromCaller);
    }

    internal void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
    {
        if (ended) { c.Consume(input.Length); return; } // Nothing after a close matters.
        if (!open)
        {
            int used = WebSocketWire.Upgrade(input, out var reply, out open);
            if (used == 0) return;
            c.Consume(used);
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
        c.Consume(at);
        if (full) c.PauseReads();
    }

    int Accept(in WebSocketFrame frame, ReadOnlySpan<byte> payload, out bool full)
    {
        full = false;
        if (frame.Code == Opcode.Ping)
        {
            var pong = new FrameBuffer();
            pong.AppendFrame(Opcode.Pong, payload, frame.Mask);
            _ = output.SendAsync(pong.Data);
            pong.Release();
        }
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
        if (fault != null) throw new InvalidOperationException("The WebSocket handler failed.", fault);
        if (Volatile.Read(ref stalled) == 0) c.ResumeReads();
        output.Flush(ref c);
    }

    internal void OnWritable(ref ConnectionContext c) => output.Flush(ref c);

    internal void OnClose()
    {
        ended = true;
        incoming.Writer.TryComplete();
        output.Close();
        fragments.Release();
    }
}
