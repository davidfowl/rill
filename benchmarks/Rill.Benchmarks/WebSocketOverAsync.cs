using System.Runtime.CompilerServices;
using System.Text.Unicode;
using System.Threading.Tasks.Sources;
using Rill.Async;
using Rill.Samples;

namespace Lab;

// callback -> async -> WebSocket, using only the public API of Rill.Async. Replies collect
// until the input holds no more complete messages. Then the write and the next read start
// together, so a turn has one wait instead of two.
internal sealed class StreamWebSocket(AsyncConnection c)
{
    FrameBuffer message, output;
    Opcode type; // Of the message being assembled.
    bool open, fragmented, ended;

    internal static async Task Echo(AsyncConnection c)
    {
        var socket = new StreamWebSocket(c);
        try
        {
            while (true)
            {
                var message = await socket.ReceiveAsync();
                if (message.Closed) return;
                AppWork.Run();
                socket.Write(message.Type, message.Data.Span);
            }
        }
        finally { socket.Release(); }
    }

    // The same with the application on the thread pool. The connection stays on its worker,
    // so every message goes out to the pool and back.
    internal static async Task PoolEcho(AsyncConnection c)
    {
        var socket = new StreamWebSocket(c);
        var work = new PoolCall();
        try
        {
            while (true)
            {
                var message = await socket.ReceiveAsync();
                if (message.Closed) return;
                // The wait below ends the turn, and unread input does not survive that.
                // Rill.Async delivers it again with the next read.
                await work.Run();
                socket.Write(message.Type, message.Data.Span);
            }
        }
        finally { socket.Release(); }
    }

    internal void Write(Opcode kind, ReadOnlySpan<byte> data) => output.AppendFrame(kind, data);

    // The runtime's ValueTask sources post a continuation to the context they were awaited
    // on, which allocates and queues it even on the right thread. Wait always finishes in a
    // turn of this connection, so its caller can simply continue there.
    internal ConfiguredValueTaskAwaitable<WebSocketMessage> ReceiveAsync() => Receive().ConfigureAwait(false);

    // The same without that knowledge, to measure what an ordinary helper costs.
    internal static async Task HelperEcho(AsyncConnection c)
    {
        var socket = new StreamWebSocket(c);
        try
        {
            while (true)
            {
                var message = await socket.Receive();
                if (message.Closed) return;
                AppWork.Run();
                socket.Write(message.Type, message.Data.Span);
            }
        }
        finally { socket.Release(); }
    }

    ValueTask<WebSocketMessage> Receive()
    {
        if (!fragmented) message.End = message.Start;
        if (open && !ended && output.Length < WebSocketModels.Window && Next()) return new(new WebSocketMessage(type, message.Memory));
        return Wait();
    }

    // Without the pooling builder every receive that waits allocates its state machine.
    [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
    async ValueTask<WebSocketMessage> Wait()
    {
        while (true)
        {
            if (!fragmented) message.Release();
            if (ended)
            {
                if (output.Length != 0) await c.WriteAsync(output.Memory);
                return default;
            }
            // Rill reads only after it has written everything, so the write is over when the
            // read is. Awaiting it as well reports a failure.
            var written = output.Length != 0 ? c.WriteAsync(output.Memory) : default;
            bool more = await c.ReadAsync();
            await written;
            output.Release();
            if (!more) return default;
            if (!open) Upgrade();
            else if (Next()) return new(type, message.Memory);
        }
    }

    void Upgrade()
    {
        int used = WebSocketModels.Upgrade(c.Input, out var reply, out open);
        if (used == 0) return;
        c.Consume(used);
        reply.CopyTo(output.Append(reply!.Length));
        ended = !open;
    }

    // Move the next complete message out of the input. False when it needs more.
    bool Next()
    {
        while (true)
        {
            var input = c.Input;
            int error = WebSocketFrame.Read(input, false, out var frame);
            if (error != 0) return Fail(error);
            int end = frame.Header + frame.Length;
            if (frame.Header == 0 || input.Length < end) return false;
            var payload = input[frame.Header..end];
            if (frame.Code < Opcode.Close)
            {
                if ((frame.Code == Opcode.Continue) != fragmented) return Fail(1002);
                if (!fragmented) type = frame.Code;
                if (message.Length + payload.Length > WebSocketModels.MaxMessage) return Fail(1009);
                WebSocketFrame.Decode(payload, message.Append(payload.Length), frame.Mask);
                c.Consume(end);
                fragmented = !frame.Final;
                if (fragmented) continue;
                return type != Opcode.Text || Utf8.IsValid(message.Data) || Fail(1007);
            }
            if (frame.Code == Opcode.Ping) output.AppendFrame(Opcode.Pong, payload, frame.Mask);
            if (frame.Code == Opcode.Close) output.AppendFrame(Opcode.Close, payload, frame.Mask);
            c.Consume(end);
            if (frame.Code != Opcode.Close) continue;
            ended = true;
            return false;
        }
    }

    bool Fail(int status)
    {
        output.AppendClose(status);
        ended = true;
        return false;
    }

    void Release()
    {
        message.Release();
        output.Release();
    }

    // Run the application on the pool and come back without allocating. The handler's
    // context runs one thing at a time, so it cannot complete this before the await has
    // stored its continuation. Like any await in Rill.Async, use it only from the handler.
    sealed class PoolCall : IValueTaskSource, IThreadPoolWorkItem
    {
        static readonly SendOrPostCallback finish = static state =>
        {
            var it = (PoolCall)state!;
            it.done = true;
            it.continuation!(it.argument);
        };
        readonly SynchronizationContext context = SynchronizationContext.Current!;
        Action<object?>? continuation;
        object? argument;
        short version;
        bool done;
        Exception? error;

        internal ValueTask Run()
        {
            done = false;
            return new(this, ++version);
        }
        public void Execute()
        {
            try { AppWork.Run(); }
            catch (Exception ex) { error = ex; }
            context.Post(finish, this);
        }
        public ValueTaskSourceStatus GetStatus(short token) => done ? ValueTaskSourceStatus.Succeeded : ValueTaskSourceStatus.Pending;
        public void GetResult(short token)
        {
            if (error is { } ex) { error = null; throw ex; }
        }
        public void OnCompleted(Action<object?> action, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
        {
            (continuation, argument) = (action, state);
            ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        }
    }
}
