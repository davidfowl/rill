using System.Buffers;
using System.Text.Unicode;
using System.Threading.Tasks.Sources;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Rill.Samples;

// Where the handler runs.
internal enum HandlerThread { Worker, Pool }

// Sends from the handler's thread instead of waking the worker. Rill has no public function
// for this, so only the benchmark passes one. It must not block, and returns -1 on error.
internal delegate int DirectSend(nint socket, ReadOnlySpan<byte> data);

internal readonly struct MessageState(MessageWebSocket socket) { internal readonly MessageWebSocket Socket = socket; }

internal readonly struct MessageProtocol : IProtocol<MessageState>
{
    public static void OnOpen(ref ConnectionContext c, ref MessageState s) => s.Socket.OnOpen(ref c);
    public static void OnRead(ref ConnectionContext c, ref MessageState s, ReadOnlySpan<byte> input) => s.Socket.OnRead(ref c, input);
    public static void OnWritable(ref ConnectionContext c, ref MessageState s) => s.Socket.OnWritable(ref c);
    public static void OnWake(ref ConnectionContext c, ref MessageState s) => s.Socket.OnWake(ref c);
    public static void OnClose(ref ConnectionContext c, ref MessageState s) => s.Socket.OnClose();
}

// callback -> WebSocket -> async. The worker parses in callbacks and answers control frames.
// The handler sees whole messages and can run on any thread.
//
// There is no lock. Every buffer has one owner, and changes owner by an exchange:
//   mailbox  a batch of messages, from the worker to the handler. The worker takes it back
//            to add to it, so the handler finds everything that arrived in one step.
//   spare    an empty batch, from the handler to the worker.
//   send     who may write to the socket, and whether outbox belongs to the worker.
//
// Like System.Net.WebSockets it allows one receive and one write or flush at a time. They
// can overlap each other and run on different threads.
internal sealed class MessageWebSocket(Func<MessageWebSocket, Task> handler, HandlerThread thread, DirectSend? direct = null) : IMessageSocket
{
    // Length and type before each message in a batch.
    const int Prefix = sizeof(int) + 1;
    // An idle connection keeps a batch array up to this size, so a request of the usual
    // size does not move an array between the pools of two threads.
    const int KeptBytes = 256;

    // Bits of send. No owner bit means that the socket is free.
    const int HandlerOwns = 1, WorkerOwns = 2,
        Outbox = 4, // outbox is full and belongs to the worker.
        Parked = 8, // The handler waits for outbox, and output belongs to the worker.
        Control = 16, // The worker has a control frame for whoever owns the socket now.
        Finished = 32, Closed = 64,
        Taking = 128; // The worker is copying outbox, which takes a moment.

    sealed class Batch
    {
        internal FrameBuffer Data;
        internal bool Stalled, Ended;
    }
    static readonly Batch Waiting = new(); // In mailbox while a receive is pending.

    // Written before the handler starts.
    ConnectionWaker waker;
    nint socket;

    // Worker only.
    FrameBuffer sending, control, fragments;
    Batch? stalled;
    Opcode type;
    bool open, fragmented, ended, writing;
    int turnThread;

    // Handler only, except as noted above.
    FrameBuffer output;
    int handedOver; // Length of outbox while it is full. OnClose can release outbox at any time.
    Batch? reading;
    bool receiving;
    readonly Signal<WebSocketMessage> message = new();
    Signal<bool>? drained;

    // Passed between them.
    Batch? mailbox, spare;
    FrameBuffer outbox;
    int send;
    volatile bool aborted;
    byte[]? closeReply; // Written before the batch that ends the input is published.
    Exception? fault; // Written before Finished.

    /// <summary>The client's close payload. Null if the input ended in another way.</summary>
    public byte[]? PeerClose { get; private set; }
    /// <summary>Set by a handler that has written its own close frame.</summary>
    public bool CloseWritten { get; set; }

    // ---- handler, any thread

