using System.Text;
using Lab;
using Rill;
using Rill.Samples;
using static System.Buffers.Binary.BinaryPrimitives;

// Every stacking of the WebSocket layers has to behave the same to a client.
static class WebSocketModelTests
{
    static void Check(bool value, string reason)
    {
        if (!value) throw new Exception("WebSocket models: " + reason);
    }

    static void Wait(Func<bool> done, string reason)
    {
        if (!SpinWait.SpinUntil(done, 5000)) throw new TimeoutException("WebSocket models: " + reason);
    }

    static byte[] Frame(Opcode type, ReadOnlySpan<byte> data, bool final = true, uint mask = 0x5a3c9617)
    {
        int header = data.Length <= 125 ? 2 : data.Length <= ushort.MaxValue ? 4 : 10;
        var frame = new byte[header + 4 + data.Length];
        frame[0] = (byte)((final ? 0x80 : 0) | (byte)type);
        frame[1] = (byte)(0x80 | (header == 2 ? data.Length : header == 4 ? 126 : 127));
        if (header == 4) WriteUInt16BigEndian(frame.AsSpan(2), (ushort)data.Length);
        if (header == 10) WriteInt64BigEndian(frame.AsSpan(2), data.Length);
        WriteUInt32LittleEndian(frame.AsSpan(header), mask);
        WebSocketFrame.Decode(data, frame.AsSpan(header + 4), mask);
        return frame;
    }

    static byte[] Reply(Opcode type, ReadOnlySpan<byte> data)
    {
        var buffer = new FrameBuffer();
        buffer.AppendFrame(type, data);
        return buffer.Array.AsSpan(0, buffer.Length).ToArray();
    }

    static Peer Connect(int port)
    {
        var peer = new Peer(port);
        peer.Upgrade();
        return peer;
    }

    static void Ended(Peer peer)
    {
        try { peer.Read(new byte[1]); }
        catch (EndOfStreamException) { return; }
        throw new Exception("WebSocket models: expected the end of the stream");
    }

    internal static void Run()
    {
        // Two at a time, because each server mostly waits for its client.
        Parallel.ForEach(WebSocketModels.Names, new ParallelOptions { MaxDegreeOfParallelism = 2 }, model =>
        {
            foreach (var policy in Enum.GetValues<Scheduling>()) Behaviour(model, new() { Workers = 2, Policy = policy, CaptureFaults = true });
            if (OperatingSystem.IsLinux()) Behaviour(model, new() { Workers = 2, BalancedPoll = EpollMode.Edge, CaptureFaults = true });
            if (OperatingSystem.IsWindows()) Behaviour(model, new() { Workers = 2, UseIocp = true, CaptureFaults = true });
            if (OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("RILL_TEST_RING") == "1")
                Behaviour(model, new() { Workers = 2, UseIoUring = true, CaptureFaults = true });
        });
        Messages(HandlerThread.Worker);
        Messages(HandlerThread.Pool);
        Messages(HandlerThread.Pool, Native.Write);
        Console.WriteLine("WebSocket models: framing, control frames, closes, backpressure, disconnects and handlers on any thread passed");
    }

    static void Behaviour(string model, Options options)
    {
        using var server = WebSocketModels.Start(model, options);
        using (var peer = Connect(server.Port))
        {
            foreach (byte b in Frame(Opcode.Text, "héllo"u8)) peer.Send([b]);
            peer.Expect(Reply(Opcode.Text, "héllo"u8));
            // Several messages and a ping in one segment.
            peer.Send([.. Frame(Opcode.Text, "a"u8), .. Frame(Opcode.Pong, "x"u8), .. Frame(Opcode.Binary, "b"u8), .. Frame(Opcode.Text, ""u8)]);
            peer.Expect([.. Reply(Opcode.Text, "a"u8), .. Reply(Opcode.Binary, "b"u8), .. Reply(Opcode.Text, ""u8)]);
            peer.Send(Frame(Opcode.Ping, "beat"u8));
            peer.Expect(Reply(Opcode.Pong, "beat"u8));
            // One message in three frames with a ping between them.
            peer.Send([.. Frame(Opcode.Text, "one "u8, false), .. Frame(Opcode.Ping, "p"u8), .. Frame(Opcode.Continue, "two "u8, false)]);
            peer.Expect(Reply(Opcode.Pong, "p"u8));
            peer.Send(Frame(Opcode.Continue, "three"u8));
            peer.Expect(Reply(Opcode.Text, "one two three"u8));
            foreach (int size in (int[])[125, 126, 5000, 65000])
            {
                var data = new byte[size];
                new Random(size).NextBytes(data);
                peer.Send(Frame(Opcode.Binary, data));
                peer.Expect(Reply(Opcode.Binary, data));
            }
            peer.Goodbye();
            Ended(peer);
        }
        Closes([.. Frame(Opcode.Text, "last"u8), .. Frame(Opcode.Close, [3, 232])], [.. Reply(Opcode.Text, "last"u8), .. Reply(Opcode.Close, [3, 232])]);
        Closes(Frame(Opcode.Text, [0xff]), Reply(Opcode.Close, [3, 239]));
        Closes([0x81, 1, 65], Reply(Opcode.Close, [3, 234])); // Not masked.
        Closes(Frame(Opcode.Continue, "x"u8), Reply(Opcode.Close, [3, 234]));
        using (var peer = new Peer(server.Port))
        {
            peer.Send("GET /nowhere HTTP/1.1\r\n\r\n"u8);
            peer.Expect(WebSocketHandshake.BadRequest);
            Ended(peer);
        }
        Flood(server.Port);
        // Leave with messages in flight.
        for (int i = 0; i < 20; i++)
        {
            using var peer = Connect(server.Port);
            for (int j = 0; j < 10; j++) peer.Send(Frame(Opcode.Binary, new byte[1000]));
        }
        Wait(() => server.Stats.Active == 0, model + " kept a connection");
        Check(server.Stats.Faults == 0, model + " faulted");

        void Closes(byte[] request, byte[] answer)
        {
            using var peer = Connect(server.Port);
            peer.Send(request);
            peer.Expect(answer);
            Ended(peer);
        }
    }