    /// <summary>Wait for a message. The last one is no longer valid after this call.</summary>
    public ValueTask<WebSocketMessage> ReceiveAsync()
    {
        if (Volatile.Read(ref receiving)) throw new InvalidOperationException("A receive is already pending.");
        WebSocketMessage next;
        if (reading != null && TryRead(reading, out next)) return new(next);
        if (reading != null)
        {
            if (reading.Ended) return default;
            if (reading.Data.Array?.Length > KeptBytes) reading.Data.Release();
            reading.Data.Start = reading.Data.End = 0;
            Interlocked.Exchange(ref spare, reading)?.Data.Release();
            reading = null;
        }
        while (true)
        {
            if (Volatile.Read(ref mailbox) != null && Interlocked.Exchange(ref mailbox, null) is { } batch)
            {
                reading = batch;
                if (batch.Stalled)
                {
                    batch.Stalled = false;
                    waker.Wake();
                }
                TryRead(batch, out next);
                return new(next);
            }
            receiving = true;
            var result = message.Arm();
            if (Interlocked.CompareExchange(ref mailbox, Waiting, null) == null) return result;
            receiving = false;
        }
    }

    static bool TryRead(Batch batch, out WebSocketMessage next)
    {
        ref var data = ref batch.Data;
        if (data.Start == data.End) { next = default; return false; }
        int length = ReadInt32LittleEndian(data.Array.AsSpan(data.Start));
        next = new((Opcode)data.Array![data.Start + sizeof(int)], data.Array.AsMemory(data.Start + Prefix, length));
        data.Start += Prefix + length;
        return true;
    }

    /// <summary>Add a message to the output for the next flush. The data is copied.</summary>
    public void Write(Opcode kind, ReadOnlySpan<byte> data, bool final = true) => output.AppendFrame(kind, data, final: final);

    internal ValueTask SendAsync(Opcode kind, ReadOnlySpan<byte> data)
    {
        Write(kind, data);
        return FlushAsync();
    }

    /// <summary>Flush unless more messages have already arrived, so that one send can carry
    /// all of the replies. Call this after each reply, from the code that receives.</summary>
    internal ValueTask FlushWhenIdleAsync() => output.Length < WebSocketWire.Window &&
        (reading != null && reading.Data.Length != 0 || Volatile.Read(ref mailbox) != null) ? default : FlushAsync();

    /// <summary>Hand over what was written. This waits only while the client is so far behind
    /// that the previous flush has not left yet.</summary>
    public ValueTask FlushAsync()
    {
        if (output.Length == 0) return default;
        var spin = new SpinWait();
        while (true)
        {
            int state = Volatile.Read(ref send);
            if ((state & Closed) != 0)
            {
                output.Release();
                return ValueTask.FromException(new WebSocketClosedException());
            }
            if (state == 0 && direct != null)
            {
                if (Interlocked.CompareExchange(ref send, HandlerOwns, 0) != 0) continue;
                // OnClose waits for this before Rill can close the socket. The worker
                // sends the rest, and it is the one to notice an error.
                int sent = direct(socket, output.Data);
                if (sent > 0) output.Start += sent;
                if (output.Length == 0)
                {
                    output.Release();
                    if (Interlocked.CompareExchange(ref send, 0, HandlerOwns) == HandlerOwns) return default;
                    Volatile.Write(ref send, WorkerOwns); // It has a control frame.
                    waker.Wake();
                    return default;
                }
                outbox = output;
                handedOver = output.Length;
                output = default;
                Change(clear: HandlerOwns, set: WorkerOwns | Outbox);
                waker.Wake();
                return default;
            }
            if ((state & (Outbox | Taking)) == 0)
            {
                // Only this side sets Outbox, so outbox is ours until the exchange.
                outbox = output;
                if (Interlocked.CompareExchange(ref send, state | WorkerOwns | Outbox, state) != state) continue;
                handedOver = output.Length;
                output = default;
                // An owner is in a write, or already has a wake on the way.
                // A worker may be changing turnThread, but never to this thread's id.
                if ((state & WorkerOwns) == 0 && Volatile.Read(ref turnThread) != Environment.CurrentManagedThreadId) waker.Wake();
                return default;
            }
            if ((state & Taking) != 0) { spin.SpinOnce(); continue; }
            // The worker has not started on the last flush. Take it back and add to it, so
            // that a burst of sends leaves in one write and none of them waits.
            if (handedOver + output.Length <= WebSocketWire.Window)
            {
                if (Interlocked.CompareExchange(ref send, state & ~Outbox, state) != state) continue;
                output.Data.CopyTo(outbox.Append(output.Length));
                output.Release();
                (output, outbox) = (outbox, default);
                continue;
            }
            var wait = (drained ??= new()).ArmVoid();
            int length = output.Length; // The worker moves output to outbox once this is parked.
            if (Interlocked.CompareExchange(ref send, state | Parked, state) != state) continue;
            handedOver = length;
            return wait;
        }
    }

    /// <summary>Drop the connection.</summary>
    public void Abort()
    {
        aborted = true;
        waker.Wake();
    }

    int Change(int clear, int set)
    {
        while (true)
        {
            int state = Volatile.Read(ref send);
            if (Interlocked.CompareExchange(ref send, (state & ~clear) | set, state) == state) return state;
        }
    }

    async Task Run()
    {
        try
        {
            await handler(this);
            if (CloseWritten) { }
            else if (closeReply != null && reading is { Ended: true }) closeReply.CopyTo(output.Append(closeReply.Length));
            else output.AppendClose(1000);
            await FlushAsync();
        }
        catch (WebSocketClosedException) { }
        catch (Exception ex) { fault = ex; }
        output.Release();
        reading?.Data.Release();
        reading = null;
        // Give the socket to the worker for good, so that it can close it.
        if ((Change(clear: 0, set: WorkerOwns | Finished) & Closed) == 0) waker.Wake();
    }

    // ---- worker

    internal void OnOpen(ref ConnectionContext c)
    {
        waker = c.GetWaker();
        socket = c.DangerousGetSocketHandle();
    }

    internal void OnRead(ref ConnectionContext c, ReadOnlySpan<byte> input)
    {
        if (ended)
        {
            c.Consume(input.Length); // Nothing after a close matters.
            return;
        }
        int at = 0;
        bool start = false;
        if (!open)
        {
            at = WebSocketWire.Upgrade(input, out var reply, out open);
            if (at == 0) return;
            // Own the socket before the handler exists, or it could send ahead of this.
            Change(clear: 0, set: open ? WorkerOwns : WorkerOwns | Finished);
            writing = true;
            c.Write(reply!, 0, reply!.Length);
            start = open;
            ended = !open;
        }
        turnThread = Environment.CurrentManagedThreadId;
        if (start)
        {
            if (thread == HandlerThread.Worker) _ = Run();
            else ThreadPool.UnsafeQueueUserWorkItem(static socket => _ = socket.Run(), this, preferLocal: false);
        }
        Batch? batch = null;
        bool waiting = false;
        int error = 0;
        while (!ended && (batch == null || batch.Data.Length < WebSocketWire.Window))
        {
            var rest = input[at..];
            error = WebSocketFrame.Read(rest, false, out var frame);
            int end = frame.Header + frame.Length;
            if (error != 0 || frame.Header == 0 || rest.Length < end) break;
            at += end;
            var payload = rest[frame.Header..end];
            if (frame.Code is Opcode.Text or Opcode.Binary && frame.Final && !fragmented)
            {
                batch ??= TakeBatch(out waiting);
                var entry = Entry(batch, frame.Code, payload.Length);
                WebSocketFrame.Decode(payload, entry, frame.Mask);
                if (frame.Code == Opcode.Text && !Utf8.IsValid(entry))
                {
                    batch.Data.End -= Prefix + entry.Length;
                    error = 1007;
                    break;
                }
            }
            else if ((error = Rare(frame, payload, ref batch, ref waiting)) != 0) break;
        }
        if (error != 0)
        {
            var reply = new FrameBuffer();
            reply.AppendClose(error);
            End(reply.Data.ToArray());
            reply.Release();
            at = input.Length;
        }
        if (at != 0) c.Consume(at);
        if (ended && open) (batch ??= TakeBatch(out waiting)).Ended = true;
        if (batch != null && !Publish(batch, waiting)) c.PauseReads();
        // Rill rejects a write from OnRead that consumed nothing. Nothing is lost by leaving
        // here, because another thread that queues output also asks for OnWake.
        if (at != 0) Pump(ref c);
        turnThread = 0;
    }