    // Send far more than either window before the client reads anything.
    static void Flood(int port)
    {
        using var peer = Connect(port);
        const int Count = 1500;
        var random = new Random(7);
        var data = new byte[Count][];
        for (int i = 0; i < Count; i++) random.NextBytes(data[i] = new byte[random.Next(16000)]);
        Exception? failure = null;
        var writer = new Thread(() =>
        {
            try { foreach (var item in data) peer.Send(Frame(Opcode.Binary, item)); }
            catch (Exception ex) { failure = ex; }
        });
        writer.Start();
        Thread.Sleep(30);
        foreach (var item in data) peer.Expect(Reply(Opcode.Binary, item));
        writer.Join();
        if (failure != null) throw failure;
        peer.Goodbye();
    }

    static Server<MessageProtocol, MessageState> Start(HandlerThread thread, DirectSend? send, Func<MessageWebSocket, Task> handler) =>
        new(new() { Workers = 2, CaptureFaults = true }, () => new(new(handler, thread, send)));

    static void Messages(HandlerThread thread, DirectSend? send = null)
    {
        // Several threads push while the client talks. Frames have to stay whole and in order.
        const int Pushes = 4000;
        using (var server = Start(thread, send, async socket =>
        {
            var gate = new SemaphoreSlim(1);
            async Task Push(int from)
            {
                await Task.Yield();
                for (int i = from; i < from + Pushes; i++)
                {
                    await gate.WaitAsync();
                    try { await socket.SendAsync(Opcode.Binary, BitConverter.GetBytes(i)); }
                    finally { gate.Release(); }
                }
            }
            var pushes = Task.WhenAll(Push(0), Push(Pushes));
            int received = 0;
            while (received < Pushes) { var message = await socket.ReceiveAsync(); Check(BitConverter.ToInt32(message.Data.Span) == received++, "receive order"); }
            await pushes;
        }))
        using (var peer = Connect(server.Port))
        {
            // Split frames, so pushes land in turns that consume no input.
            var writer = new Thread(() =>
            {
                for (int i = 0; i < Pushes; i++)
                {
                    var frame = Frame(Opcode.Binary, BitConverter.GetBytes(i));
                    peer.Send(frame.AsSpan(0, 5));
                    peer.Send(frame.AsSpan(5));
                }
            });
            writer.Start();
            int[] next = [0, Pushes];
            var reply = new byte[6];
            for (int i = 0; i < 2 * Pushes; i++)
            {
                peer.Read(reply);
                int value = BitConverter.ToInt32(reply, 2);
                Check(reply[0] == 0x82 && reply[1] == 4 && value == next[value / Pushes]++, "push order");
            }
            writer.Join();
            peer.Expect(Reply(Opcode.Close, [3, 232]));
            Ended(peer);
            Check(server.Stats.Faults == 0, "pushes faulted");
        }

        // Closing while the handler waits ends its receive. So does a disconnect.
        int ends = 0;
        using (var server = Start(thread, send, async socket =>
        {
            Check((await socket.ReceiveAsync()).Closed, "a close is a closed message");
            Check((await socket.ReceiveAsync()).Closed, "a close repeats");
            Interlocked.Increment(ref ends);
        }))
        {
            using (var peer = Connect(server.Port)) peer.Goodbye();
            Connect(server.Port).Dispose();
            Wait(() => Volatile.Read(ref ends) == 2, "a receive did not end");
        }

        // A failed handler is reported and drops the client.
        using (var server = Start(thread, send, async socket => { await socket.ReceiveAsync(); throw new FormatException(); }))
        using (var peer = Connect(server.Port))
        {
            peer.Send(Frame(Opcode.Text, "x"u8));
            Ended(peer);
            Wait(() => server.Stats is { Faults: 1, Active: 0 }, "handler fault");
        }
        if (thread == HandlerThread.Worker) return;

        // A blocked handler does not stop pings or other clients on its worker, and learns
        // about a disconnect when it next sends.
        using var release = new ManualResetEventSlim();
        Exception? seen = null;
        using (var server = Start(thread, send, async socket =>
        {
            var message = await socket.ReceiveAsync();
            if (message.Closed || message.Data.Length != 4) return;
            release.Wait();
            try { while (true) { await socket.SendAsync(Opcode.Text, "late"u8); await Task.Yield(); } }
            catch (WebSocketClosedException ex) { Volatile.Write(ref seen, ex); throw; }
        }))
        {
            using (var peer = Connect(server.Port))
            {
                peer.Send(Frame(Opcode.Text, "stop"u8));
                Thread.Sleep(20);
                peer.Send(Frame(Opcode.Ping, "still here"u8));
                peer.Expect(Reply(Opcode.Pong, "still here"u8));
            }
            Wait(() => server.Stats.Active == 0, "disconnect behind a blocked handler");
            release.Set();
            Wait(() => Volatile.Read(ref seen) != null, "send after a disconnect");
            Check(server.Stats.Faults == 0, "a closed send is not a fault");
        }
    }
}