    int Rare(in WebSocketFrame frame, ReadOnlySpan<byte> payload, ref Batch? batch, ref bool waiting)
    {
        if (frame.Code == Opcode.Ping) control.AppendFrame(Opcode.Pong, payload, frame.Mask);
        if (frame.Code == Opcode.Close)
        {
            // Goes out after the handler has answered the messages before it.
            var reply = new FrameBuffer();
            reply.AppendFrame(Opcode.Close, payload, frame.Mask);
            PeerClose = reply.Data[2..].ToArray();
            End(reply.Data.ToArray());
            reply.Release();
        }
        if (frame.Code >= Opcode.Close) return 0;
        if ((frame.Code == Opcode.Continue) != fragmented) return 1002;
        if (!fragmented) type = frame.Code;
        if (fragments.Length + payload.Length > WebSocketWire.MaxMessage) return 1009;
        WebSocketFrame.Decode(payload, fragments.Append(payload.Length), frame.Mask);
        fragmented = !frame.Final;
        if (fragmented) return 0;
        if (type == Opcode.Text && !Utf8.IsValid(fragments.Data)) return 1007;
        batch ??= TakeBatch(out waiting);
        fragments.Data.CopyTo(Entry(batch, type, fragments.Length));
        fragments.Release();
        return 0;
    }

    void End(byte[] reply)
    {
        closeReply = reply;
        ended = true;
    }

    static Span<byte> Entry(Batch batch, Opcode type, int length)
    {
        var entry = batch.Data.Append(Prefix + length);
        WriteInt32LittleEndian(entry, length);
        entry[sizeof(int)] = (byte)type;
        return entry[Prefix..];
    }

    Batch TakeBatch(out bool waiting)
    {
        var batch = Interlocked.Exchange(ref mailbox, null);
        waiting = ReferenceEquals(batch, Waiting);
        if (batch != null && !waiting) return batch;
        return Interlocked.Exchange(ref spare, null) ?? new();
    }

    // False when the handler has to catch up before more input is read.
    bool Publish(Batch batch, bool waiting)
    {
        bool full = batch.Data.Length >= WebSocketWire.Window && !batch.Ended;
        if (!waiting)
        {
            batch.Stalled = full;
            if (!ReferenceEquals(Interlocked.Exchange(ref mailbox, batch), Waiting))
            {
                if (full) stalled = batch;
                return !full;
            }
            // The handler began to wait while the worker held the batch.
            Volatile.Write(ref mailbox, null);
            batch.Stalled = false;
        }
        // A waiting handler does not touch its fields until it is resumed.
        reading = batch;
        TryRead(batch, out var next);
        Volatile.Write(ref receiving, false);
        message.Complete(next, onPool: thread != HandlerThread.Worker);
        return true;
    }

    internal void OnWritable(ref ConnectionContext c)
    {
        sending.Release();
        writing = false;
        Pump(ref c);
    }

    internal void OnWake(ref ConnectionContext c)
    {
        if (aborted) { c.Abort(); return; }
        // The handler took the full batch, unless this wake is about output.
        if (stalled != null && !ReferenceEquals(Volatile.Read(ref mailbox), stalled))
        {
            stalled = null;
            c.ResumeReads();
        }
        Pump(ref c);
    }

    // Write whatever the worker is responsible for, then let go of the socket.
    void Pump(ref ConnectionContext c)
    {
        int state = Volatile.Read(ref send);
        if ((state & Finished) != 0 && fault != null)
            throw new InvalidOperationException("The WebSocket handler failed.", fault);
        while (!writing)
        {
            state = Volatile.Read(ref send);
            if ((state & WorkerOwns) == 0)
            {
                if (control.Length == 0) return;
                bool free = (state & HandlerOwns) == 0;
                if (Interlocked.CompareExchange(ref send, state | (free ? WorkerOwns : Control), state) != state) continue;
                if (!free) return; // The handler passes the socket on after its send.
                continue;
            }
            if ((state & Outbox) != 0)
            {
                if (Interlocked.CompareExchange(ref send, (state & ~Outbox) | Taking, state) != state) continue;
                sending = outbox;
                bool resume = (state & Parked) != 0;
                if (resume)
                {
                    outbox = output;
                    output = default;
                }
                // The handler can hand over the next output while this one is written.
                Change(clear: Taking | Parked, set: resume ? Outbox : 0);
                writing = true;
                c.Write(sending.Array!, sending.Start, sending.Length);
                if (resume) drained!.Complete(true, onPool: thread != HandlerThread.Worker);
                return;
            }
            if (control.Length != 0)
            {
                (sending, control) = (control, sending);
                writing = true;
                c.Write(sending.Array!, sending.Start, sending.Length);
                return;
            }
            if ((state & Finished) != 0) { c.Close(); return; }
            if (Interlocked.CompareExchange(ref send, 0, state) == state) return;
        }
    }

    internal void OnClose()
    {
        // A send on another thread is one call that cannot block. Wait for it, because Rill
        // closes the socket next and its number can then belong to someone else.
        var spin = new SpinWait();
        int state;
        while (true)
        {
            state = Volatile.Read(ref send);
            if ((state & HandlerOwns) != 0) spin.SpinOnce();
            else if (Interlocked.CompareExchange(ref send, state | Closed, state) == state) break;
        }
        if ((state & Outbox) != 0) outbox.Release();
        sending.Release();
        control.Release();
        fragments.Release();
        if ((state & Parked) != 0) drained!.Fail(new WebSocketClosedException());
        if (ended || !open) return;
        ended = true;
        var batch = TakeBatch(out bool waiting);
        batch.Ended = true;
        if ((state & Finished) != 0) batch.Data.Release();
        else Publish(batch, waiting);
    }

    // A completion that can be used again and does not allocate to reach the thread pool.
    sealed class Signal<T> : IValueTaskSource<T>, IValueTaskSource, IThreadPoolWorkItem
    {
        ManualResetValueTaskSourceCore<T> core;
        T? value;
        internal ValueTask<T> Arm() { core.Reset(); return new(this, core.Version); }
        internal ValueTask ArmVoid() { core.Reset(); return new(this, core.Version); }
        internal void Complete(T result, bool onPool)
        {
            if (!onPool) { core.SetResult(result); return; }
            value = result;
            ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        }
        internal void Fail(Exception error) =>
            ThreadPool.UnsafeQueueUserWorkItem(static x => x.Item1.core.SetException(x.error), (this, error), preferLocal: false);
        public void Execute() { var result = value!; value = default; core.SetResult(result); }
        public T GetResult(short token) => core.GetResult(token);
        void IValueTaskSource.GetResult(short token) => core.GetResult(token);
        public ValueTaskSourceStatus GetStatus(short token) => core.GetStatus(token);
        public void OnCompleted(Action<object?> action, object? state, short token, ValueTaskSourceOnCompletedFlags flags) =>
            core.OnCompleted(action, state, token, flags);
    }
}
